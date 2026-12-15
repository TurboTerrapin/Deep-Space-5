// Universal Settings Controller

using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;

public class UniversalSettingsController : MonoBehaviour
{
    public GameObject SettingsMenu;
    public GameObject MainMenu;
    public GameObject PauseMenu;

    // Tabs
    public GameObject VideoTab;
    public GameObject AudioTab;
    public GameObject GameTab;

    // Fullscreen
    public Toggle FullScreenToggle;

    // Resolution
    public TMP_Dropdown ResolutionDropdown;

    // Vsync
    public Toggle VSyncToggle;

    // Frame Rate
    public TMP_Dropdown FrameRateDropdown;
    public TMP_Text FrameRateLabel;
    public CanvasGroup FrameRateGroup;

    public AudioMixer MasterMixer;

    // Master Volume
    public Slider MasterVolumeSlider;
    public Image MasterVolumeFillBar;
    public TMP_Text ActualMasterVolumeLabel;

    // Music Volume
    public Slider MusicVolumeSlider;
    public Image MusicVolumeFillBar;
    public TMP_Text ActualMusicVolumeLabel;

    // SFX Volume
    public Slider SFXVolumeSlider;
    public Image SFXVolumeFillBar;
    public TMP_Text ActualSFXVolumeLabel;
    
    // Voice Chat Volume
    public Slider VoiceChatVolumeSlider;
    public Image VoiceChatVolumeFillBar;
    public TMP_Text ActualVoiceChatVolumeLabel;

    // Voice Options
    public TMP_Dropdown VoiceChatOptionDropdown;
    public CanvasGroup PushToTalkKeybindGroup;
    public TMP_Text ActualPushToTalkKeybindLabel;
    public UnityEngine.UI.Button PushToTalkKeybindButton;
    private Coroutine PushToTalkKeybindCoroutine = null;
    private KeyCode[] PUSH_TO_TALK_KEYBIND_CANDIDATE_BUTTONS = new KeyCode[] { KeyCode.R, KeyCode.Y, KeyCode.U, KeyCode.I, KeyCode.O, KeyCode.P, KeyCode.G, KeyCode.H, KeyCode.J, KeyCode.K, KeyCode.L, KeyCode.X, KeyCode.C, KeyCode.V, KeyCode.B, KeyCode.N, KeyCode.M, KeyCode.Mouse2, KeyCode.Mouse3, KeyCode.Mouse4, KeyCode.Mouse5, KeyCode.Backspace, KeyCode.Period, KeyCode.BackQuote, KeyCode.Slash, KeyCode.Semicolon, KeyCode.Backslash };
    private Dictionary<KeyCode, string> KEYCODE_ABBREVIATIONS = new Dictionary<KeyCode, string>() { { KeyCode.Mouse2, "M2" }, { KeyCode.Mouse3, "M3" }, { KeyCode.Mouse4, "M4" }, { KeyCode.Mouse5, "M5" }, { KeyCode.Backspace, "BS" }, { KeyCode.Period, "." }, { KeyCode.BackQuote, "`" }, { KeyCode.Slash, "/" }, { KeyCode.Semicolon, ";" }, { KeyCode.Backslash, "\\" } };

    // Camera Sensitivity
    public Slider CameraSensitivitySlider;
    public Image CameraSensitivityFillBar;
    public TMP_Text ActualCameraSensitivityLabel;

    // Screen Brightness
    public Slider BrightnessSlider;
    public Image BrightnessFillBar;
    public TMP_Text ActualBrightnessLabel;

    // HUD Visibility
    public TMP_Dropdown HUDVisibilityDropdown;

    // Hints
    public Toggle HintsToggle;
    public TMP_Text HintsLabel;
    public CanvasGroup HintsGroup;

