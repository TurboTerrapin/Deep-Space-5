/*
    PlayerManager.cs
    - Handles loading and managing of players/scenes
    - Handles when a player quits to take them back to the TitleScreen
    Contributor(s): Jake Schott
    Last Updated: 12/16/2026
*/

using System.Collections;
using System.Collections.Generic;
using Steamworks;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public class PlayerManager : NetworkBehaviour
{
    //CLASS CONSTANTS
    private static float LOAD_IN_DELAY = 1.5f; //how long it takes after all players have their scenes loaded to actually unlock them

    public GameObject spawn_points;
    public GameObject players_holder;
    public GameObject audio_manager;

    private GameObject local_player;
    private LoadHandler load_handler;
    private LobbyHandler lobby_handler;

    private Dictionary<ulong, GameObject> player_prefabs = new Dictionary<ulong, GameObject>(); //key steam ID, value player prefab
    private Dictionary<ulong, bool> players_ready = new Dictionary<ulong, bool>(); //key steam ID, value ready or not
    private bool game_initialized = false;

    //---------------------------------------------------------------------------------------//
    //----------------------------------INITIAL LOAD-IN--------------------------------------//
    //---------------------------------------------------------------------------------------//

    private void Awake()
    {
        lobby_handler = GameObject.Find("LobbyHandler").GetComponent<LobbyHandler>();
        foreach (ulong steam_id in lobby_handler.getPlayerSteamIDsInLobby())
        {
            if (steam_id != 0) //ignore empty slots
            {
                players_ready.Add(steam_id, false);
            }
        }
    }

    //called by LoadHandler after BridgeEnvironment is loaded in
    public void addPlayer(GameObject client_player, LoadHandler lh)
    {
        local_player = client_player;
        local_player.GetComponent<NetworkObject>().TrySetParent(players_holder.transform);
        load_handler = lh;

        individualBridgeEnvironmentLoadedRPC(SteamClient.SteamId);

        if (NetworkManager.Singleton.IsHost == true && SceneManager.GetActiveScene().name.CompareTo("TrainingEnvironment") != 0)
        {
            StartCoroutine(waitForOthers());
        }
        else if (SceneManager.GetActiveScene().name.CompareTo("TrainingEnvironment") == 0)
        {
            player_prefabs.Add(SteamClient.SteamId, client_player);
        }
    }

    //returns how many players have loaded in current scene
    private int getNumReadyPlayers()
    {
        int num_ready_players = 0;
        List<ulong> player_steam_ids = lobby_handler.getPlayerSteamIDsInLobby();
        for (int i = 0; i < player_steam_ids.Count; i++)
        {
            if (player_steam_ids[i] != 0 && players_ready[player_steam_ids[i]] == true)
            {
                num_ready_players++;
            }
        }
        return num_ready_players;
    }

    //reset ready players
    public void resetReadyPlayers()
    {
        List<ulong> player_steam_ids = lobby_handler.getPlayerSteamIDsInLobby();
        for (int i = 0; i < player_steam_ids.Count; i++)
        {
            if (players_ready.ContainsKey(player_steam_ids[i]) == true)
            {
                players_ready[player_steam_ids[i]] = false;
            }
        }
    }

    //only run by the host
    IEnumerator waitForOthers()
    {
        //wait until all connected players have loaded in
        while (getNumReadyPlayers() < NetworkManager.Singleton.ConnectedClientsIds.Count)
        {
            yield return null;
        }

        //parent all players to players_holder
        foreach (GameObject plr in GameObject.FindGameObjectsWithTag("Player"))
        {
            NetworkObject plr_no = plr.GetComponent<NetworkObject>();
            if (plr_no != null)
            {
                plr_no.TrySetParent(players_holder.transform, true);
            }
        }

        //ensure all players are on the same page
        collectiveBridgeEnvironmentLoadedRPC();
    }

    //called when ONE player is done loading into BridgeEnvironment for the first time
    [Rpc(SendTo.Everyone)]
    private void individualBridgeEnvironmentLoadedRPC(ulong steam_id)
    {
        if (NetworkManager.Singleton.IsHost == true)
        {
            players_ready[steam_id] = true;
        }
    }

    //called when EVERYONE in the lobby is done loading into BridgeEnvironment for the first time
    [Rpc(SendTo.Everyone)]
    private void collectiveBridgeEnvironmentLoadedRPC()
    {
        //store every player in player_prefabs and rename to STEAMNAME_STEAMID
        foreach (GameObject plr in GameObject.FindGameObjectsWithTag("Player"))
        {
            ulong player_steam_id = lobby_handler.getPlayerSteamID(plr.GetComponent<NetworkObject>().OwnerClientId);
            int player_index = lobby_handler.getPlayerIndex(player_steam_id);
            plr.name = lobby_handler.getPlayerSteamNamesInLobby()[player_index] + "_" + lobby_handler.getPlayerSteamIDsInLobby()[player_index];
            player_prefabs.Add(player_steam_id, plr);
        }

        //position local player
        local_player.transform.localPosition = spawn_points.transform.GetChild(lobby_handler.getPlayerIndex(lobby_handler.getPlayerSteamID(NetworkManager.Singleton.LocalClientId))).localPosition;

        //inform crew manifest of player name
        ReferenceAssistor.Instance.module_handlers[4].GetComponent<CrewManifest>().reportAsReady();

        //initialize pause menu lobby
        ((BridgePrimaryScript)PrimaryScript.Instance).initializePauseMenuLobby();
        UniversalSettingsController.GetVoiceChat().TransmitVoiceChatSetting();

        //send out player customization info
        CustomizeCharacterData data = CustomizeCharacterMenu.GetCharacterData();
        ColorUtility.TryParseHtmlString("#" + data.CurrentHairHexValue, out Color hair_color);
        ColorUtility.TryParseHtmlString("#" + data.CurrentEyeHexValue, out Color eye_color);
        ColorUtility.TryParseHtmlString("#" + data.CurrentSkinToneHexValue, out Color skin_color);
        syncCharacterCustomizationRPC(local_player.GetComponent<NetworkObject>().OwnerClientId, hair_color, eye_color, skin_color, data.SelectedHairOption, data.SelectedClothingOption);

        //reset ready player counter to 0 to prepare for scenario load instead of BridgeEnvironment load
        resetReadyPlayers();
        if (NetworkManager.Singleton.IsHost == true)
        {
            ScenarioManager.intializeScenarioDatabase(ReferenceAssistor.Instance.scenario_manager.gameObject);
            ReferenceAssistor.Instance.scenario_manager.loadNextScene();
        }
    }

    //tells other clients this client's customization package
    [Rpc(SendTo.NotMe)]
    public void syncCharacterCustomizationRPC(ulong owner_client_id, Color hair_color, Color eye_color, Color skin_color, int hair_type, int clothing_type)
    {
        //get corresponding player
        GameObject corresponding_player = null;
        foreach (GameObject plr in GameObject.FindGameObjectsWithTag("Player"))
        {
            if (plr.GetComponent<NetworkObject>() != null && plr.GetComponent<NetworkObject>().OwnerClientId == owner_client_id)
            {
                corresponding_player = plr;
                break;
            }
        }

        //stop if player not found
        if (corresponding_player == null)
        {
            return;
        }

        //update customization
        CharacterCustomization cc = corresponding_player.GetComponent<CharacterCustomization>();
        cc.ApplyHairColor(hair_color);
        cc.ApplyEyeColor(eye_color);
        cc.ApplySkinTone(skin_color);
        cc.ApplyClothingType(clothing_type);
        cc.ApplyHairType(hair_type);
    }

    //called when loading or transitioning is complete
    [Rpc(SendTo.Everyone)]
    private void unlockPlayersRPC()
    {
        foreach (GameObject plr in player_prefabs.Values)
        {
            if (plr != null)
            {
                unfreezePlayer(plr);
            }
        }
        PrimaryScript.Instance.unlockPlayer(local_player);
        load_handler.endLoad(true);
        audio_manager.GetComponent<AudioManager>().InitializeAudio();
        if (NetworkManager.Singleton.IsHost == true)
        {
            endTransitionRPC(ReferenceAssistor.Instance.scenario_manager.getCurrentScenarioIndex());
        }
    }

    //---------------------------------------------------------------------------------------//
    //--------------------------------RESTART/QUIT HANDLING----------------------------------//
    //---------------------------------------------------------------------------------------//

    public static void clearDontDestroyOnLoads(bool destroy_event_system)
    {
        List<string> to_destroy = new List<string>() { "Origin", "GameManagerScripts", "PlayerUICanvas", "Seats", "PlayersHolder" };
        if (destroy_event_system == true)
        {
            to_destroy.Add("EventSystem");
        }
        foreach (string d in to_destroy)
        {
            GameObject attempt_to_destroy = GameObject.Find(d);
            if (attempt_to_destroy != null)
            {
                GameObject.Destroy(attempt_to_destroy);
            }
        }
    }

    //called by PauseMenuController.cs and FailureHandler.cs
    public static void leaveGame()
    {
        if (GameNetworkManager.Instance != null)
        {
            GameNetworkManager.Instance.MarkAsDisconnected();
        }
        if (NetworkManager.Singleton != null)
        {
            GameObject.Destroy(NetworkManager.Singleton.gameObject);
        }
        clearDontDestroyOnLoads(true);
        CameraMove.HideMainCamera();
        GameObject.Find("LoadHandler").GetComponent<LoadHandler>().startLoad();
        SceneManager.LoadScene("TitleScreen", LoadSceneMode.Single);
        SceneData.targetUI = "MainMenu";
    }

    public static void freezePlayer(GameObject player)
    {
        player.transform.GetComponent<Rigidbody>().angularVelocity = Vector3.zero;
        player.transform.GetComponent<Rigidbody>().linearVelocity = Vector3.zero;
        player.transform.GetComponent<CapsuleCollider>().excludeLayers = LayerMask.NameToLayer("Everything");
        player.transform.GetComponent<Rigidbody>().excludeLayers = LayerMask.NameToLayer("Everything");
        player.transform.GetComponent<Rigidbody>().useGravity = false;
    }

    public static void unfreezePlayer(GameObject player)
    {
        player.GetComponent<CapsuleCollider>().excludeLayers = LayerMask.GetMask("None");
        player.GetComponent<Rigidbody>().excludeLayers = LayerMask.GetMask("None");
        player.GetComponent<Rigidbody>().useGravity = true;
    }

    //called by FailureHandler.cs
    public void freezeAllPlayers()
    {
        foreach (GameObject plr in GameObject.FindGameObjectsWithTag("Player"))
        {
            freezePlayer(plr);
        }
    }

    public void freezePlayer(ulong steam_id)
    {
        if (player_prefabs.ContainsKey(steam_id) == false)
        {
            return;
        }
        freezePlayer(player_prefabs[steam_id]);
    }

    public void unfreezePlayer(ulong steam_id)
    {
        if (player_prefabs.ContainsKey(steam_id) == false)
        {
            return;
        }
        unfreezePlayer(player_prefabs[steam_id]);
    }

    //---------------------------------------------------------------------------------------//
    //----------------------------------USEFUL INFORMATION-----------------------------------//
    //---------------------------------------------------------------------------------------//

    //returns the player prefab of the local client
    public GameObject getLocalPlayer()
    {
        return local_player;
    }

    //returns the player with the corresponding steam ID
    public GameObject getPlayer(ulong steam_id)
    {
        if (player_prefabs.ContainsKey(steam_id) == true)
        {
            return player_prefabs[steam_id];
        }
        return null;
    }

    //returns the steam ID for the corresponding player
    public ulong getSteamID(GameObject player)
    {
        foreach (KeyValuePair<ulong, GameObject> kvp in player_prefabs)
        {
            if (kvp.Value == player)
            {
                return kvp.Key;
            }
        }
        return 0;
    }

    //---------------------------------------------------------------------------------------//
    //------------------------------------SCENARIO LOADING-----------------------------------//
    //---------------------------------------------------------------------------------------//

    //called by LoadHandler.cs
    public void signifySceneLoaded()
    {
        //assign ReferenceAssistor the new WorldRoot
        ReferenceAssistor.Instance.assignWorldRoot(GameObject.FindGameObjectWithTag("WorldRoot"));

        //let others know you have loaded the scenario
        sceneLoadedRPC(SteamClient.SteamId);
    }

    [Rpc(SendTo.Everyone)]
    private void endTransitionRPC(int current_scenario_index)
    {
        //end transition (whether looking at the cinematic shot or load screen)
        ReferenceAssistor.Instance.transition_handler.EndTransition();

        //end load (whether looking at the cinematic shot or load screen)
        load_handler.endLoad(false);

        if (current_scenario_index >= 0) //begin the scenario
        {
            ReferenceAssistor.Instance.scenario_manager.startScenario();
        }
        else //begin end sequence
        {
            ReferenceAssistor.Instance.end_sequence_manager.startEndSequence();
            return;
        }

        //reactivate camera
        local_player.GetComponent<CameraMove>().ReactivateCamera();
        local_player.GetComponent<CameraMove>().FaceWindow();

        //reactivate control checking
        PrimaryScript.Instance.activate();

        //update logs
        LogMenuController.OnScenarioEncountered(current_scenario_index);

        //unmute audio and activate computer voice that was muted/deactivated during scenario transition
        ReferenceAssistor.Instance.audio_manager.ActivateComputerVoice();
        ReferenceAssistor.Instance.audio_manager.UnmuteSFX();
    }

    //fired when a client's AsyncOperation for loading a scenario or EndSequence (not BridgeEnvironment) is complete
    [Rpc(SendTo.Everyone)]
    private void sceneLoadedRPC(ulong steam_id)
    {
        players_ready[steam_id] = true;

        //if host, check if all players are ready
        if (NetworkManager.Singleton.IsHost == true)
        {
            if (getNumReadyPlayers() >= lobby_handler.getNumberOfPlayersInNetworkManagerLobby())
            {
                resetReadyPlayers();
                if (SceneManager.GetActiveScene().name.CompareTo("EndSequence") == 0) //end sequence
                {
                    ReferenceAssistor.Instance.end_sequence_manager.prepEndSequenceRPC();
                }
                else //normal scenario
                {
                    ReferenceAssistor.Instance.scenario_manager.prepScenario(!game_initialized);
                }
                if (game_initialized == false)
                {
                    //wait LOAD_IN_DELAY
                    StartCoroutine(unlockPlayersDelay(true));
                }
                else
                {
                    //wait LOAD_IN_DELAY
                    StartCoroutine(unlockPlayersDelay(false));
                }
            }
        }
    }

    //only run by host
    IEnumerator unlockPlayersDelay(bool initial_load)
    {
        yield return new WaitForSeconds(LOAD_IN_DELAY);
        if (initial_load == true)
        {
            game_initialized = true;
            unlockPlayersRPC(); //only run once at the start of the game
        }
        else
        {
            GameObject transition_canvas = ReferenceAssistor.Instance.transition_handler.TransitionCanvas;
            while (transition_canvas.activeSelf == true) //ensure that host's transition is done before starting new scenario
            {
                yield return null;
            }
            endTransitionRPC(ReferenceAssistor.Instance.scenario_manager.getCurrentScenarioIndex());
        }
    }
}