/*
    LobbyHandler.cs
    - Handles RPCs that pertain to lobby functions, ex. load initiation, difficulty handling
    - Keeps track of who is actually in and connected in the lobby
    Contributor(s): Jake Schott
    Last Updated: 12/13/2026
*/

using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;
using Steamworks;
using Steamworks.Data;
using UnityEngine.SceneManagement;
using System.Collections;

public class LobbyHandler : NetworkBehaviour
{
    //CLASS CONSTANTS
    public const int DEFAULT_DIFFICULTY = 0; //easy

    private int difficulty = -1;
    Dictionary<ulong, PlayerInfo> player_infos = new Dictionary<ulong, PlayerInfo>(); //key Steam ID, value PlayerInfo
    private List<PlayerInfo> lobby_lineup = new List<PlayerInfo>();
    private int join_order_index = 0;
    private Dictionary<ulong, Coroutine> heartbeat_coroutines = new Dictionary<ulong, Coroutine>(); //key client ID, value heartbeat coroutine

    private class PlayerInfo
    {
        public int join_order;
        public ulong steam_id;
        public ulong client_id;
        public string steam_name;
        public VoiceChat voice_chat = null;

        public PlayerInfo(int jo, ulong s_id, ulong c_id, string s_name)
        {
            join_order = jo;
            steam_id = s_id;
            client_id = c_id;
            steam_name = s_name;
        }
    }

    private void Awake()
    {
        gameObject.name = "LobbyHandler";
        if (NetworkManager.Singleton.IsHost == true || SceneManager.GetActiveScene().name.CompareTo("TrainingEnvironment") == 0)
        {
            PlayerInfo host_info = new PlayerInfo(0, SteamClient.SteamId, ulong.MaxValue, SteamClient.Name);
            player_infos.Add(SteamClient.SteamId, host_info);
            lobby_lineup.Add(host_info);
        }
        else
        {
            PlayerInfo host_info = new PlayerInfo(0, GameNetworkManager.Instance.currentLobby.Value.Owner.Id, 0, GameNetworkManager.Instance.currentLobby.Value.Owner.Name);
            player_infos.Add(GameNetworkManager.Instance.currentLobby.Value.Owner.Id, host_info);
            lobby_lineup.Add(host_info);
            heartbeat_coroutines.Add(0, StartCoroutine(heartbeatChecker(0))); //check heartbeats from host
        }
        if (SceneManager.GetActiveScene().name.CompareTo("TrainingEnvironment") != 0)
        {
            SteamMatchmaking.OnLobbyMemberJoined += onSteamLobbyJoined;
            SteamMatchmaking.OnLobbyMemberLeave += onSteamLobbyLeft;
            heartbeat_coroutines.Add(SteamClient.SteamId, StartCoroutine(heartbeatSender())); //send out heartbeat pings
        }
        NetworkManager.Singleton.OnClientConnectedCallback += onClientConnect;
    }