    void Start()
    {
        // Loads player full screen preference (default is true if nothing is saved)
        bool isFullScreen = PlayerPrefs.GetInt("Fullscreen", 1) == 1;
        // Sets toggle to match saved state
        FullScreenToggle.isOn = isFullScreen;
        // Applies state
        Screen.fullScreen = isFullScreen;

        // Set dropdown UI to display possible options
        ResolutionDropdown.ClearOptions();
        // Gather possible resolution options based on the max resolution
        Resolution maxResolution = Screen.resolutions[Screen.resolutions.Length - 1];
        Vector2[] defaultResolutionOptions = new Vector2[4] { new Vector2(1280, 720), new Vector2(1920, 1080), new Vector2(2560, 1440), new Vector2(3840, 2160) };
        List<TMP_Dropdown.OptionData> possibleResolutionOptions = new List<TMP_Dropdown.OptionData>();
        for (int i = 0; i < defaultResolutionOptions.Length; i++)
        {
            // Add resolution to options if default (1280 x 720) or is less than max resolution (x, y)
            if (i == 0 || (defaultResolutionOptions[i].x <= maxResolution.width && defaultResolutionOptions[i].y <= maxResolution.height))
            {
                TMP_Dropdown.OptionData res_option = new TMP_Dropdown.OptionData();
                res_option.text = defaultResolutionOptions[i].x + " x " + defaultResolutionOptions[i].y;
                possibleResolutionOptions.Add(res_option);
            }
        }
        ResolutionDropdown.AddOptions(possibleResolutionOptions);
        // Loads player resolution preference (default is highest possible resolution)
        int ResIndex = PlayerPrefs.GetInt("Resolution", possibleResolutionOptions.Count - 1);
        if (ResIndex > possibleResolutionOptions.Count - 1)
        {
            ResIndex = possibleResolutionOptions.Count - 1;
        }
        // Sets dropdown UI to display option corresponding to selected index
        ResolutionDropdown.value = ResIndex;
        // Applies option based on index
        HandleResolutionDropdownClicked(ResIndex);

        // Loads player volume preference (default is 50%)
        float masterVolume = PlayerPrefs.GetFloat("MasterVolume", 0.5f);
        MasterVolumeSlider.value = masterVolume;
        HandleMasterVolumeDragged(masterVolume);

        // Loads player volume preference (default is 50%)
        float musicVolume = PlayerPrefs.GetFloat("MusicVolume", 0.5f);
        MusicVolumeSlider.value = musicVolume;
        HandleMusicVolumeDragged(musicVolume);

        // Loads player volume preference (default is 50%)
        float SFXVolume = PlayerPrefs.GetFloat("SFXVolume", 0.5f);
        SFXVolumeSlider.value = SFXVolume;
        HandleSFXVolumeDragged(SFXVolume);
        
        // Loads player volume preference (default is 50%)
        float voiceVolume = PlayerPrefs.GetFloat("VoiceVolume", 0.5f);
        VoiceChatVolumeSlider.value = voiceVolume;
        HandleVoiceChatVolumeDragged(voiceVolume);

        int voiceIndex = GetVoiceChatSetting();
        VoiceChatOptionDropdown.value = voiceIndex;
        HandleVoiceChatDropdownClicked(voiceIndex);

        KeyCode pushToTalkKey = GetPushToTalkKeybind();
        SetPushToTalkKey(pushToTalkKey);

        // Loads player VSync preference (default is true if nothing is saved)
        bool isVSyncOn = PlayerPrefs.GetInt("VSync", 0) == 1;
        HandleVSyncToggleClicked(isVSyncOn);

        // Loads player frame rate preference (default is 60FPS)
        int FPSIndex = PlayerPrefs.GetInt("MaxFrameRate", 1);
        FrameRateDropdown.value = FPSIndex;
        HandleMaxFrameRateDropDownClicked(FPSIndex);

        // Loads player cam sensitivity preference (default is 50%)
        float camSensitivity = PlayerPrefs.GetFloat("CameraSensitivity", 0.5f);
        CameraSensitivitySlider.value = camSensitivity;
        HandleCameraSensitivityDragged(camSensitivity);

        // Loads player brightness preference (default is 50%)
        float brightness = PlayerPrefs.GetFloat("Brightness", 0.5f);
        BrightnessSlider.value = brightness;
        HandleBrightnessSliderDragged(brightness);

        // Loads player HUD visbility preference (default is 0 if nothing is saved)
        int HUDIndex = PlayerPrefs.GetInt("HUDVisibility", 0);
        // Sets dropdown UI to display option corresponding to selected index
        HUDVisibilityDropdown.value = HUDIndex;
        // Applies option based on index
        HandleHUDDropdownClicked(HUDIndex);

        // Loads player hints toggle preference (default is true if nothing is saved)
        bool isHintsOn = PlayerPrefs.GetInt("Hints", 1) == 1;
        // Enables/disables checkmark
        HintsToggle.isOn = isHintsOn;
        // Applies hints visibility
        HandleHintsToggleClicked(isHintsOn);

        // Listens for changes
        FullScreenToggle.onValueChanged.AddListener(HandleFullScreenToggleClicked);
        ResolutionDropdown.onValueChanged.AddListener(HandleResolutionDropdownClicked);
        VSyncToggle.onValueChanged.AddListener(HandleVSyncToggleClicked);
        FrameRateDropdown.onValueChanged.AddListener(HandleMaxFrameRateDropDownClicked);
        MasterVolumeSlider.onValueChanged.AddListener(HandleMasterVolumeDragged);
        MusicVolumeSlider.onValueChanged.AddListener(HandleMusicVolumeDragged);
        SFXVolumeSlider.onValueChanged.AddListener(HandleSFXVolumeDragged);
        VoiceChatVolumeSlider.onValueChanged.AddListener(HandleVoiceChatVolumeDragged);
        VoiceChatOptionDropdown.onValueChanged.AddListener(HandleVoiceChatDropdownClicked);
        PushToTalkKeybindButton.onClick.AddListener(OnCheckForPushToTalkKeybindClick);
        CameraSensitivitySlider.onValueChanged.AddListener(HandleCameraSensitivityDragged);
        BrightnessSlider.onValueChanged.AddListener(HandleBrightnessSliderDragged);
        HUDVisibilityDropdown.onValueChanged.AddListener(HandleHUDDropdownClicked);
        HintsToggle.onValueChanged.AddListener(HandleHintsToggleClicked);
    }

