/*
    SublightBurst.cs
    - Handles enabling and triggering sublight bursts
    Contributor(s): Jake Schott
    Last Updated: 12/1/2026
*/

using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class SublightBurst : NetworkBehaviour, IControllable, IPowerable, IIKTargetable
{
    //CLASS CONSTANTS
    private static float MAX_POWER_CONSUMPTION = 0.3f; //equates to 3 circles
    private static Vector3 BUTTON_PUSH_DIRECTION = new Vector3(0.0f, -0.025f, 0.01f);
    private static float BUTTON_PUSH_TIME = 0.5f;
    private static Vector3 SWITCH_MOVEMENT_DIRECTION = new Vector3(0.0f, 0.005f, 0.0125f);
    private static float SWITCH_TIME = 0.5f;
    private static float BURST_POWER_ROTATION_SPEED = 150.0f;
    private static Color[] STATE_COLORS = new Color[] { new Color(0.2f, 0.2f, 0.2f), ReferenceAssistor.COLOR_OPTIONS[0], new Color(0.31f, 0.0f, 0.0f) }; //disabled, enabled with sufficient containers, enabled with insufficient containers

    private string CONTROL_NAME = "SUBLIGHT BURST";
    private List<string> INFO_MESSAGES = new List<string>() { "Controls power allocation for sublight bursts.", "Gives ship a temporary speed boost in the forward direction. Uses one burst container per jump." };
    private List<string> CONTROL_DESCS = new List<string> { "CHARGE", "DISABLE", "ACTIVATE" };
    private List<int> CONTROL_INDEXES = new List<int>() { 6, 6 };
    private List<Button>[] BUTTON_LISTS = new List<Button>[2] { new List<Button>(), new List<Button>() };

    public GameObject sublight_burst_display;
    public GameObject sublight_burst_switch;
    public GameObject sublight_burst_button;
    public AudioSource sublight_burst_sound;
    public AudioSource sublight_burst_ready_sound;
    private UnityEngine.UI.Image[] side_fill_bars = new UnityEngine.UI.Image[2];
    private ShipInventory ship_inventory;

    private bool is_powered = false;
    private bool currently_enabled = false;
    private bool currently_bursting = false;
    private float sublight_burst_factor = 0.0f;
    private Coroutine sublight_burst_switch_coroutine = null;
    private Coroutine sublight_burst_power_spinner_coroutine = null;
    private Coroutine sublight_burst_button_blink_coroutine = null;
    private Coroutine sublight_burst_activation_coroutine = null;
    private Coroutine power_loss_coroutine = null;

    private List<string> ray_targets = new List<string> { "sublight_burst_switch", "sublight_burst_button" };

    private static HUDInfo[] hud_infos = new HUDInfo[2];

    [Header("IK Targetable Details")]
    public List<GameObject> IK_targets = null;
    public AnimatorHandler.HandInteractionType hand_interaction_type;
    public float hand_pose = 0;
    public bool does_right_hand_flip = false;
    public int finger_position = 0;
    public Vector3 right_hand_offset = Vector3.zero;
    public float lerp_speed = 5f;

    private void Start()
    {
        side_fill_bars[0] = sublight_burst_display.transform.GetChild(0).GetChild(0).GetComponent<UnityEngine.UI.Image>();
        side_fill_bars[1] = sublight_burst_display.transform.GetChild(0).GetChild(1).GetComponent<UnityEngine.UI.Image>();

        ship_inventory = ReferenceAssistor.Instance.spaceship.GetComponent<ShipInventory>();

        BUTTON_LISTS[0].Add(new Button(CONTROL_DESCS[0], CONTROL_INDEXES[0], false, true));
        BUTTON_LISTS[1].Add(new Button(CONTROL_DESCS[2], CONTROL_INDEXES[1], false, true));

        for (int i = 0; i < 2; i++)
        {
            hud_infos[i] = new HUDInfo(CONTROL_NAME);
            hud_infos[i].setButtons(BUTTON_LISTS[i]);
            hud_infos[i].setInfo(INFO_MESSAGES[i]);
        }
        hud_infos[0].setMaxPowerConsumption(MAX_POWER_CONSUMPTION);
    }

    public HUDInfo getHUDinfo(GameObject current_target)
    {
        return hud_infos[ray_targets.IndexOf(current_target.name)];
    }

    public Transform getIKTarget(GameObject current_target)
    {
        int index = ray_targets.IndexOf(current_target.name);
        return IK_targets[index].transform;
    }

    public AnimatorHandler.HandInteractionType getHandInteractionType()
    {
        return hand_interaction_type;
    }

    public float getHandPose()
    {
        return hand_pose;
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

    private void updatePowerConsumption(float consumption)
    {
        ReferenceAssistor.Instance.power_manager.controlPowerChange(0, this.GetType().Name, consumption);
        hud_infos[0].setPowerConsumption(consumption);
    }

    public void onInventoryChange(int burst_containers)
    {
        if (currently_bursting == false)
        {
            if (currently_enabled == true)
            {
                if (burst_containers > 0)
                {
                    displayState(1);
                }
                else
                {
                    displayState(2);
                }
                return;
            }
            displayState(0);
        }
    }

    public float getSublightBurstFactor()
    {
        return sublight_burst_factor;
    }

    private void displayState(int state)
    {
        //recolor display
        sublight_burst_display.transform.GetChild(2).GetComponent<UnityEngine.UI.RawImage>().color = STATE_COLORS[state];
        for (int i = 0; i < 2; i++)
        {
            side_fill_bars[i].color = STATE_COLORS[state];
            side_fill_bars[i].transform.GetChild(0).GetComponent<UnityEngine.UI.RawImage>().color = STATE_COLORS[state];
            side_fill_bars[i].fillAmount = 1.0f;
        }
        foreach (Transform t in sublight_burst_display.transform.GetChild(1))
        {
            t.GetComponent<UnityEngine.UI.RawImage>().color = STATE_COLORS[state];
        }

        //handle blink and sound
        if (sublight_burst_button_blink_coroutine != null)
        {
            StopCoroutine(sublight_burst_button_blink_coroutine);
            sublight_burst_button_blink_coroutine = null;
        }
        sublight_burst_button.transform.GetChild(0).GetComponent<MeshRenderer>().material = ReferenceAssistor.Instance.pure_black;
        sublight_burst_switch.transform.GetChild(0).GetComponent<MeshRenderer>().material = ReferenceAssistor.Instance.pure_black;
        if (currently_enabled == true && is_powered == true)
        {
            sublight_burst_ready_sound.Play();
            if (state == 1)
            {
                side_fill_bars[0].fillAmount = 0.0f;
                side_fill_bars[1].fillAmount = 0.0f;
                sublight_burst_ready_sound.pitch = 1.0f;
                sublight_burst_switch.transform.GetChild(0).GetComponent<MeshRenderer>().material = ReferenceAssistor.Instance.lit_neon;
                sublight_burst_button_blink_coroutine = StartCoroutine(sublightBurstBlinker(ReferenceAssistor.Instance.lit_neon));
                resetPowerSpinnerCoroutine();
                sublight_burst_power_spinner_coroutine = StartCoroutine(powerIndicatorSpinner());
            }
            else
            {
                resetPowerSpinnerCoroutine();
                sublight_burst_ready_sound.pitch = 0.75f;
                sublight_burst_switch.transform.GetChild(0).GetComponent<MeshRenderer>().material = ReferenceAssistor.Instance.lit_red;
                sublight_burst_button_blink_coroutine = StartCoroutine(sublightBurstBlinker(ReferenceAssistor.Instance.lit_red));
            }
        }
    }

    IEnumerator powerIndicatorSpinner()
    {
        while (true)
        {
            sublight_burst_display.transform.GetChild(1).Rotate(new Vector3(0.0f, 0.0f, BURST_POWER_ROTATION_SPEED * Time.deltaTime), Space.Self);
            yield return null;
        }
    }

    private void resetPowerSpinnerCoroutine()
    {
        if (sublight_burst_power_spinner_coroutine != null)
        {
            StopCoroutine(sublight_burst_power_spinner_coroutine);
            sublight_burst_power_spinner_coroutine = null;
        }
    }

    IEnumerator sublightBurstEnabledSwitch(bool state_to_switch_to)
    {
        Vector3 start_pos = sublight_burst_switch.transform.localPosition;
        Vector3 end_pos = SWITCH_MOVEMENT_DIRECTION;
        if (state_to_switch_to == false)
        {
            end_pos = Vector3.zero;
            updatePowerConsumption(0.0f);
            currently_enabled = false;
            onInventoryChange(ship_inventory.getItemQuantity(0, 3));
            sublight_burst_ready_sound.Stop();
            resetPowerSpinnerCoroutine();
        }

        //move switch
        float anim_time = SWITCH_TIME;
        while (anim_time > 0.0f)
        {
            anim_time = Mathf.Max(0.0f, anim_time - Time.deltaTime);

            sublight_burst_switch.transform.localPosition = Vector3.Lerp(end_pos, start_pos, anim_time / SWITCH_TIME);

            yield return null;
        }

        currently_enabled = state_to_switch_to;
        updateButtons(is_powered);
        resetCoroutines();
        onInventoryChange(ship_inventory.getItemQuantity(0, 3));

        if (state_to_switch_to == true)
        {
            BUTTON_LISTS[0][0].updateDesc(CONTROL_DESCS[1]);
            updatePowerConsumption(MAX_POWER_CONSUMPTION);
        }
        else
        {
            BUTTON_LISTS[0][0].updateDesc(CONTROL_DESCS[0]);
        }
    }

    IEnumerator sublightBurstActivation()
    {
        sublight_burst_button.transform.GetChild(0).GetComponent<MeshRenderer>().material = ReferenceAssistor.Instance.pure_black;
        sublight_burst_ready_sound.Stop();

        //push button in
        float anim_time = BUTTON_PUSH_TIME;
        while (anim_time > 0.0f && is_powered == true)
        {
            anim_time = Mathf.Max(0.0f, anim_time - Time.deltaTime);

            sublight_burst_button.transform.localPosition = Vector3.Lerp(BUTTON_PUSH_DIRECTION, Vector3.zero, anim_time / BUTTON_PUSH_TIME);
 
            yield return null;
        }

        //animate and burst
        sublight_burst_display.transform.GetChild(2).GetComponent<CanvasGroup>().alpha = 0.08f;
        sublight_burst_sound.Play();

        AnimationCurve sublight_sequence = AnimationCurve.EaseInOut(0.0f, 0.0f, 2.0f, 1.0f);
        AnimationCurve fill_bar = AnimationCurve.Linear(1.0f, 0.0f, 4.0f, 1.0f);
        anim_time = 4.0f;
        while (anim_time > 0.0f)
        {
            anim_time = Mathf.Max(0.0f, anim_time - Time.deltaTime);

            sublight_burst_factor = sublight_sequence.Evaluate(Mathf.PingPong(anim_time, 2.0f));
            float anim_percentage = 1.0f - fill_bar.Evaluate(anim_time);
            side_fill_bars[0].fillAmount = anim_percentage;
            side_fill_bars[1].fillAmount = anim_percentage;

            yield return null;
        }

        //pull button out
        anim_time = BUTTON_PUSH_TIME;
        while (anim_time > 0.0f && is_powered == true)
        {
            anim_time = Mathf.Max(0.0f, anim_time - Time.deltaTime);

            sublight_burst_button.transform.localPosition = Vector3.Lerp(Vector3.zero, BUTTON_PUSH_DIRECTION,  anim_time / BUTTON_PUSH_TIME);

            yield return null;
        }

        //cooldown
        anim_time = 1.0f;
        while (anim_time > 0.0f)
        {
            anim_time = Mathf.Max(0.0f, anim_time - Time.deltaTime);

            float anim_percentage = anim_time;
            side_fill_bars[0].fillAmount = anim_percentage;
            side_fill_bars[1].fillAmount = anim_percentage;

            yield return null;
        }

        updateButtons(is_powered);
        resetCoroutines();
        sublight_burst_display.transform.GetChild(2).GetComponent<CanvasGroup>().alpha = 1.0f;
        currently_bursting = false;
        onInventoryChange(ship_inventory.getItemQuantity(0, 3));

        sublight_burst_activation_coroutine = null;
    }

    IEnumerator sublightBurstBlinker(Material to_blink)
    {
        MeshRenderer lit_indicator = sublight_burst_button.transform.GetChild(0).GetComponent<MeshRenderer>();
        while (true)
        {
            lit_indicator.material = to_blink;
            yield return new WaitForSeconds(0.22f);

            lit_indicator.material = ReferenceAssistor.Instance.pure_black;
            yield return new WaitForSeconds(0.22f);
        }
    }

    IEnumerator returnToZero()
    {
        onInventoryChange(ship_inventory.getItemQuantity(0, 3));
        sublight_burst_ready_sound.Stop();

        Vector3 switch_starting_pos = sublight_burst_switch.transform.localPosition;
        Vector3 button_starting_pos = sublight_burst_button.transform.localPosition;

        float anim_time = SWITCH_TIME;
        while (anim_time > 0.0f)
        {
            anim_time = Mathf.Max(0.0f, anim_time - Time.deltaTime);

            sublight_burst_switch.transform.localPosition = Vector3.Lerp(Vector3.zero, switch_starting_pos, anim_time / SWITCH_TIME);
            sublight_burst_button.transform.localPosition = Vector3.Lerp(Vector3.zero, button_starting_pos, anim_time / SWITCH_TIME);

            yield return null;
        }
        power_loss_coroutine = null;
    }

    public void handleInputs(List<KeyCode> inputs, GameObject current_target, float dt, int position)
    {
        if (is_powered == false || sublight_burst_switch_coroutine != null || sublight_burst_activation_coroutine != null)
        {
            return;
        }

        int ray_target_index = ray_targets.IndexOf(current_target.name);
        if (ray_target_index == 0) //switch state
        {
            if (PrimaryScript.checkInputIndex(CONTROL_INDEXES[0], inputs))
            {
                BUTTON_LISTS[0][0].toggle(0.1f);
                transmitSublightBurstEnabledSwitchRPC(!currently_enabled);
            }
        }
        else if (ray_target_index == 1 && currently_enabled == true && ship_inventory.getItemQuantity(0, 3) > 0) //activate burst
        {
            if (PrimaryScript.checkInputIndex(CONTROL_INDEXES[1], inputs))
            {
                BUTTON_LISTS[1][0].toggle(0.1f);
                transmitSublightBurstActivationRPC();
            }
        }
    }

    private void updateButtons(bool active)
    {
        BUTTON_LISTS[0][0].updateInteractable(active);
        BUTTON_LISTS[1][0].updateInteractable(active && currently_enabled && ship_inventory.getItemQuantity(0, 3) > 0);
    }

    private void resetCoroutines()
    {
        if (sublight_burst_switch_coroutine != null)
        {
            StopCoroutine(sublight_burst_switch_coroutine);
            sublight_burst_switch_coroutine = null;
        }
        if (sublight_burst_button_blink_coroutine != null)
        {
            StopCoroutine(sublight_burst_button_blink_coroutine);
            sublight_burst_button_blink_coroutine = null;
        }
        sublight_burst_button.transform.GetChild(0).GetComponent<MeshRenderer>().material = ReferenceAssistor.Instance.pure_black;
    }

    public void powerOn(int position)
    {
        is_powered = true;
        sublight_burst_display.SetActive(true);
        updateButtons(true);
    }

    public void powerOff(int position, float time)
    {
        is_powered = false;
        currently_enabled = false;
        currently_bursting = false;
        sublight_burst_display.SetActive(false);
        updateButtons(false);
        BUTTON_LISTS[0][0].updateDesc(CONTROL_DESCS[0]);
        updatePowerConsumption(0.0f);
        resetCoroutines();
        resetPowerSpinnerCoroutine();
        if (power_loss_coroutine == null)
        {
            power_loss_coroutine = StartCoroutine(returnToZero());
        }
    }

    [Rpc(SendTo.Everyone)]
    private void transmitSublightBurstEnabledSwitchRPC(bool to_switch_to)
    {
        updateButtons(false);
        resetCoroutines();
        sublight_burst_switch_coroutine = StartCoroutine(sublightBurstEnabledSwitch(to_switch_to));
    }

    [Rpc(SendTo.Everyone)]
    private void transmitSublightBurstActivationRPC()
    {
        currently_bursting = true;

        if (NetworkManager.Singleton.IsHost == true)
        {
            ship_inventory.removeItem(0, 3);
        }
        updateButtons(false);
        resetCoroutines();

        if (sublight_burst_activation_coroutine != null)
        {
            StopCoroutine(sublight_burst_activation_coroutine);
        }
        sublight_burst_activation_coroutine = StartCoroutine(sublightBurstActivation());
    }
}