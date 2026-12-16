/*
    VoiceChat.cs
    - Handles recording local player's voice using a gate stream
    - Handles sending compressed packets to other players
    - Triggers notification displays for when the corresponding client is talking
    Contributor(s): schouffy, John Aylward, Jake Schott
    Last Updated: 12/15/2026
*/

using Steamworks;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public class VoiceChat : NetworkBehaviour
{
    //CLASS CONSTANTS
    private static float GATE_THRESHOLD = 0.025f; //how sensitive the mic is for voice detection
    private static float PRE_BUFFER_SECONDS = 0.12f; //audio buffered before playback start in seconds
    private static float MAX_BUFFER_SECONDS = 0.4f; //max amount of audio buffered in seconds
    private static float GATE_HANGOVER_SECONDS = 0.5f; //audio after gate closes in seconds
    private static float GATE_PREROLL_SECONDS = 0.15f; //audio before gate opens to include first syllable in seconds
    private static int SAMPLE_RATE; //sample rate in Hz used for capture, decoding and the AudioClip (Steam's optimal rate)
    private static int MAX_UNRELIABLE_PAYLOAD_BYTES = 1000; //unreliable packets are faster but have to be smaller than this
    private static int RING_SECONDS = 2; //size of the ring buffer in seconds (must be bigger than MAX_BUFFER_SECONDS)
    private static int RING_SIZE; //capacity of the ring in samples
    private static int PRE_BUFFER_SAMPLES; //samples that must be buffered before playback starts or resumes after an underrun (PRE_BUFFER_SECONDS in samples)
    private static int MAX_BUFFER_SAMPLES; //upper limit on buffered samples, incoming audio is dropped beyond this to cap latency (MAX_BUFFER_SECONDS in samples)
    private static float SHORT_TO_FLOAT_CONVERSION_FACTOR = 32768f; //2^15 used to turn a 16-bit integer into a float value
    private static float PLAYER_UI_NOTIFICATION_TIME = 0.25f; //minimum length the UI indicator appears

    private AudioSource audioSource;

    private MemoryStream voiceStream; //byte[] that stores audio input data from SteamUser.ReadVoiceData()
    private MemoryStream gateCompressedStream; //byte[] that stores audio input data from voiceStream
    private MemoryStream gateUncompressedStream; //byte[] that stores audio input data from voiceStream
    private MemoryStream transmissionCompressedStream; //byte[] that stores transmitted data from speaking player
    private MemoryStream transmissionUncompressedStream; //byte[] that stores transmitted data from speaking player
    private readonly Queue<(float time, byte[] packet)> prerollQueue = new Queue<(float, byte[])>(); //recent quiet packets (with their timestamps) held while the gate is closed
    private float lastLoudTime = float.NegativeInfinity; //Time.unscaledTime of the most recent packet that reached the gate threshold
    private bool gateOpen = false; //whether the activity gate was open on the previous packet (used to detect the moment it opens, so the preroll gets flushed once)
    private float[] ring; //ring buffer of decoded mono samples waiting to be played
    private int writePos = 0; //index where the next decoded sample is written
    private int readPos = 0; //index of the next sample to be played by listeners
    private int buffered; //number of samples written but not yet played
    private int primed; //0 = waiting for prebuffer, 1 = playing

    private int voiceSetting = 0; //0 muted, 1 voice activated, 2 push-to-talk
    private KeyCode pushToTalkKey = KeyCode.V;

    private ulong speakerSteamId = 0;
    private int currentVoiceIndicator = 0; //0 microphone off, 1 microphone on but not speaking, 2 microphone on and speaking
    private float playerNotificationTime = PLAYER_UI_NOTIFICATION_TIME;
    private Coroutine playerNotificationCoroutine = null;

    private void Awake()
    {
        if (SceneManager.GetActiveScene().name.CompareTo("TrainingEnvironment") == 0)
        {
            Destroy(this);
            return;
        }

        SAMPLE_RATE = (int)SteamUser.OptimalSampleRate;
        RING_SIZE = SAMPLE_RATE * RING_SECONDS;
        PRE_BUFFER_SAMPLES = Mathf.Max(1, (int)(PRE_BUFFER_SECONDS * SAMPLE_RATE));
        MAX_BUFFER_SAMPLES = Mathf.Clamp((int)(MAX_BUFFER_SECONDS * SAMPLE_RATE), PRE_BUFFER_SAMPLES * 2, RING_SIZE - 1);
        ring = new float[RING_SIZE];
            
        audioSource = GetComponent<AudioSource>();
    }

    //initialization
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsOwner) //setup speaker
        {
            SetVoiceSetting(UniversalSettingsController.GetVoiceChatSetting());
            SetPushToTalkKey(UniversalSettingsController.GetPushToTalkKeybind());
            voiceStream = new MemoryStream();
            gateCompressedStream = new MemoryStream();
            gateUncompressedStream = new MemoryStream();
            ResetGate();
            StartCoroutine(VoiceListen());
        }
        else //setup listener
        {
            transmissionCompressedStream = new MemoryStream();
            transmissionUncompressedStream = new MemoryStream();

            Volatile.Write(ref buffered, 0);
            Volatile.Write(ref primed, 0);

            audioSource.clip = AudioClip.Create("VoiceData", SAMPLE_RATE * 2, 1, SAMPLE_RATE, true, OnAudioRead, null);
            audioSource.Play();
        }
    }

    //cleanup
    public override void OnNetworkDespawn()
    {
        if (IsOwner)
        {
            SteamUser.VoiceRecord = false;
            ResetGate();
        }

        audioSource.Stop();
        base.OnNetworkDespawn();
    }

    //called by LobbyHandler
    public void AssignSteamID(ulong steamId)
    {
        speakerSteamId = steamId;
        SetVoiceSetting(voiceSetting);
    }

    //runs every frame by the local player only
    IEnumerator VoiceListen()
    {
        while (IsSpawned)
        {
            SteamUser.VoiceRecord = (voiceSetting == 1) || (voiceSetting == 2 && Input.GetKey(pushToTalkKey));

            //the gate only applies to open mic while recording
            bool gateActive = (voiceSetting == 1);
            if (!gateActive)
            {
                ResetGate();
            }

            if (voiceSetting == 2)
            {
                HandleVoiceIndicatorChange(SteamUser.VoiceRecord ? 2 : 0);
            }

            while (SteamUser.HasVoiceData)
            {
                voiceStream.Position = 0;
                int count = SteamUser.ReadVoiceData(voiceStream);
                if (count <= 0)
                {
                    break;
                }

                //copy out exactly the bytes that were written, not the whole stream buffer
                var packet = new byte[count];
                Buffer.BlockCopy(voiceStream.GetBuffer(), 0, packet, 0, count);

                if (voiceSetting > 0)
                {
                    if (gateActive)
                    {
                        HandleGatedPacket(packet);
                    }
                    else
                    {
                        SendPacket(packet);
                    }
                }
            }

            yield return null;
        }
    }

    //called by speaker when transmitting packets
    private void SendPacket(byte[] packet)
    {
        if (voiceSetting == 1)
        {
            NotifyPlayerTalking();
        }

        if (packet.Length <= MAX_UNRELIABLE_PAYLOAD_BYTES) //ideal, low latency
        {
            SendVoiceUnreliableRPC(packet);
        }
        else //not ideal, higher latency
        {
            SendVoiceReliableRPC(packet);
        }
    }

    private void HandleGatedPacket(byte[] packet)
    {
        float now = Time.unscaledTime;

        if (MeasureLevel(packet) >= GATE_THRESHOLD)
        {
            lastLoudTime = now;
        }

        bool open = (now - lastLoudTime) <= GATE_HANGOVER_SECONDS;

        if (open)
        {
            //gate just opened, send the buffered preroll first to include first syllable
            if (!gateOpen)
            {
                while (prerollQueue.Count > 0)
                {
                    SendPacket(prerollQueue.Dequeue().packet); //send packets in preroll buffer first
                }
            }
            SendPacket(packet); //send current packet
        }
        else
        {
            //hold recent quiet packets so they can be sent if speech starts
            prerollQueue.Enqueue((now, packet));
            while (prerollQueue.Count > 0 && (now - prerollQueue.Peek().time > GATE_PREROLL_SECONDS))
            {
                prerollQueue.Dequeue(); //get rid of old preroll packets
            }
        }

        gateOpen = open;
    }

    //closes gate, clears preroll queue, and resets last loud time
    private void ResetGate()
    {
        prerollQueue.Clear();
        lastLoudTime = float.NegativeInfinity;
        gateOpen = false;
    }

    //returns RMS value (root mean square) which is the strength of the inputted packet
    private float MeasureLevel(byte[] packet)
    {
        gateCompressedStream.Position = 0; //move stream position to start
        gateCompressedStream.Write(packet, 0, packet.Length); //overwrite stream
        gateCompressedStream.Position = 0; //set stream position back to start

        gateUncompressedStream.Position = 0; //move stream position to start
        int written = SteamUser.DecompressVoice(gateCompressedStream, packet.Length, gateUncompressedStream);

        int samples = written / 2; //each sample is 2 bytes
        if (samples <= 0)
        {
            return 0f; //silence, return 0
        }

        byte[] buf = gateUncompressedStream.GetBuffer();
        double sum = 0;
        for (int i = 0; i < samples; i++)
        {
            int b = i * 2;
            float s = (short)(buf[b] | (buf[b + 1] << 8)) / SHORT_TO_FLOAT_CONVERSION_FACTOR;
            sum += s * s; //add square to the sum
        }
        return (float)Math.Sqrt(sum / samples); //average the sum over # of samples and return the square root
    }

    //ideal RPC (lower latency)
    [Rpc(SendTo.NotOwner, Delivery = RpcDelivery.Unreliable)]
    private void SendVoiceUnreliableRPC(byte[] compressed)
    {
        PlayVoice(compressed);
    }

    //less ideal RPC (higher latency)
    [Rpc(SendTo.NotOwner, Delivery = RpcDelivery.Reliable)]
    private void SendVoiceReliableRPC(byte[] compressed)
    {
        PlayVoice(compressed);
    }

    //called when this local player started talking, resets notification time to PLAYER_UI_NOTIFICATION_TIME
    private void NotifyPlayerTalking()
    {
        playerNotificationTime = PLAYER_UI_NOTIFICATION_TIME;
        if (playerNotificationCoroutine == null)
        {
            playerNotificationCoroutine = StartCoroutine(NotificationPlayer());
        }
    }

    private void HandleVoiceIndicatorChange(int speakingStatus)
    {
        //only update if different from current status
        if (speakingStatus == currentVoiceIndicator)
        {
            return;
        }
        currentVoiceIndicator = speakingStatus;

        VoiceChatIndicatorUpdate();
    }

    //helper function for updating UI indicators
    private void VoiceChatIndicatorUpdate()
    {
        //only continue if Steam ID has been set
        if (speakerSteamId == 0)
        {
            return;
        }

        //update depending on current view
        if (PrimaryScript.Instance != null)
        {
            PrimaryScript.Instance.GetComponent<SecondaryScript>().updateVoiceChatIndicator(speakerSteamId, (currentVoiceIndicator == 2));
            ReferenceAssistor.Instance.failure_handler.OnPlayerSpeakingChange(speakerSteamId, currentVoiceIndicator);
            ((BridgePrimaryScript)PrimaryScript.Instance).onPlayerSpeakingChange(speakerSteamId, currentVoiceIndicator);
        }
        else
        {
            GameObject campaignLobby = GameObject.Find("CampaignLobby");
            if (campaignLobby != null)
            {
                campaignLobby.GetComponent<CampaignLobbyController>().OnPlayerSpeakingChange(speakerSteamId, currentVoiceIndicator);
            }
        }
    }

    public void TransmitVoiceChatSetting()
    {
        TransmitVoiceSettingRPC(voiceSetting);
    }

    //runs as long as local player is speaking to preserve notifications
    IEnumerator NotificationPlayer()
    {
        HandleVoiceIndicatorChange(2);
        while (playerNotificationTime > 0f)
        {
            playerNotificationTime = Mathf.Max(0.0f, playerNotificationTime - Time.deltaTime);
            yield return null;
        }
        HandleVoiceIndicatorChange(2 - voiceSetting);

        playerNotificationCoroutine = null;
    }

    //called by listeners using the RPC messages
    private void PlayVoice(byte[] compressed)
    {
        if (compressed == null || compressed.Length == 0)
        {
            return;
        }

        NotifyPlayerTalking();

        transmissionCompressedStream.Position = 0;
        transmissionCompressedStream.Write(compressed, 0, compressed.Length);
        transmissionCompressedStream.Position = 0;

        transmissionUncompressedStream.Position = 0;
        int written = SteamUser.DecompressVoice(transmissionCompressedStream, compressed.Length, transmissionUncompressedStream);
        if (written <= 0)
        {
            return;
        }

        //no copy needed since buffer gets consumed
        WriteToClip(transmissionUncompressedStream.GetBuffer(), written);
    }

    public void WriteToClip(byte[] pcm16, int byteCount)
    {
        int samples = byteCount / 2; //each sample is 2 bytes
        if (samples <= 0)
        {
            return; //silence, do nothing
        }

        //drop incoming audio instead of overwriting unread data or adding permanent latency
        int current = Volatile.Read(ref buffered);
        if ((current + samples) > MAX_BUFFER_SAMPLES)
        {
            return;
        }

        int pos = writePos;
        for (int i = 0; i < samples; i++)
        {
            int b = i * 2;
            short s = (short)(pcm16[b] | (pcm16[b + 1] << 8));
            ring[pos] = s / SHORT_TO_FLOAT_CONVERSION_FACTOR;
            pos = (pos + 1) % RING_SIZE;
        }
        writePos = pos;

        //publish the samples only after they're written
        int newCount = Interlocked.Add(ref buffered, samples);

        //start playback once we have enough buffered (acts as the jitter buffer)
        if (Volatile.Read(ref primed) == 0 && newCount >= PRE_BUFFER_SAMPLES)
        {
            Volatile.Write(ref primed, 1);
        }
    }

    //on audio clip callback from AudioSource component
    private void OnAudioRead(float[] data)
    {
        if (Volatile.Read(ref primed) == 0)
        {
            Array.Clear(data, 0, data.Length);
            return;
        }

        for (int i = 0; i < data.Length; i++)
        {
            if (Volatile.Read(ref buffered) > 0)
            {
                data[i] = ring[readPos]; //read first
                readPos = (readPos + 1) % RING_SIZE; //then advance
                Interlocked.Decrement(ref buffered);
            }
            else
            {
                //output silence and wait for the prebuffer to refill
                data[i] = 0f;
                Volatile.Write(ref primed, 0);
            }
        }
    }

    private void SetVoiceSetting(int setting)
    {
        voiceSetting = setting;
        if (setting == 0)
        {
            if (playerNotificationCoroutine != null)
            {
                StopCoroutine(playerNotificationCoroutine);
                playerNotificationCoroutine = null;
            }
            currentVoiceIndicator = 0;
        }
        else if (setting == 1)
        {
            currentVoiceIndicator = (playerNotificationCoroutine == null ? 1 : 2);
        }
        else
        {
            if (IsOwner == false)
            {
                currentVoiceIndicator = (playerNotificationCoroutine == null ? 0 : 2);
            }
        }
        VoiceChatIndicatorUpdate();
    }

    //called by UniversalSettingsController
    public void SetPushToTalkKey(KeyCode key)
    {
        pushToTalkKey = key;
    }

    //called by UniversalSettingsController and LobbyHandler
    [Rpc(SendTo.Everyone)]
    public void TransmitVoiceSettingRPC(int setting)
    {
        SetVoiceSetting(setting);
    }
}