    // For testing FPS
    //void Update()
    //{
    //    if (Time.frameCount % 60 == 0)
    //    {
    //        //Debug.Log("Vsync on: " + (QualitySettings.vSyncCount > 0));
    //        //Debug.Log("Target frame rate: " + Application.targetFrameRate);
    //        //Debug.Log("Current fps: " + (1f / Time.deltaTime));
    //    }
    //}

    public void HandleFullScreenToggleClicked(bool isOn)
    {
        // Applies fullscreen or windowed mode
        Screen.fullScreen = isOn;

        // Saves players preferece (1 = true, 0 = false)
        PlayerPrefs.SetInt("Fullscreen", isOn ? 1 : 0);

        // Writes changes to disk
        PlayerPrefs.Save();
    }

    public void HandleResolutionDropdownClicked(int index)
    {
        int width = 1280;
        int height = 720;

        // Resolution options
        switch (index)
        {
            case 0:
                width = 1280; height = 720;
                break;
            case 1:
                width = 1920; height = 1080;
                break;
            case 2:
                width = 2560; height = 1440;
                break;
            case 3:
                width = 3840; height = 2160;
                break;
            default:
                width = 1280; height = 720;
                break;
        }

        // Applies resolution
        Screen.SetResolution(width, height, Screen.fullScreen);

        // Saves player preferences
        PlayerPrefs.SetInt("Resolution", index);

        // Writes changes to disk
        PlayerPrefs.Save();
    }

    public void HandleVSyncToggleClicked(bool isOn)
    {
        QualitySettings.vSyncCount = isOn ? 1 : 0;

        // if vsync is on, let it control the frame rate
        if (isOn)
        {
            Application.targetFrameRate = -1;
        }
        else
        {
            HandleMaxFrameRateDropDownClicked(FrameRateDropdown.value);
        }

        PlayerPrefs.SetInt("VSync", isOn ? 1 : 0);

        PlayerPrefs.Save();

        FrameRateDropdown.interactable = !isOn;

        FrameRateGroup.alpha = isOn ? 0.2f : 1f;
        FrameRateLabel.alpha = isOn ? 0.2f : 1f;
    }

    public void HandleMaxFrameRateDropDownClicked(int index)
    {
        int FPS;

        switch (index)
        {
            case 0:
                FPS = 30;
                break;
            case 1:
                FPS = 60;
                break;
            case 2:
                FPS = 120;
                break;
            case 3:
                FPS = 144;
                break;
            case 4:
                FPS = 240;
                break;
            case 5:
                FPS = -1; // unlimited
                break;
            default:
                FPS = 60;
                break;
        }

        if (QualitySettings.vSyncCount == 0)
        {
            Application.targetFrameRate = FPS;
        }

        PlayerPrefs.SetInt("MaxFrameRate", index);

        PlayerPrefs.Save();
    }

    public void HandleMasterVolumeDragged(float volume)
    {
        MasterMixer.SetFloat("Master", Mathf.Log10(volume) * 20);

        // Updates volume text
        int percent = Mathf.RoundToInt(volume * 100);
        ActualMasterVolumeLabel.text = percent.ToString();

        // Saves player preference
        PlayerPrefs.SetFloat("MasterVolume", volume);

        // Writes to disk
        PlayerPrefs.Save();
    }

