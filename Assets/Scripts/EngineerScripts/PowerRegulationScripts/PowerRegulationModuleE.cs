/*
    PowerRegulationModuleE.cs
    - Handles the whack-a-mole mini-game in the engineer position 
    Contributor(s): Jake Schott
    Last Updated: 11/29/2026
*/

using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class PowerRegulationModuleE : NetworkBehaviour, IControllable, IPowerRegulable, IIKTargetable
{
    //CLASS CONSTANTS
    private static float SWITCH_TIME = 0.25f;
    private static float MARKER_MOVE_TIME = 0.1f;
    private static float[] MARKER_POSITIONS = new float[6] { -0.1025f, -0.0625f, -0.021f, 0.021f, 0.0625f, 0.1025f };

    private string CONTROL_NAME = "THRUSTER HEAT REGULATOR";
    private static string INFO_MESSAGE = "Match the corresponding color and switch to the dynamic marker to complete the module.";
    private List<string> CONTROL_DESCS = new List<string> { "DOWN", "UP" };
    private List<int> CONTROL_INDEXES = new List<int>() { 4, 5 };
    private List<Button>[] BUTTON_LISTS = new List<Button>[6] { new List<Button>(), new List<Button>(), new List<Button>(), new List<Button>(), new List<Button>(), new List<Button>() };

    private List<string> ray_targets = new List<string> { "prse_switch_a", "prse_switch_b", "prse_switch_c", "prse_switch_d", "prse_switch_e", "prse_switch_f" };

    public GameObject prse_display;
    public List<GameObject> prse_switches = null;

    private PowerRegulator power_regulator;

    private bool currently_active = false;
    private int[] current_colors = new int[2] { -1, -1 }; //0 index is down, 1 index is up
    private int current_marker_slot = -1;
    private bool current_marker_direction = true; //false is down, true is up 
    private List<int> remaining_slots = new List<int>();
    private Coroutine marker_blink_coroutine = null;
    private Coroutine marker_move_coroutine = null;
    private Coroutine switch_input_coroutine = null;

    private static HUDInfo hud_info = null;

    [Header("IK Targetable Details")]
    public List<GameObject> IK_targets = null;
    public AnimatorHandler.HandInteractionType hand_interaction_type = AnimatorHandler.HandInteractionType.Pinch;
    public float hand_pose = 0;
    public bool does_right_hand_flip = false;
    public int finger_position = 0;
    public Vector3 right_hand_offset = Vector3.zero;
    [Tooltip("Set to -1 for no lerp")]
    public float lerp_speed = 5f;

    private void Start()
    {
        power_regulator = ReferenceAssistor.Instance.power_manager.GetComponent<PowerRegulator>();

        for (int i = 0; i < 6; i++)
        {
            BUTTON_LISTS[i].Add(new Button(CONTROL_DESCS[0], CONTROL_INDEXES[0], false, true));
            BUTTON_LISTS[i].Add(new Button(CONTROL_DESCS[1], CONTROL_INDEXES[1], false, true));
        }

        hud_info = new HUDInfo(CONTROL_NAME);
        hud_info.setButtons(BUTTON_LISTS[0], 7);
        hud_info.setInfo(INFO_MESSAGE);
    }

    public HUDInfo getHUDinfo(GameObject current_target)
    {
        int index = ray_targets.IndexOf(current_target.name);
        hud_info.setButtons(BUTTON_LISTS[index], 7);

        return hud_info;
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

    public void resetToDefault()
    {
        if (currently_active == false)
        {
            return;
        }
        currently_active = false;
        prse_display.SetActive(false);
        for (int i = 0; i < 6; i++)
        {
            BUTTON_LISTS[i][0].untoggle();
            BUTTON_LISTS[i][1].untoggle();
            BUTTON_LISTS[i][0].updateInteractable(false);
            BUTTON_LISTS[i][1].updateInteractable(false);
        }
        if (marker_blink_coroutine != null)
        {
            StopCoroutine(marker_blink_coroutine);
            marker_blink_coroutine = null;
        }
    }

    private void generateNewColors()
    {
        List<int> color_options = new List<int>(){ 0, 1, 2, 3 };
        color_options.Remove(current_colors[0]);
        current_colors[0] = color_options[Random.Range(0, color_options.Count)];
        color_options = new List<int>() { 0, 1, 2, 3 };
        color_options.Remove(current_colors[0]);
        color_options.Remove(current_colors[1]);
        current_colors[1] = color_options[Random.Range(0, color_options.Count)];
    }

    public void unlockControl()
    {
        if (currently_active == true)
        {
            return;
        }
        currently_active = true;

        if (NetworkManager.Singleton.IsHost == true)
        {
            generateNewColors();
            transmitModuleResetRPC(current_colors[0], current_colors[1], Random.Range(0, 6), Random.Range(0, 6));
        }
    }

    IEnumerator switchInput(int to_switch, bool up)
    {
        for (int i = 0; i < 6; i++)
        {
            BUTTON_LISTS[i][0].updateInteractable(false);
            BUTTON_LISTS[i][1].updateInteractable(false);
        }

        bool reset = false;
        float initial_rotation = -55.0f;
        float destination_rotation = -80.0f;

        int arrow_index = 1;
        if (up == false)
        {
            arrow_index = 0;
            destination_rotation = -30.0f;
        }
        prse_display.transform.GetChild(to_switch + 2).GetChild(arrow_index).GetComponent<UnityEngine.UI.RawImage>().color = ReferenceAssistor.COLOR_OPTIONS[current_colors[arrow_index]];

        float anim_time = SWITCH_TIME;
        for (int i = 0; i < 2; i++)
        {
            float half_time = SWITCH_TIME * 0.5f;
            float curr_time = half_time;

            while (curr_time > 0.0f)
            {
                curr_time = Mathf.Max(0.0f, curr_time - Time.deltaTime);

                float switch_percentage = 1.0f - (curr_time / half_time);
                if (i == 1)
                {
                    switch_percentage = (curr_time / half_time);
                }

                prse_switches[to_switch].transform.localRotation = Quaternion.Euler(Mathf.Lerp(initial_rotation, destination_rotation, switch_percentage), 315.0f, 0.0f);

                yield return null;
            }

            if (i == 0)
            {
                if (to_switch == current_marker_slot && up == current_marker_direction)
                {
                    foreach (Transform t in prse_display.transform.GetChild(current_marker_slot + 2))
                    {
                        t.GetComponent<UnityEngine.UI.RawImage>().color = new Color(0.1f, 0.1f, 0.1f);
                    }
                    remaining_slots.Remove(current_marker_slot);
                    power_regulator.playCorrectSound();
                }
                else
                {
                    if (NetworkManager.Singleton.IsHost == true)
                    {
                        reset = true;
                        generateNewColors();
                        List<int> possible_marker_options = new List<int>(){ 0, 1, 2, 3, 4, 5 };
                        possible_marker_options.Remove(current_marker_slot);
                        int top_marker_index = possible_marker_options[Random.Range(0, possible_marker_options.Count)];
                        possible_marker_options.Remove(top_marker_index);
                        int bottom_marker_index = possible_marker_options[Random.Range(0, possible_marker_options.Count)];
                        transmitModuleResetRPC(current_colors[0], current_colors[1], top_marker_index, bottom_marker_index);
                    }
                    power_regulator.playIncorrectSound();
                }
            }
        }

        for (int i = 0; i < 6; i++)
        {
            BUTTON_LISTS[i][0].updateInteractable(true);
            BUTTON_LISTS[i][1].updateInteractable(true);
        }

        if (NetworkManager.Singleton.IsHost == true && reset == false)
        {
            if (remaining_slots.Count == 0)
            {
                transmitModuleCompletionRPC();
            }
            else
            {
                transmitMarkerChangeRPC(remaining_slots[Random.Range(0, remaining_slots.Count)], Random.Range(0, 2) == 0);
            }
        }

        switch_input_coroutine = null;
    }

    IEnumerator markerMove(GameObject marker_to_move, float dest_pos)
    {
        Vector3 start_pos = marker_to_move.transform.localPosition;
        Vector3 end_pos = new Vector3(dest_pos, start_pos.y, start_pos.z);

        float anim_time = MARKER_MOVE_TIME;
        while (anim_time > 0.0f)
        {
            anim_time = Mathf.Max(0.0f, anim_time - Time.deltaTime);

            marker_to_move.transform.localPosition = Vector3.Lerp(end_pos, start_pos, anim_time / MARKER_MOVE_TIME);

            yield return null;
        }

        marker_move_coroutine = null;
    }

    IEnumerator markerBlinkLoop(GameObject marker_to_blink)
    {
        for (int i = 0; i < 2; i++)
        {
            prse_display.transform.GetChild(i).GetComponent<CanvasGroup>().alpha = 0.2f;
        }
        CanvasGroup canvas_group = marker_to_blink.GetComponent<CanvasGroup>();
        while (true)
        {
            canvas_group.alpha = 1.0f;
            yield return new WaitForSeconds(0.2f);

            canvas_group.alpha = 0.2f;
            yield return new WaitForSeconds(0.2f);
        }
    }

    public void handleInputs(List<KeyCode> inputs, GameObject current_target, float dt, int position)
    {
        if (currently_active == false)
        {
            return;
        }

        int target_index = ray_targets.IndexOf(current_target.name);

        if (switch_input_coroutine == null && BUTTON_LISTS[0][0].getInteractable() == true)
        {
            if (PrimaryScript.checkInputIndex(CONTROL_INDEXES[0], inputs)) //down
            {
                BUTTON_LISTS[target_index][0].toggle();
                BUTTON_LISTS[target_index][1].updateInteractable(false);
                transmitSwitchInputRPC(target_index, false);
            }
            else if (PrimaryScript.checkInputIndex(CONTROL_INDEXES[1], inputs)) //up
            {
                BUTTON_LISTS[target_index][1].toggle();
                BUTTON_LISTS[target_index][0].updateInteractable(false);
                transmitSwitchInputRPC(target_index, true);
            }
        }
    }

    [Rpc(SendTo.Everyone)]
    private void transmitModuleResetRPC(int bottom_color, int top_color, int bottom_marker_index, int top_marker_index)
    {
        current_colors[0] = bottom_color;
        current_colors[1] = top_color;
        remaining_slots = new List<int>() { 0, 1, 2, 3, 4, 5 };

        //update arrow colors and buttons
        prse_display.SetActive(true);
        for (int i = 0; i < 2; i++)
        {
            prse_display.transform.GetChild(i).GetComponent<UnityEngine.UI.RawImage>().color = ReferenceAssistor.COLOR_OPTIONS[current_colors[i]];
            prse_display.transform.GetChild(i).GetChild(1).GetComponent<UnityEngine.UI.RawImage>().color = ReferenceAssistor.COLOR_OPTIONS[current_colors[i]];
        }
        Color c_down = ReferenceAssistor.COLOR_OPTIONS[current_colors[0]];
        c_down.a = 0.2f;
        Color c_up = ReferenceAssistor.COLOR_OPTIONS[current_colors[1]];
        c_up.a = 0.2f;
        for (int i = 0; i < 6; i++)
        {
            prse_display.transform.GetChild(i + 2).GetChild(0).GetComponent<UnityEngine.UI.RawImage>().color = c_down;
            prse_display.transform.GetChild(i + 2).GetChild(1).GetComponent<UnityEngine.UI.RawImage>().color = c_up;
            BUTTON_LISTS[i][0].updateInteractable(true);
            BUTTON_LISTS[i][1].updateInteractable(true);
        }

        //place markers
        Vector3 marker_position = prse_display.transform.GetChild(0).transform.localPosition;
        prse_display.transform.GetChild(0).transform.localPosition = new Vector3(MARKER_POSITIONS[bottom_marker_index], marker_position.y, marker_position.z);
        prse_display.transform.GetChild(1).transform.localPosition = new Vector3(MARKER_POSITIONS[top_marker_index], -marker_position.y, marker_position.z);

        //choose first marker
        if (NetworkManager.Singleton.IsHost == true)
        {
            if (Random.Range(0,2) == 0)
            {
                transmitMarkerChangeRPC(top_marker_index, true);
            }
            else
            {
                transmitMarkerChangeRPC(bottom_marker_index, false);
            }
        }
    }

    [Rpc(SendTo.Everyone)]
    private void transmitMarkerChangeRPC(int new_marker_index, bool new_marker_direction)
    {
        if (marker_move_coroutine != null)
        {
            StopCoroutine(marker_move_coroutine);
            marker_move_coroutine = null;
        }
        if (marker_blink_coroutine != null)
        {
            StopCoroutine(marker_blink_coroutine);
            marker_blink_coroutine = null;
        }

        //update designated marker
        GameObject designated_marker = prse_display.transform.GetChild(0).gameObject;
        if (new_marker_direction == true)
        {
            designated_marker = prse_display.transform.GetChild(1).gameObject;
        }

        //update marker position and blinking
        current_marker_slot = new_marker_index;
        current_marker_direction = new_marker_direction;
        marker_blink_coroutine = StartCoroutine(markerBlinkLoop(designated_marker));
        marker_move_coroutine = StartCoroutine(markerMove(designated_marker, MARKER_POSITIONS[current_marker_slot]));
    }

    [Rpc(SendTo.Everyone)]
    private void transmitSwitchInputRPC(int switch_index, bool up)
    {
        if (switch_input_coroutine != null)
        {
            StopCoroutine(switch_input_coroutine);
        }

        switch_input_coroutine = StartCoroutine(switchInput(switch_index, up));
    }

    //called by host when mini-game completed
    [Rpc(SendTo.Everyone)]
    private void transmitModuleCompletionRPC()
    {
        power_regulator.moduleCompleted(this.GetType().Name);
    }
}