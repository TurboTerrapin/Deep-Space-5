/*
    ShipBeacon.cs
    - Handles inputs for ship beacon
    - Turns dial, changes screen
    - Handles flashing of circle
    - Flashes collectible items in space when ship beacon is active
    Contributor(s): Jake Schott
    Last Updated: 12/1/2026
*/

using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class ShipBeacon : NetworkBehaviour, IControllable, IPowerable, IIKTargetable
{
    //CLASS CONSTANTS
    private static float SWITCH_TIME = 1.0f;
    private static float BEACON_FLASH_TIME = 1.0f;
    private static float COLLECTIBLE_FLASH_TIME = 0.25f;
    private static float MAX_POWER_CONSUMPTION = 0.2f; //equates to 2 circles

    private string CONTROL_NAME = "SHIP BEACON";
    private static string INFO_MESSAGE = "Enables/disables transponder used for ship identification by foreign vessels. Also triggers light flash for collectible items.";
    private List<string> CONTROL_DESCS = new List<string> { "ENABLE", "DISABLE" };
    private List<int> CONTROL_INDEXES = new List<int>() { 6 };
    private List<Button> BUTTONS = new List<Button>();

    public GameObject ship_beacon_dial;
    public GameObject ship_beacon_display; //used to display the circle/flashing circle

    private bool is_powered = false;
    private Coroutine power_loss_coroutine = null;
    private bool beacon_enabled = false;
    private Coroutine beacon_switch_coroutine = null;
    private Coroutine beacon_flash_coroutine = null;
    private Coroutine collectible_flash_coroutine = null;

    private static HUDInfo hud_info = null;

    [Header("IK Targetable Details")]
    public List<GameObject> IK_targets = null;
    public List<AnimatorHandler.HandInteractionType> hand_interaction_types = null;
    public List<float> hand_poses = null;
    public bool does_right_hand_flip = false;
    public Vector3 right_hand_offset = Vector3.zero;
    [Tooltip("Set to -1 for no lerp")]
    public float lerp_speed = 5f;
   
    private void Start()
    {
        hud_info = new HUDInfo(CONTROL_NAME, MAX_POWER_CONSUMPTION);
        BUTTONS.Add(new Button(CONTROL_DESCS[0], CONTROL_INDEXES[0], false, true)); //enable button
        hud_info.setButtons(BUTTONS);
        hud_info.setInfo(INFO_MESSAGE);

        displayAdjustment();
    }

    public HUDInfo getHUDinfo(GameObject current_target)
    {
        return hud_info;
    }

    public Transform getIKTarget(GameObject current_target)
    {
        if (beacon_enabled) return IK_targets[0].transform;
        return IK_targets[1].transform;
    }

    public AnimatorHandler.HandInteractionType getHandInteractionType()
    {
        if (beacon_enabled) return hand_interaction_types[0];
        return hand_interaction_types[1];
    }

    public float getHandPose()
    {
        if (beacon_enabled) return hand_poses[0];
        return hand_poses[1];
    }

    public bool getRightHandFlip()
    {
        return does_right_hand_flip;
    }
    public Vector3 getRightHandOffset()
    {
        return right_hand_offset;
    }

    public float getLerpSpeed()
    {
        return lerp_speed;
    }

    public bool getBeaconEnabled()
    {
        return beacon_enabled;
    }

    private void onBeaconChange()
    {
        GameObject scenario_handler = GameObject.FindGameObjectWithTag("ScenarioHandler");
        if (scenario_handler != null && scenario_handler.GetComponent<IShipBeaconCommunicable>() != null)
        {
            scenario_handler.GetComponent<IShipBeaconCommunicable>().onShipBeaconChange();
        }
    }

    private void displayAdjustment()
    {
        //update switch light
        if (beacon_enabled == true)
        {
            ship_beacon_dial.transform.GetChild(0).GetComponent<Renderer>().material = ReferenceAssistor.Instance.lit_neon;
        }
        else
        {
            ship_beacon_dial.transform.GetChild(0).GetComponent<Renderer>().material = ReferenceAssistor.Instance.unlit_neon;
            displayCollectiblesLightChange(true);
        }

        //update screen and collectible flashing
        if (beacon_flash_coroutine != null)
        {
            StopCoroutine(beacon_flash_coroutine);
        }
        if (collectible_flash_coroutine != null)
        {
            StopCoroutine(collectible_flash_coroutine);
        }
        beacon_flash_coroutine = null;
        collectible_flash_coroutine = null;
        ship_beacon_display.transform.GetChild(0).gameObject.SetActive(beacon_enabled);
        if (beacon_enabled == true)
        {
            ship_beacon_display.transform.GetChild(1).GetComponent<UnityEngine.UI.RawImage>().color = new Color(0.0f, 0.84f, 1.0f, 1.0f);
            beacon_flash_coroutine = StartCoroutine(beaconFlasher());
            collectible_flash_coroutine = StartCoroutine(collectibleFlasher());
        }
        else
        {
            displayCollectiblesLightChange(true);
            ship_beacon_display.transform.GetChild(1).GetComponent<UnityEngine.UI.RawImage>().color = new Color(0.0f, 0.84f, 1.0f, 0.2f);
        }
    }

    private void displayCollectiblesLightChange(bool illuminated)
    {
        if (ReferenceAssistor.Instance.world_root != null)
        {
            //update items in space
            foreach (Transform t in ReferenceAssistor.Instance.world_root.transform)
            {
                CollectibleItem ci = t.GetComponent<CollectibleItem>();
                if (ci != null && ci.getItemCategory() < 2)
                {
                    ci.setIlluminated(illuminated);
                }
            }
        }
    }

    IEnumerator collectibleFlasher()
    {
        while (true)
        {
            displayCollectiblesLightChange(false);
            yield return new WaitForSeconds(COLLECTIBLE_FLASH_TIME);

            displayCollectiblesLightChange(true);
            yield return new WaitForSeconds(COLLECTIBLE_FLASH_TIME);
        }
    }

    //infinite loop that runs when the beacon is active
    IEnumerator beaconFlasher()
    {
        ship_beacon_display.transform.GetChild(1).gameObject.SetActive(true);
        GameObject flashing_beacon = ship_beacon_display.transform.GetChild(0).gameObject;
        GameObject cover_up = flashing_beacon.transform.GetChild(0).gameObject;
        flashing_beacon.SetActive(true);
        while (true)
        {
            float anim_time = BEACON_FLASH_TIME;
            while (anim_time > 0.0f)
            {
                float dt = Mathf.Min(Time.deltaTime, 1.0f / 30.0f);
                anim_time = Mathf.Max(0.0f, anim_time - dt);

                float percent_to_full = 1.0f - (anim_time / BEACON_FLASH_TIME);
                float dot_size = Mathf.Lerp(0.002f, 0.015f, percent_to_full);

                flashing_beacon.GetComponent<RectTransform>().sizeDelta = new Vector2(dot_size, dot_size);
                cover_up.GetComponent<RectTransform>().sizeDelta = new Vector2(dot_size - (0.012f * (1.0f - percent_to_full)), dot_size - (0.012f * (1.0f - percent_to_full)));

                flashing_beacon.GetComponent<UnityEngine.UI.RawImage>().color = new Color(0.0f, 0.84f, 1.0f, anim_time / BEACON_FLASH_TIME);

                yield return null;
            }
        }
    }

    IEnumerator beaconSwitch()
    {
        bool enabling = !beacon_enabled;
        if (enabling == false)
        {
            beacon_enabled = false;
            ReferenceAssistor.Instance.power_manager.controlPowerChange(3, this.GetType().Name, 0.0f);
            hud_info.setPowerConsumption(0.0f);
            displayAdjustment();
            onBeaconChange();
        }

        float anim_time = SWITCH_TIME;
        while (anim_time > 0.0f)
        {
            float dt = Time.deltaTime;
            anim_time = Mathf.Max(0.0f, anim_time - dt);

            float switch_percentage = anim_time / SWITCH_TIME;
            if (enabling == true)
            {
                switch_percentage = 1.0f - switch_percentage;
            }

            ship_beacon_dial.transform.localRotation =
                Quaternion.Euler(ship_beacon_dial.transform.localEulerAngles.x, 
                                 ship_beacon_dial.transform.localEulerAngles.y, 
                                 Mathf.Lerp(180.0f, 90.0f, switch_percentage));

            yield return null;
        }

        if (enabling == true)
        {
            beacon_enabled = true;
            ReferenceAssistor.Instance.power_manager.controlPowerChange(3, this.GetType().Name, MAX_POWER_CONSUMPTION);
            hud_info.setPowerConsumption(MAX_POWER_CONSUMPTION);
            BUTTONS[0].updateDesc(CONTROL_DESCS[1]);
            displayAdjustment();
            onBeaconChange();
        }
        else
        {
            BUTTONS[0].updateDesc(CONTROL_DESCS[0]);
        }
        BUTTONS[0].updateInteractable(is_powered);

        beacon_switch_coroutine = null;
    }

    public void handleInputs(List<KeyCode> inputs, GameObject current_target, float dt, int position)
    {
        if (is_powered == false)
        {
            return;
        }

        if (PrimaryScript.checkInputIndex(CONTROL_INDEXES[0], inputs)) //click to enable/disable
        {
            if (beacon_switch_coroutine == null)
            {
                BUTTONS[0].toggle(0.2f);
                BUTTONS[0].updateInteractable(false);
                transmitEmergencyLightAdjustmentRPC(beacon_enabled);
            }
        }
    }

    //used by powerOff
    IEnumerator returnToZero(float power_off_time)
    {
        float starting_rotation = ship_beacon_dial.transform.localRotation.eulerAngles.z;

        float anim_time = power_off_time;
        while (anim_time > 0.0f)
        {
            anim_time = Mathf.Max(0.0f, anim_time - Time.deltaTime);
            ship_beacon_dial.transform.localRotation =
                Quaternion.Euler(ship_beacon_dial.transform.localEulerAngles.x, 
                                 ship_beacon_dial.transform.localEulerAngles.y, 
                                 Mathf.Lerp(starting_rotation, 180.0f, 1.0f - (anim_time / power_off_time)));

            yield return null;
        }

        power_loss_coroutine = null;
    }

    public void powerOn(int position)
    {
        is_powered = true;
        ship_beacon_display.SetActive(true);
        BUTTONS[0].updateInteractable(true);
    }

    public void powerOff(int position, float time)
    {
        is_powered = false;
        beacon_enabled = false;
        ship_beacon_display.SetActive(false);
        BUTTONS[0].updateInteractable(false);
        BUTTONS[0].untoggle();
        BUTTONS[0].updateDesc(CONTROL_DESCS[0]);
        displayAdjustment();
        onBeaconChange();
        hud_info.setPowerConsumption(0.0f);

        if (beacon_switch_coroutine != null)
        {
            StopCoroutine(beacon_switch_coroutine);
            beacon_switch_coroutine = null;
        }

        //return dial to off position
        if (power_loss_coroutine != null)
        {
            StopCoroutine(power_loss_coroutine);
        }
        power_loss_coroutine = StartCoroutine(returnToZero(time));
    }

    [Rpc(SendTo.Everyone)]
    private void transmitEmergencyLightAdjustmentRPC(bool be)
    {
        beacon_enabled = be;
        if (beacon_switch_coroutine != null)
        {
            StopCoroutine(beacon_switch_coroutine);
        }

        beacon_switch_coroutine = StartCoroutine(beaconSwitch());
        displayAdjustment();
    }
}