    public void HandleMusicVolumeDragged(float volume)
    {
        MasterMixer.SetFloat("Music", 20 * Mathf.Log10(Mathf.Max(volume, 0.0001f)));

        // Updates volume text
        int percent = Mathf.RoundToInt(volume * 100);
        ActualMusicVolumeLabel.text = percent.ToString();

        // Saves player preference
        PlayerPrefs.SetFloat("MusicVolume", volume);

        // Writes to disk
        PlayerPrefs.Save();
    }

    public void UnmuteSFXVolume()
    {
        HandleSFXVolumeDragged(PlayerPrefs.GetFloat("SFXVolume", 0.5f));
    }

    public void HandleSFXVolumeDragged(float volume)
    {
        if (PrimaryScript.Instance == null || ReferenceAssistor.Instance.audio_manager.GetSFXMuted() == false)
        {
            MasterMixer.SetFloat("SFX", 20 * Mathf.Log10(Mathf.Max(volume, 0.0001f)));
        }

        // Updates volume text
        int percent = Mathf.RoundToInt(volume * 100);
        ActualSFXVolumeLabel.text = percent.ToString();

        // Saves player preference
        PlayerPrefs.SetFloat("SFXVolume", volume);

        // Writes to disk
        PlayerPrefs.Save();
    }

    public void HandleVoiceChatVolumeDragged(float volume)
    {
        MasterMixer.SetFloat("Voice", 20 * Mathf.Log10(Mathf.Max(volume, 0.0001f)));

        // Updates volume text
        int percent = Mathf.RoundToInt(volume * 100);
        ActualVoiceChatVolumeLabel.text = percent.ToString();

        // Saves player preference
        PlayerPrefs.SetFloat("VoiceVolume", volume);

        // Writes to disk
        PlayerPrefs.Save();
    }

    public static VoiceChat GetVoiceChat()
    {
        foreach (GameObject plr in GameObject.FindGameObjectsWithTag("Player"))
        {
            if (plr.GetComponent<NetworkObject>() != null && plr.GetComponent<NetworkObject>().IsOwner)
            {
                return plr.GetComponent<VoiceChat>();
            }
        }

        return null;
    }

    public void HandleVoiceChatDropdownClicked(int index)
    {
        // Apply settings
        VoiceChat myVoiceChat = GetVoiceChat();
        if (myVoiceChat != null)
        {
           myVoiceChat.TransmitVoiceSettingRPC(index);
        }

        // Saves player preferences
        PlayerPrefs.SetInt("VoiceChatOptions", index);

        // Writes changes to disk
        PlayerPrefs.Save();

        PushToTalkKeybindGroup.gameObject.SetActive(index == 2);
    }

    public void SetPushToTalkKey(KeyCode key)
    {
        if (KEYCODE_ABBREVIATIONS.ContainsKey(key) == true)
        {
            ActualPushToTalkKeybindLabel.text = KEYCODE_ABBREVIATIONS[key];
        }
        else
        {
            ActualPushToTalkKeybindLabel.text = key.ToString();
        }
        PushToTalkKeybindGroup.alpha = 1.0f;

        // Apply settings
        VoiceChat myVoiceChat = GetVoiceChat();
        if (myVoiceChat != null)
        {
            myVoiceChat.SetPushToTalkKey(key);
        }

        // Saves player preferences
        PlayerPrefs.SetString("PushToTalkButton", key.ToString());

        // Writes changes to disk
        PlayerPrefs.Save();
    }

    public void OnCheckForPushToTalkKeybindClick()
    {
        if (PushToTalkKeybindCoroutine == null)
        {
            PushToTalkKeybindCoroutine = StartCoroutine(PushToTalkKeybindChecker());
        }
        else
        {
            StopCoroutine(PushToTalkKeybindCoroutine);
            PushToTalkKeybindCoroutine = null;
            PushToTalkKeybindGroup.alpha = 1.0f;
        }
    }

