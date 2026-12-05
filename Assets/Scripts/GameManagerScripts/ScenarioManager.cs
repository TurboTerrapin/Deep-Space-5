/*
    ScenarioManager.cs
    - Handles loading and transitioning of scenarios
    Contributor(s): John Aylward, Jake Schott, Henryk Musial
    Last Updated: 12/4/2026
*/

using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public class ScenarioManager : NetworkBehaviour
{
    //CLASS CONSTANTS
    private static int[] COUNTDOWN_TIME = new int[] { 900, 720, 600, 420 }; //how long each round lasts before scenario failure based on difficulty
    private static int[][] SCENARIO_SEQUENCE = new int[][] //denotes number of scenarios and scenario tier (1-3) to reach Deep Space Five
    {
        new int[]{ 1, 1, 2, 2, 3 }, //easy
        new int[]{ 1, 2, 2, 3, 1, 3 }, //medium
        new int[]{ 2, 2, 1, 2, 1, 2, 3 }, //hard
        new int[]{ 2, 2, 3, 2, 2, 3, 2, 3 } //expert
    };
    private static int[][] UTILITY_COLLECTIBLE_RARITIES = new int[][] //corresponds to probe, escape pod, shield battery, burst container
    {
        new int[]{ 30, 5, 60, 10}, //easy
        new int[]{ 30, 10, 45, 15}, //medium
        new int[]{ 30, 15, 35, 20}, //hard
        new int[]{ 30, 20, 20, 30} //expert
    };
    private static int[][] TORPEDO_COLLECTIBLE_RARITIES = new int[][] //corresponds to photon, proton, ion, quantum, antimatter, chroniton
    {
        new int[]{ 10, 13,  25, 20, 20, 12}, //easy
        new int[]{ 18, 20, 18, 18, 16, 10}, //medium
        new int[]{ 21, 17, 10, 16, 12, 8}, //hard
        new int[]{ 45, 13, 8,  14, 8,  6} //expert
    };
    private static string[][] SCENARIO_POSSIBILITIES = new string[][]
    {
        new string[]{ "RedLightGreenLight", "Minefield", "BlackAndWhite", "Historian", "SinisterSymphony", "PartyMode", "GuardiansOfPeace" }, //tier 1 scenarios
        new string[]{ "Indestructibles", "Wreckage", "IntergalacticZoo", "PurpleAlert" }, //tier 2 scenarios
        new string[]{ "Temple", "BlackHole", "InvisibleEnemy", "MiserableMeevils", "ZybokProtocol" } //tier 3 scenarios
    };
    public const int BOUNDARY_SIZE = 5000; //diamater of boundary circle, referenced by PilotingSystem, NavigationMap, ProximityMap
    public const int BOUNDARY_ALTITUDE = 130; //how high/low the ship can go in either direction
    public const int START_DIST_OFFSET = 600; //how far back the ship starts in the entrance path
    public const int DIST_TO_ENDPOINT = 200; //how far into the exit path until endpoint reached
    public const float PATH_SIZE = 10.0f; //for entrance/exit paths, degrees of the boundary, does not reflect on NavigationMap so be careful!


    //different reasons for why a scenario ended
    public enum EndCondition
    {
        ReachedEndpoint,
        LeftBoundary,
        ShipDestroyed,
        TimeRanOut,
        SelfDestructed
    }

    private GameObject scenario_handler;
    private LobbyHandler lobby_handler;
    private ShipInventory ship_inventory;
    private ScenarioCountdown scenario_countdown;
    private ScenarioNavigation scenario_navigation;
    private PowerControl power_control;
    private Coroutine countdown_coroutine = null;

    private List<GameObject> active_escape_pods = new List<GameObject>();
    private bool endpoint_reached = false;
    private bool game_over = false;
    private List<string>[] already_defeated_scenarios = new List<string>[]
    {
        new List<string>(), //tier 1 scenarios
        new List<string>(), //tier 2 scenarios
        new List<string>() //tier 3 scenarios
    };
    private List<string> implemented_scenarios = new List<string>();
    private int num_scenarios_defeated = 0;
    private int current_scenario_index = -1;
    private int countdown_time_to_add = 0; //for controls/scenarios that want to add countdown time
    private int game_difficulty = 0; //assigned by LobbyHandler, goes easy, medium, hard, expert (0-3)

    //entrance/exit channel info
    private Vector2 entrance_position;
    private float entrance_rotation;
    private Vector2 exit_position;
    private float exit_rotation;

    private void Awake()
    {
        if (SceneManager.GetActiveScene().name.CompareTo("TrainingEnvironment") == 0)
        {
            return;
        }

        lobby_handler = GameObject.Find("LobbyHandler").GetComponent<LobbyHandler>();
        ship_inventory = ReferenceAssistor.Instance.spaceship.GetComponent<ShipInventory>();
        scenario_countdown = ReferenceAssistor.Instance.module_handlers[2].GetComponent<ScenarioCountdown>();
        scenario_navigation = ReferenceAssistor.Instance.module_handlers[2].GetComponent<ScenarioNavigation>();
        power_control = ReferenceAssistor.Instance.module_handlers[4].GetComponent<PowerControl>();
        game_difficulty = lobby_handler.getDifficulty();

        for (int tier = 0; tier < 3; tier++)
        {
            for (int scenario = 0; scenario < SCENARIO_POSSIBILITIES[tier].Length; scenario++)
            {
                for (int scene = 0; scene < SceneManager.sceneCountInBuildSettings; scene++)
                {
                    if (SceneUtility.GetScenePathByBuildIndex(scene).Contains(SCENARIO_POSSIBILITIES[tier][scenario]) == true)
                    {
                        implemented_scenarios.Add(SCENARIO_POSSIBILITIES[tier][scenario]);
                        break;
                    }
                }
            }
        }
    }

    public int getDifficulty()
    {
        return game_difficulty;
    }

    public int getCurrentScenarioIndex()
    {
        return current_scenario_index;
    }

    public bool getGameOver()
    {
        return game_over;
    }

    //called by CargoEject
    public void addActiveEscapePod(GameObject active_escape_pod)
    {
        if (active_escape_pods.Contains(active_escape_pod) == false)
        {
            active_escape_pods.Add(active_escape_pod);
        }
    }

    //called by CollectibleItem
    public void removeInactiveEscapePod(GameObject inactive_escape_pod)
    {
        active_escape_pods.Remove(inactive_escape_pod);
    }

    public GameObject getClosestEscapePodInRange(Vector3 pos_to_check, float range)
    {;
        if (active_escape_pods.Count == 0)
        {
            return null;
        }

        GameObject closest_escape_pod = null;
        float closest_dist = range;
        foreach (GameObject escape_pod in active_escape_pods)
        {
            float distance = Vector3.Distance(escape_pod.transform.position, pos_to_check);
            if (distance < closest_dist)
            {
                closest_dist = distance;
                closest_escape_pod = escape_pod;
            }
        }
        return closest_escape_pod;
    }

    public void spawnCollectibleItem(Vector3 local_spawn_point, int item_index)
    {
        spawnCollectibleItem(local_spawn_point, item_index, null);
    }

    //called by prepScenario()
    public void spawnCollectibleItem(Vector3 local_spawn_point, int item_index, ValuablePointMapMarker valuable_point_map_marker)
    {
        Transform world_root = ReferenceAssistor.Instance.world_root.transform;

        GameObject collectible_item = GameObject.Instantiate(ReferenceAssistor.Instance.collectible_items[item_index], world_root);
        collectible_item.transform.localRotation = Random.rotation;
        collectible_item.transform.localPosition = local_spawn_point;
        collectible_item.GetComponent<CollectibleItem>().setSerialNumber(ship_inventory.generateSerialNumber());
        collectible_item.GetComponent<Collider>().excludeLayers = LayerMask.GetMask("None");

        if (valuable_point_map_marker != null)
        {
            collectible_item.GetComponent<CollectibleItem>().setValuablePointMapMarker(valuable_point_map_marker);
        }

        collectible_item.GetComponent<NetworkObject>().SynchronizeTransform = true;
        collectible_item.GetComponent<NetworkObject>().SpawnWithOwnership(0, true);
        collectible_item.GetComponent<NetworkObject>().TrySetParent(world_root);
    }

    private int randomItemSelectorHelper(int[][] rarities)
    {
        int random_number = Random.Range(1, 101);
        int current_marker = 0;
        for (int i = 0; i < rarities[game_difficulty].Length; i++)
        {
            current_marker += rarities[game_difficulty][i];
            if (current_marker >= random_number)
            {
                return i;
            }
        }
        return rarities[0].Length - 1;
    }

    //returns 0-3 index of probe, escape pod, shield battery, or burst container based on game difficulty
    public int getRandomUtilityItemIndex()
    {
        return randomItemSelectorHelper(UTILITY_COLLECTIBLE_RARITIES);
    }

    //returns 0-5 index of photon, proton, ion, quantum, antimatter, or chroniton torpedo based on game difficulty
    public int getRandomTorpedoItemIndex()
    {
        return randomItemSelectorHelper(TORPEDO_COLLECTIBLE_RARITIES);
    }

    //sets entrance/exit channel points and rotations
    public void generatePaths()
    {
        entrance_position = SpawnLocationHelper.generatePathLocation();
        entrance_position.x *= -1.0f;
        entrance_rotation = Random.Range(-10.0f, 10.0f);
        exit_position = SpawnLocationHelper.generatePathLocation();
        exit_rotation = Random.Range(-10.0f, 10.0f);
        setNewPathsRPC(entrance_position, entrance_rotation, exit_position, exit_rotation);
    }

    //called when all players have loaded in at the very start
    public static void intializeScenarioDatabase(GameObject database)
    {
        foreach (Component c in database.GetComponents<IScenarioInitialization>())
        {
            if (c as IScenarioInitialization != null)
            {
                IScenarioInitialization isi = (IScenarioInitialization)c;
                isi.initializeDatabaseInformation();
            }
        }
    }

    //returns scenario name (ex. "RedLightGreenLight") of a randomly-selected eligible scenario in given tier (SCENARIO_POSSIBILITIES)
    private string identifyNextScenario(int tier)
    {
        List<string> possible_scenarios = new List<string>();
        for (int i = 0; i < SCENARIO_POSSIBILITIES[tier].Length; i++)
        {
            if (already_defeated_scenarios[tier].Contains(SCENARIO_POSSIBILITIES[tier][i]) == false && implemented_scenarios.Contains(SCENARIO_POSSIBILITIES[tier][i]) == true)
            {
                possible_scenarios.Add(SCENARIO_POSSIBILITIES[tier][i]);
            }
        }
        if (possible_scenarios.Count == 0)
        {
            return "";
        }
        return possible_scenarios[Random.Range(0, possible_scenarios.Count)];
    }

    //gets scenario index from name
    private int getScenarioIndexFromName(string name)
    {
        int scenario_index = -1;
        for (int tier = 0; tier < 3; tier++)
        {
            for (int index = 0; index < SCENARIO_POSSIBILITIES[tier].Length; index++)
            {
                scenario_index++;
                if (SCENARIO_POSSIBILITIES[tier][index].CompareTo(name) == 0)
                {
                    return scenario_index;
                }
            }
        }
        return -1;
    }

    //called when start of scenario transition
    public void loadNextScene()
    {
        endpoint_reached = false;
        ReferenceAssistor.Instance.spaceship.GetComponent<ShipMovement>().LockMovement();

        //check if ship has reached Deep Space Five
        if (num_scenarios_defeated == SCENARIO_SEQUENCE[game_difficulty].Length)
        {
            ReferenceAssistor.Instance.spaceship.transform.localRotation = Quaternion.Euler(0.0f, 0.0f, 0.0f);
            NetworkManager.Singleton.SceneManager.LoadScene("EndSequence", LoadSceneMode.Single);
            current_scenario_index = -1;
            return;
        }

        string next_scenario = ""; //used for override for testing (blank means obey sequence and random)

        if (next_scenario.CompareTo("") == 0)
        {
            int tier_to_select = SCENARIO_SEQUENCE[game_difficulty][num_scenarios_defeated] - 1; //-1 to make it index nicely 0-2 instead of 1-3
            if (already_defeated_scenarios[tier_to_select].Count == SCENARIO_POSSIBILITIES[tier_to_select].Length)
            {
                already_defeated_scenarios[tier_to_select].Clear();
            }
            next_scenario = identifyNextScenario(tier_to_select);
        }

        current_scenario_index = getScenarioIndexFromName(next_scenario);
        if (current_scenario_index == -1)
        {
            next_scenario = SCENARIO_POSSIBILITIES[0][0]; //default to RLGL
            current_scenario_index = 0; //default to RLGL
        }

        NetworkManager.Singleton.SceneManager.LoadScene(next_scenario, LoadSceneMode.Single);
    }

    //called by PlayerManager.sceneLoadedRPC() when all players have loaded the scenario scene
    public void prepScenario(bool first_scenario)
    {
        //initialize inventory if first scenario
        if (first_scenario == true)
        {
            ship_inventory.GetComponent<ShipInventory>().initializeInventory();
        }

        powerAllStationsRPC();

        //reset transmission frequencies
        ReferenceAssistor.Instance.module_handlers[1].GetComponent<FrequencyAdjuster>().resetFrequencies();

        //clear active escape pods
        active_escape_pods.Clear();

        //generate new entrance/exit path locations and angles
        generatePaths();

        //check for a scenario script and handle any sort of scenario prep (ex. starting an energy pattern, spawning cheeseballs)
        IScenario scenario_script = getScenarioScript();
        if (scenario_script != null)
        {
            scenario_script.prepScenario();
        }
    }

    //called by PlayerManager.endTransitionRPC()
    public void startScenario()
    {
        //host-only stuff
        if (NetworkManager.Singleton.IsHost == true)
        {
            enableScenarioTimer();
            ReferenceAssistor.Instance.stat_tracker.incrementStat("AnomaliesFaced");
            ReferenceAssistor.Instance.spaceship.GetComponent<ShipMovement>().UnlockMovement();
            ReferenceAssistor.Instance.power_manager.GetComponent<PowerRegulator>().initializePowerRegulator();
            ReferenceAssistor.Instance.module_handlers[1].GetComponent<EncryptionKeys>().initializeEncryptionKeys();
            ReferenceAssistor.Instance.module_handlers[2].GetComponent<EngineCoolantSupply>().initializeEngineTemperatureIncreaser();
            ReferenceAssistor.Instance.module_handlers[2].GetComponent<ComputerRegulator>().initializeComputerRegulator();
            ReferenceAssistor.Instance.module_handlers[3].GetComponent<ProcedureManual>().initiateProcedureManualHintDelay();
            ReferenceAssistor.Instance.module_handlers[4].GetComponent<PrefixCodeManager>().initiatePrefixCodeManager();
        }

        //all players stuff
        IScenario scenario_script = getScenarioScript();
        if (scenario_script != null)
        {
            scenario_script.initiateScenario();
        }
    }

    //called by SignalJammer.cs
    public void addCountdownTime(int time_to_add)
    {
        countdown_time_to_add += time_to_add;
    }

    IEnumerator scenarioCountdown()
    {
        int time_remaining = COUNTDOWN_TIME[getDifficulty()];
        countdownUpdateRPC(time_remaining);
        while (time_remaining > 0)
        {
            yield return new WaitForSeconds(1.0f);
            time_remaining += countdown_time_to_add;
            countdown_time_to_add = 0;
            time_remaining--;
            countdownUpdateRPC(time_remaining);
        }

        yield return new WaitForSeconds(2.0f); //2-second courtesy

        countdown_coroutine = null;
        endScenario(EndCondition.ReachedEndpoint);
    }

    private void enableScenarioTimer()
    {
        disableScenarioTimer();
        countdown_coroutine = StartCoroutine(scenarioCountdown());
    }

    private void disableScenarioTimer()
    {
        if (countdown_coroutine != null)
        {
            StopCoroutine(countdown_coroutine);
            countdown_coroutine = null;
        }
    }

    //returns the IScenario script component attached to ScenarioHandler as the first component beneath NetworkObject (if it exists)
    private IScenario getScenarioScript()
    {
        scenario_handler = GameObject.FindGameObjectWithTag("ScenarioHandler");
        if (scenario_handler != null)
        {
            if (scenario_handler.GetComponent<IScenario>() != null)
            {
                return scenario_handler.GetComponent<IScenario>();
            }
        }
        return null;
    }

    //called when a scenario ends by ShipMovement, ShipHealth, a scenario, or this
    public void endScenario(EndCondition reason)
    {
        //only run if host
        if (NetworkManager.IsHost == false)
        {
            return; 
        }

        disableScenarioTimer();

        //check if already did game over or reached endpoint
        if (game_over == true || endpoint_reached == true)
        {
            return;
        }

        if (reason == EndCondition.ReachedEndpoint) //only success condition is to reach endpoint
        {
            endpoint_reached = true;
            num_scenarios_defeated++;
            handleTransitionRPC(current_scenario_index, ReferenceAssistor.Instance.transition_handler.GetTransitionOption(), num_scenarios_defeated / (1.0f * SCENARIO_SEQUENCE[game_difficulty].Length));
            return;
        }

        game_over = true;
        string failure_report_message = "";

        //failure conditions
        if (reason == EndCondition.TimeRanOut)
        {
            failure_report_message = "Stolen ship designated SCC-3002 was apprehended and recovered after long-range scanners intercepted its signal at the conclusion of the periodic " + (COUNTDOWN_TIME[getDifficulty()] / 60).ToString() + "-minute tracking window.";
        }
        else if (reason == EndCondition.LeftBoundary)
        {
            string[] crew_members = new string[4] { "One crew member was found alive and has been", "Two crew members were found alive and have been",  "Three crew members were found alive and have been", "Four crew members were found alive and have been" };
            failure_report_message = "Stolen ship designated SCC-3002 mistakenly left long-range scanner blind zone and was immediately identified and apprehended. " + crew_members[lobby_handler.getNumberOfPlayersInNetworkManagerLobby() - 1] + " arrested.";
        }
        else if (reason == EndCondition.SelfDestructed)
        {
            failure_report_message = "Debris of stolen ship designated SCC-3002 was found after apparent self-destruction. No survivors found and ship has been sent to SCC authority for further investigation.";
        }
        else if (reason == EndCondition.ShipDestroyed)
        {
            failure_report_message = "Stolen ship designated SCC-3002 was discovered adrift in space with severe hull damage. No survivors found and ship has been deemed unsalvageable due to irreparable damage.";

            IScenario scenario_script = getScenarioScript();
            if (scenario_script != null)
            {
                failure_report_message = scenario_script.getDeathMessage();
            }
        }

        //reparent all players to prepare for reparenting later on should they restart
        foreach (GameObject plr in GameObject.FindGameObjectsWithTag("Player"))
        {
            plr.transform.parent = GameObject.Find("NetworkManager").transform.parent;
        }

        //destroy seats
        ReferenceAssistor.Instance.seat_manager.destroySeats();

        //turn off power
        ReferenceAssistor.Instance.power_manager.totalShutdown(false);

        handleFailureRPC(num_scenarios_defeated / (1.0f * SCENARIO_SEQUENCE[game_difficulty].Length), failure_report_message, (reason == EndCondition.TimeRanOut || reason == EndCondition.LeftBoundary));
    }

    //ensures every player has the same entrance/exit path locations and rotations
    [Rpc(SendTo.Everyone)]
    private void setNewPathsRPC(Vector2 ent_pos, float ent_rot, Vector2 exit_pos, float exit_rot)
    {
        entrance_position = ent_pos;
        entrance_rotation = ent_rot;
        exit_position = exit_pos;
        exit_rotation = exit_rot;

        scenario_navigation.updatePathLocations(entrance_position, entrance_rotation, exit_position, exit_rotation);
        ReferenceAssistor.Instance.spaceship.GetComponent<ShipMovement>().SetPaths(entrance_position, entrance_rotation, exit_position, exit_rotation);

        //if host, position the ship to entrance position and let the network sync the transform
        if (NetworkManager.Singleton.IsHost == true)
        {
            ReferenceAssistor.Instance.spaceship.GetComponent<ShipMovement>().PlaceShip(entrance_position, ent_rot);
        }
    }

    //called by handleTransitionRPC(), used to reset certain controls for next scenario
    private void controlResetHelper()
    {
        //resets PowerManager, PowerAllocation, and PowerRegulator
        ReferenceAssistor.Instance.power_manager.resetPowerManager();

        //reset BackgroundAnimator
        ReferenceAssistor.Instance.background_animator.enableAllScreens();

        //power down all stations
        for (int i = 0; i < 4; i++)
        {
            ReferenceAssistor.Instance.power_manager.disableStation(i);
        }

        //reset interaction manager
        ReferenceAssistor.Instance.interaction_manager.resetInteractions();

        //reset lights
        ReferenceAssistor.Instance.lights_manager.resetLights();

        //reset certain controls
        ReferenceAssistor.Instance.module_handlers[0].GetComponent<SpatialCompositionAnalyzer>().resetToDefault();
        ReferenceAssistor.Instance.module_handlers[0].GetComponent<TractorBeamOptions>().resetToDefault();
        ReferenceAssistor.Instance.module_handlers[0].GetComponent<DirectionalShifter>().resetToDefault();
        ReferenceAssistor.Instance.module_handlers[1].GetComponent<ThreatDetectors>().resetToDefault();
        ReferenceAssistor.Instance.module_handlers[1].GetComponent<ProximityMapOptions>().resetToDefault();
        ReferenceAssistor.Instance.module_handlers[1].GetComponent<LongRangeDirection>().resetToDefault();
        ReferenceAssistor.Instance.module_handlers[1].GetComponent<LifeformScanner>().resetToDefault();
        ReferenceAssistor.Instance.module_handlers[1].GetComponent<FrequencyAdjuster>().resetFrequencies();
        ReferenceAssistor.Instance.module_handlers[1].GetComponent<TorpedoBaySelector>().resetToDefault();
        ReferenceAssistor.Instance.module_handlers[2].GetComponent<EnergyPattern>().resetToDefault();
        ReferenceAssistor.Instance.module_handlers[2].GetComponent<PhaserFrequency>().resetToDefault();
        ReferenceAssistor.Instance.module_handlers[2].GetComponent<PhaserHeat>().resetToDefault();
        ReferenceAssistor.Instance.module_handlers[2].GetComponent<AuxiliaryPower>().resetAuxiliaryPower();
        ReferenceAssistor.Instance.module_handlers[2].GetComponent<EngineCoolantSupply>().resetToDefault();
        ReferenceAssistor.Instance.module_handlers[2].GetComponent<TorpedoLoader>().resetToDefault();
        ReferenceAssistor.Instance.module_handlers[2].GetComponent<CargoEject>().resetToDefault();
        ReferenceAssistor.Instance.module_handlers[2].GetComponent<ComputerRegulator>().resetToDefault();

        //destroy probe (if exists)
        ReferenceAssistor.Instance.module_handlers[1].GetComponent<ProbeController>().damageProbe(9999.9f);
    }

    [Rpc(SendTo.Everyone)]
    private void handleTransitionRPC(int defeated_scenario_index, int transition_option, float percent_to_DSF)
    {
        //update logs
        LogMenuController.OnScenarioBeaten(defeated_scenario_index);

        //prepare to load next scenario
        ReferenceAssistor.Instance.player_manager.resetReadyPlayers();

        //power down all stations and reset certain controls (power will be restored later)
        controlResetHelper();

        //reset and mute audio
        ReferenceAssistor.Instance.audio_manager.DeactivateComputerVoice();
        ReferenceAssistor.Instance.audio_manager.MuteSFX();
        ReferenceAssistor.Instance.audio_manager.ResetToDefault();

        //reset hints
        ReferenceAssistor.Instance.hints_manager.resetHints();

        //reset scenario light layer
        ReferenceAssistor.Instance.light_layer_two.gameObject.SetActive(false);

        //stop checking for controls/seats
        PrimaryScript.Instance.deactivate(true, false);
        ReferenceAssistor.Instance.player_manager.getLocalPlayer().GetComponent<CameraMove>().ResetCameraEffects();

        //show transition
        ReferenceAssistor.Instance.transition_handler.ShowTransition(transition_option, OverviewTracker.getStardate(percent_to_DSF), OverviewTracker.getDistanceToDSF(percent_to_DSF));

        //update overview screen in back of bridge
        ReferenceAssistor.Instance.module_handlers[4].GetComponent<OverviewTracker>().updateOverviewDisplay(percent_to_DSF);

        //if host, begin to load the next scenario
        if (NetworkManager.Singleton.IsHost == true)
        {
            loadNextScene();
        } 
    }

    [Rpc(SendTo.Everyone)]
    public void powerAllStationsRPC()
    {
        for (int i = 0; i < 4; i++)
        {
            ReferenceAssistor.Instance.power_manager.powerStation(i);
            power_control.turnDial(i, true);
        }
    }

    [Rpc(SendTo.Everyone)]
    private void handleFailureRPC(float percent_to_DSF, string failure_message, bool caught)
    {
        //set game over to true
        game_over = true;

        //stop checking for controls/seats
        PrimaryScript.Instance.deactivate(false, true);

        //mute default sounds
        ReferenceAssistor.Instance.audio_manager.MuteShipBeeps();
        ReferenceAssistor.Instance.audio_manager.MuteAmbientNoise();
        ReferenceAssistor.Instance.audio_manager.DeactivateComputerVoice();

        //display death screen using scenario number and death message
        ReferenceAssistor.Instance.failure_handler.displayDeathScreen(lobby_handler.getPlayerNamesInLobby(), lobby_handler.getPlayerSteamIDsInLobby(), OverviewTracker.getStardate(percent_to_DSF), failure_message, caught);
    }

    //used to update the boundary expiration timer in engineer position
    [Rpc(SendTo.Everyone)]
    private void countdownUpdateRPC(int time_remaining)
    {
        scenario_countdown.displayCountdownAdjustment(time_remaining);
    }
}