    private void OnDisable()
    {
        if (SceneManager.GetActiveScene().name.CompareTo("TrainingEnvironment") != 0)
        {
            SteamMatchmaking.OnLobbyMemberJoined -= onSteamLobbyJoined;
            SteamMatchmaking.OnLobbyMemberLeave -= onSteamLobbyLeft;
        }
        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback -= onClientConnect;
        }
    }

    public override void OnNetworkSpawn()
    {
        if (NetworkManager.Singleton.IsHost == true && SceneManager.GetActiveScene().name.CompareTo("TrainingEnvironment") != 0)
        {
            DontDestroyOnLoad(gameObject);
        }
    }

    public override void OnNetworkDespawn()
    {
        if (GameNetworkManager.Instance.AlreadyDisconnected() == false)
        {
            GameNetworkManager.Instance.HandleHostDisconnect();
        }
        base.OnNetworkDespawn();
    }

    //called by CampaignLobbyController.cs when checking difficulty boxes
    public void updateDifficulty(int new_difficulty)
    {
        if (NetworkManager.Singleton.IsHost == false)
        {
            return;
        }

        updateDifficultyRPC(new_difficulty);
    }

    //returns game difficulty (0-3, easy, medium, hard, or expert)
    public int getDifficulty()
    {
        return difficulty;
    }

    //returns list of Steam IDs in order of joining
    public List<ulong> getPlayerSteamIDsInLobby()
    {
        List<ulong> player_steam_ids = new List<ulong> { 0, 0, 0, 0 };
        for (int i = 0; i < lobby_lineup.Count; i++)
        {
            player_steam_ids[i] = lobby_lineup[i].steam_id;
        }
        return player_steam_ids;
    }

    //returns Steam name of player with corresponding steam_id
    public string getPlayerSteamName(ulong steam_id)
    {
        if (player_infos.ContainsKey(steam_id) == false)
        {
            return "";
        }
        return player_infos[steam_id].steam_name;
    }

    //returns list of players in lobby in order of joining
    public List<string> getPlayerSteamNamesInLobby()
    {
        List<string> player_steam_names = new List<string> { "", "", "", "" };
        for (int i = 0; i < lobby_lineup.Count; i++)
        {
            player_steam_names[i] = lobby_lineup[i].steam_name;
        }
        return player_steam_names;
    }

    //returns list of currently connected in lobby in order of joining
    public bool[] getPlayersConnectedInLobby()
    {
        bool[] player_connecteds = new bool[4];
        for (int i = 0; i < lobby_lineup.Count; i++)
        {
            player_connecteds[i] = (lobby_lineup[i].client_id != ulong.MaxValue);
        }
        return player_connecteds;
    }

    //returns number of people in Steam lobby (excluding zombies who are in the process of leaving)
    public int getNumberOfPlayersInSteamLobby()
    {
        return lobby_lineup.Count;
    }

    //returns number of people connected to NetworkManager lobby
    public int getNumberOfPlayersInNetworkManagerLobby()
    {
        int to_return = 0;
        for (int i = 0; i < lobby_lineup.Count; i++)
        {
            if (lobby_lineup[i].client_id != ulong.MaxValue)
            {
                to_return++;
            }
        }
        return to_return;
    }

    //returns 0-3 index of player by name
    public int getPlayerIndex(ulong steam_id)
    {
        for (int i = 0; i < lobby_lineup.Count; i++)
        {
            if (lobby_lineup[i].steam_id == steam_id)
            {
                return i;
            }
        }
        return -1;
    }

    //returns Steam ID corresponding to client ID
    public ulong getPlayerSteamID(ulong client_id)
    {
        foreach (KeyValuePair<ulong, PlayerInfo> kvp in player_infos)
        {
            if (kvp.Value.client_id == client_id)
            {
                return kvp.Key;
            }
        }
        return 0;
    }

    //returns client ID corresponding to Steam ID
    public ulong getPlayerClientID(ulong steam_id)
    {
        if (player_infos.ContainsKey(steam_id) == true)
        {
            return player_infos[steam_id].client_id;
        }
        return 0;
    }

    private void transmitCurrentLobby()
    {
        if (NetworkManager.Singleton.IsHost == false)
        {
            return;
        }

        for (int i = 0; i < lobby_lineup.Count; i++)
        {
            PlayerInfo player_info = lobby_lineup[i];
            lobbyConnectionRPC(player_info.join_order, player_info.steam_id, player_info.client_id, player_info.steam_name);
        }
        updateDifficultyRPC(difficulty);
    }

    //called by host when restarting a game or when engage is clicked
    public void startLoadForAllPlayers()
    {
        //reiterate lineup lobby
        if (SceneManager.GetActiveScene().name == "TitleScreen")
        {
            transmitCurrentLobby();
        }
        updateDifficultyRPC(difficulty);
        allPlayersLoadRPC(); //triggers below RPC
    }

    //called when a client is connected to the NetworkManager lobby
    private void onClientConnect(ulong id)
    {
        if (id == NetworkManager.Singleton.LocalClientId)
        {
            connectedToNetworkManagerLobbyRPC(SteamClient.SteamId, NetworkManager.Singleton.LocalClientId);
        }
    }

    //called when the host's created Steam lobby is created
    public void onSteamLobbySuccessfullyCreated()
    {
        player_infos[SteamClient.SteamId].client_id = 0;
        transmitCurrentLobby();
    }

    private void onSteamLobbyJoined(Lobby l, Friend f)
    {
        if (NetworkManager.Singleton.IsHost == false)
        {
            return;
        }

        //ensure every client is updated
        if (player_infos.ContainsKey(f.Id) == false)
        {
            join_order_index++;
            lobbyConnectionRPC(join_order_index, f.Id, ulong.MaxValue, f.Name);
        }
        else
        {
            PlayerInfo player_info = player_infos[f.Id];
            lobbyConnectionRPC(player_info.join_order, f.Id, ulong.MaxValue, player_info.steam_name);
        }
    }

    private void onSteamLobbyLeft(Lobby l, Friend f)
    {
        Debug.Log(f.Name + " has left the Steam lobby");
        if (NetworkManager.Singleton.IsHost == false || player_infos.ContainsKey(f.Id) == false)
        {
            if (player_infos[f.Id].join_order == 0) //if host leaves the Steam lobby, the game is over
            {
                GameNetworkManager.Instance.HandleHostDisconnect();
            }
            return;
        }

        //get client id before removing from lobby
        ulong client_id = player_infos[f.Id].client_id;
        lobbyRemovalRPC(f.Id);

        //remove from heartbeat coroutines
        if (heartbeat_coroutines.ContainsKey(client_id) == true)
        {
            if (heartbeat_coroutines[client_id] != null)
            {
                StopCoroutine(heartbeat_coroutines[client_id]);
            }
            heartbeat_coroutines.Remove(client_id);
        }
    }

    //called when loading into the start of a game (there is a waiting period when the host loads into BridgeEnvironment compared to clients)
    [Rpc(SendTo.Everyone)]
    private void allPlayersLoadRPC()
    {
        CameraMove.HideMainCamera();
        GameObject.Find("LoadHandler").GetComponent<LoadHandler>().startLoad();
    }

    //called by a client when they are connected to the lobby which gets sent to the host and relayed back to the other clients
    [Rpc(SendTo.Everyone)]
    private void connectedToNetworkManagerLobbyRPC(ulong steam_id, ulong client_id)
    {
        if (NetworkManager.Singleton.IsHost == false)
        {
            return;
        }

        //ensure every client is updated
        if (player_infos.ContainsKey(steam_id) == false)
        {
            join_order_index++;
            lobbyConnectionRPC(join_order_index, steam_id, client_id, new Friend(steam_id).Name);
        }
        else
        {
            PlayerInfo player_info = player_infos[steam_id];
            lobbyConnectionRPC(player_info.join_order, steam_id, client_id, player_info.steam_name);
        }

        //ensure new members are up-to-date
        transmitCurrentLobby();

        //add to heartbeat coroutines
        if (heartbeat_coroutines.ContainsKey(client_id) == false && SceneManager.GetActiveScene().name.CompareTo("TrainingEnvironment") != 0)
        {
            heartbeat_coroutines.Add(client_id, StartCoroutine(heartbeatChecker(client_id)));
        }
    }

    private void attemptToAssignVoiceChatToPlayer(ulong steam_id)
    {
        if (player_infos.ContainsKey(steam_id) == false || player_infos[steam_id].voice_chat != null || player_infos[steam_id].client_id == ulong.MaxValue)
        {
            return;
        }

        foreach (GameObject plr in GameObject.FindGameObjectsWithTag("Player"))
        {
            if (plr.GetComponent<NetworkObject>() != null && plr.GetComponent<NetworkObject>().OwnerClientId == player_infos[steam_id].client_id)
            {
                player_infos[steam_id].voice_chat = plr.GetComponent<VoiceChat>();
                player_infos[steam_id].voice_chat.AssignSteamID(steam_id);
                break;
            }
        }
    }

    //called when a player's connection is added or updated to the Steam or NetworkManager lobby
    [Rpc(SendTo.Everyone)]
    private void lobbyConnectionRPC(int join_order, ulong steam_id, ulong client_id, string steam_name)
    {
        if (player_infos.ContainsKey(steam_id) == false)
        {
            player_infos.Add(steam_id, new PlayerInfo(join_order, steam_id, client_id, steam_name));
        }
        else
        {
            player_infos[steam_id].join_order = join_order;
            player_infos[steam_id].steam_id = steam_id;
            player_infos[steam_id].client_id = client_id;
            player_infos[steam_id].steam_name = steam_name;
        }

        attemptToAssignVoiceChatToPlayer(steam_id);
        onLobbyUpdate();

        VoiceChat voice_chat;
        if (player_infos.ContainsKey(SteamClient.SteamId) == true && player_infos[SteamClient.SteamId].voice_chat != null)
        {
            voice_chat = player_infos[SteamClient.SteamId].voice_chat;
        }
        else
        {
            voice_chat = UniversalSettingsController.GetVoiceChat();
        }
        voice_chat.TransmitVoiceChatSetting();
    }

    //called when a player is disconnected from the Steam or NetworkManager lobby
    [Rpc(SendTo.Everyone)]
    private void lobbyRemovalRPC(ulong steam_id)
    {
        if (player_infos.ContainsKey(steam_id) == true)
        {
            player_infos.Remove(steam_id);
            if (PrimaryScript.Instance != null)
            {
                ((BridgePrimaryScript)PrimaryScript.Instance).onPlayerDisconnect(steam_id);
            }
        }

        onLobbyUpdate();
    }

    //helper function called when a change has been made to the lobby
    private void onLobbyUpdate()
    {
        //update lobby lineup
        lobby_lineup.Clear();
        lobby_lineup.AddRange(player_infos.Values);
        lobby_lineup.Sort((a, b) => a.join_order.CompareTo(b.join_order));

        //trigger visual lobby update if in TitleScreen
        GameObject campaign_lobby = GameObject.Find("CampaignLobby");
        if (campaign_lobby != null)
        {
            campaign_lobby.GetComponent<CampaignLobbyController>().OnLobbyChange();
        }

        //trigger visual lobby update if looking at failure screen
        if (ReferenceAssistor.Instance != null && ReferenceAssistor.Instance.failure_handler != null)
        {
            if (ReferenceAssistor.Instance.failure_handler.failureCamera.activeSelf == true)
            {
                ReferenceAssistor.Instance.failure_handler.HandleLobbyChange(false);
            }
        }

        //check for game-specific things
        if (SceneManager.GetActiveScene().name != "TitleScreen")
        {
            //if host, check for seat occupants
            if (NetworkManager.Singleton.IsHost == true)
            {
                ReferenceAssistor.Instance.seat_manager.checkForMissingSeats();
            }

            //update controls that are affected by # of players
            if (ReferenceAssistor.Instance != null)
            {
                ReferenceAssistor.Instance.module_handlers[4].GetComponent<CrewManifest>().updateCrewManifest();
            }
        }
    }

    //called by host when change in difficulty or need to push current difficulty to newly-joined player
    [Rpc(SendTo.Everyone)]
    private void updateDifficultyRPC(int new_difficulty)
    {
        difficulty = new_difficulty;

        GameObject campaign_lobby = GameObject.Find("CampaignLobby");
        GameObject failure_handler = GameObject.Find("FailureHandler");

        if (campaign_lobby != null)
        {
            campaign_lobby.GetComponent<CampaignLobbyController>().DisplayDifficultyChange(new_difficulty);
        }

        if (failure_handler != null)
        {
            failure_handler.GetComponent<FailureHandler>().DisplayDifficulty(new_difficulty);
        }
    }

    //if goes entire HEARTBEAT_LENGTH without being interrupted/restarted then will disconnect
    IEnumerator heartbeatChecker(ulong client_id_to_check)
    {
        yield return new WaitForSeconds(GameNetworkManager.HEARTBEAT_LENGTH);

        if (client_id_to_check == 0)
        {
            GameObject.Find("LoadHandler").GetComponent<LoadHandler>().displayLostConnection("Connection interrupted.");
            GameNetworkManager.Instance.Disconnect();
            heartbeat_coroutines[client_id_to_check] = null;
        }
        else
        {
            if (client_id_to_check != ulong.MaxValue)
            {
                lobbyRemovalRPC(getPlayerSteamID(client_id_to_check));
                heartbeat_coroutines.Remove(client_id_to_check);
                NetworkManager.Singleton.DisconnectClient(client_id_to_check);
            }
        }
    }

    //run by every client to signal continued connection to lobby
    IEnumerator heartbeatSender()
    {
        while (true)
        {
            yield return new WaitForSeconds(0.5f);
            if (NetworkManager.Singleton == null)
            {
                Destroy(this);
                yield break;
            }
            if (NetworkManager.Singleton.IsHost == true)
            {
                hostToClientHeartbeatRPC();
            }
            else
            {
                clientToHostHeartbeatRPC(NetworkManager.Singleton.LocalClientId);
            }
        }
    }

    //called by host every 0.5 seconds to let the players know that a connection is still active
    [Rpc(SendTo.Everyone)]
    private void hostToClientHeartbeatRPC()
    {
        if (NetworkManager.Singleton.IsHost == true)
        {
            return;
        }

        if (heartbeat_coroutines.ContainsKey(0) == true && heartbeat_coroutines[0] != null)
        {
            StopCoroutine(heartbeat_coroutines[0]);
            heartbeat_coroutines[0] = StartCoroutine(heartbeatChecker(0));
        }
    }

    //called by client every 0.5 seconds to let the host know that a connection is still active
    [Rpc(SendTo.Server)]
    private void clientToHostHeartbeatRPC(ulong plr_client_id)
    {
        if (heartbeat_coroutines.ContainsKey(plr_client_id) == true && heartbeat_coroutines[plr_client_id] != null)
        {
            StopCoroutine(heartbeat_coroutines[plr_client_id]);
            heartbeat_coroutines[plr_client_id] = StartCoroutine(heartbeatChecker(plr_client_id));
        }
    }
}