    IEnumerator PushToTalkKeybindChecker()
    {
        float elapsedTime = 0.0f;
        while (PushToTalkKeybindGroup.gameObject.activeInHierarchy == true)
        {
            elapsedTime += Time.deltaTime;

            // Flash field
            if (Mathf.PingPong(elapsedTime, 0.2f) > 0.1f)
            {
                PushToTalkKeybindGroup.alpha = 1.0f;
            }
            else
            {
                PushToTalkKeybindGroup.alpha = 0.2f;
            }

            // Check for input
            if (Input.anyKey)
            {
                for (int i = 0; i < PUSH_TO_TALK_KEYBIND_CANDIDATE_BUTTONS.Length; i++)
                {
                    if (Input.GetKeyDown(PUSH_TO_TALK_KEYBIND_CANDIDATE_BUTTONS[i]))
                    {
                        SetPushToTalkKey(PUSH_TO_TALK_KEYBIND_CANDIDATE_BUTTONS[i]);
                        PushToTalkKeybindCoroutine = null;
                        yield break;
                    }
                }
            }

            yield return null;
        }

        PushToTalkKeybindGroup.alpha = 1.0f;
        PushToTalkKeybindCoroutine = null;
    }

    public static int GetVoiceChatSetting()
    {
        return PlayerPrefs.GetInt("VoiceChatOptions", 0);
    }

    public static KeyCode GetPushToTalkKeybind()
    {
        return (KeyCode)Enum.Parse(typeof(KeyCode), PlayerPrefs.GetString("PushToTalkButton", "V"));
    }

    public float GetSFXVolume()
    {
        return PlayerPrefs.GetFloat("SFXVolume", 0.5f);
    }

    public float GetCameraSensitivity()
    {
        float mouseSensitivity = PlayerPrefs.GetFloat("CameraSensitivity");

        // Converts slider value (0-1) to (.25-3)
        float actualSensitivity = Mathf.Lerp(0.25f, 3f, mouseSensitivity);

        return actualSensitivity;
    }

    public void HandleBrightnessSliderDragged(float brightness)
    {
        int percent = Mathf.RoundToInt(brightness * 100);
        ActualBrightnessLabel.text = percent.ToString();

        PlayerPrefs.SetFloat("Brightness", brightness);
        PlayerPrefs.Save();

        GameObject loadHandler = GameObject.FindGameObjectWithTag("LoadHandler");
        if (loadHandler == null)
        {
            return;
        }
        loadHandler.GetComponent<LoadHandler>().adjustBrightness(brightness);
    }

    public void HandleCameraSensitivityDragged(float mouseSensitivity)
    {
        // Saves camera preference
        PlayerPrefs.SetFloat("CameraSensitivity", mouseSensitivity);

        // Writes changes to disk
        PlayerPrefs.Save();

        // Converts to % and updates sensitivity text
        int percent = Mathf.RoundToInt(mouseSensitivity * 100f);
        ActualCameraSensitivityLabel.text = percent.ToString();

        if (PrimaryScript.Instance != null)
        {
            // Send the sensitivity to PrimaryScript
            PrimaryScript.Instance.setCameraSensitivity(GetCameraSensitivity());
        }
    }

    public void HandleHUDDropdownClicked(int index)
    {
        if (PrimaryScript.Instance != null)
        {
            // Sends the index to PrimaryScript
            PrimaryScript.Instance.setHUD(index);
        }

        // Saves player preferences
        PlayerPrefs.SetInt("HUDVisibility", index);

        // Writes changes to disk
        PlayerPrefs.Save();

        HintsToggle.interactable = index < 2;
        HintsLabel.alpha = index < 2 ? 1f : 0.2f;
        HintsGroup.alpha = index < 2 ? 1f : 0.2f;
    }

    public void HandleHintsToggleClicked(bool isOn)
    {
        if (PrimaryScript.Instance != null)
        {
            // Sends the bool to PrimaryScript
            PrimaryScript.Instance.setHintsEnabled(isOn);
        }

        // Saves players preferece (1 = true, 0 = false)
        PlayerPrefs.SetInt("Hints", isOn ? 1 : 0);

        // Writes changes to disk
        PlayerPrefs.Save();
    }

    public void HandleVideoTabClicked()
    {
        SwitchTabs(VideoTab);
    }

    public void HandleAudioTabClicked()
    {
        SwitchTabs(AudioTab);
    }

    public void HandleGameTabClicked()
    {
        SwitchTabs(GameTab);
    }

    public void HandleXButtonClick()
    {
        // Closes settings menu
        SettingsMenu.SetActive(false);

        if (MainMenu != null)
        {
            // Opens main menu
            MainMenu.SetActive(true);
        }

        if (PauseMenu != null)
        {
            // Opens main menu
            PauseMenu.SetActive(true);
        }
    }

    public void SwitchTabs(GameObject target)
    {
        VideoTab.SetActive(false);
        AudioTab.SetActive(false);
        GameTab.SetActive(false);

        target.SetActive(true);
    }
}