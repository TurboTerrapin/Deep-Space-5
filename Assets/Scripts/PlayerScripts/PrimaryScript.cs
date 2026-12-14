/*
    PrimaryScript.cs
    - Only runs after scene is loaded
    - Handles sitting down/up AND control interactions
    - Manages the HUD display for control interaction
    - Sends user inputs to control script if looking at said control and within RAYCAST_RANGE
    - Handles transmitting IK targets for hand movement animations
    - Handles pausing and unpausing
    Contributor(s): Jake Schott, John Aylward
    Last Updated: 12/9/2026
*/

using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public abstract class PrimaryScript : MonoBehaviour
{
    //CLASS CONSTANTS
    protected static float RAYCAST_RANGE = 2.5f;
    protected static float CONTROL_RANGE = 0.7f; //can only interact with controls that are this close

    //GAME OBJECTS
    public Sprite button_rounded_edge;
    protected GameObject player_UI_canvas;
    protected GameObject cursor;
    protected GameObject primary_info;
    protected GameObject default_view;
    protected GameObject minimized_view;

    protected GameObject pause_default_menu;
    protected GameObject pause_controls_menu;
    protected GameObject pause_settings_menu;
    protected GameObject pause_confirm_quit_menu;

    protected SecondaryScript secondary_script;
    protected Camera plr_camera; //player's camera
    protected GameObject player_prefab; //corresponding "bean"

    protected AnimationController my_animation_controller = null;

    //CLASS VARIABLES
    protected HUDInfo current_info;
    protected Collider current_ray_target = null;
    protected IControllable current_controllable = null;
    protected IDescribable current_describable = null;
    protected bool control_update_flag = false;
    protected int curr_seat = -1;
    protected bool is_sitting = false;
    protected Coroutine interactables_check_coroutine = null;
    protected Coroutine control_check_coroutine = null;
    protected Coroutine ray_target_check_coroutine = null;

    //SETTINGS
    protected int HUD_setting = 0; //0 is Default, 1 is Essential, 2 is Minimized, 3 is Cursor Only, 4 is None
    protected bool hints_setting = false; //only applies for HUD_setting 0 and 1 (top left/right elements)
    protected bool can_pause = false;
    protected bool paused = false;
    protected bool is_active = false;

    //INPUT INFO
    public static List<KeyCode[]> input_options = new List<KeyCode[]>{
        new KeyCode[] {KeyCode.W, KeyCode.UpArrow}, //0 (first argument is displayed, others are not)
        new KeyCode[] {KeyCode.A, KeyCode.LeftArrow}, //1
        new KeyCode[] {KeyCode.S, KeyCode.DownArrow}, //2
        new KeyCode[] {KeyCode.D, KeyCode.RightArrow}, //3
        new KeyCode[] {KeyCode.Q, KeyCode.LeftArrow}, //4
        new KeyCode[] {KeyCode.E, KeyCode.RightArrow}, //5
        new KeyCode[] {KeyCode.Mouse0, KeyCode.KeypadEnter, KeyCode.Return}, //6
        new KeyCode[] {KeyCode.Alpha1, KeyCode.Keypad1}, //7
        new KeyCode[] {KeyCode.Alpha2, KeyCode.Keypad2}, //8
        new KeyCode[] {KeyCode.Alpha3, KeyCode.Keypad3}, //9
        new KeyCode[] {KeyCode.Alpha4, KeyCode.Keypad4}, //10
        new KeyCode[] {KeyCode.F}, //11
        new KeyCode[] {KeyCode.Z}, //12
        new KeyCode[] {KeyCode.Space}, //13
        new KeyCode[] {KeyCode.LeftShift, KeyCode.RightShift}, //14
        new KeyCode[] {KeyCode.T} //15
    };

    public static bool checkInputIndex(int input_index, List<KeyCode> inputs_to_check)
    {
        for (int i = 0; i < input_options[input_index].Length; i++)
        {
            if (inputs_to_check.Contains(input_options[input_index][i]) == true)
            {
                return true;
            }
        }
        return false;
    }

    public static bool checkInputIndexDown(int input_index)
    {
        for (int i = 0; i < input_options[input_index].Length; i++)
        {
            if (Input.GetKeyDown(input_options[input_index][i]) == true)
            {
                return true;
            }
        }
        return false;
    }

    public static PrimaryScript Instance { get; protected set; }

    protected void Awake()
    {
        secondary_script = GetComponent<SecondaryScript>();
        player_UI_canvas = gameObject;
        cursor = player_UI_canvas.transform.GetChild(0).gameObject;
        primary_info = player_UI_canvas.transform.GetChild(1).gameObject;
        default_view = primary_info.transform.GetChild(0).gameObject;
        minimized_view = primary_info.transform.GetChild(1).gameObject;
        pause_default_menu = player_UI_canvas.transform.Find("Pause").GetChild(0).gameObject;
        pause_settings_menu = pause_default_menu.transform.parent.GetChild(1).gameObject;
        pause_controls_menu = pause_default_menu.transform.parent.GetChild(2).gameObject;
        pause_confirm_quit_menu = pause_default_menu.transform.parent.GetChild(3).gameObject;

        //make an instance so can be referenced
        if (Instance != null)
        {
            Destroy(this);
        }
        Instance = this;
    }

    //returns true if in captain mode
    public abstract bool isCaptainMode();

    //called whenever something related to shifting or sitting down happens
    public abstract void onShiftChange();

    //handles checking whatever is currently detected by raycast
    protected abstract HUDInfo checkRayTarget(float distance_to_target);

    //returns seat index of closest seat or -1 if none
    protected abstract int getClosestSeat();

    //returns corresponding color of seat
    protected abstract Color getSeatColor(int seat);

    //returns corresponding name of seat
    protected abstract string getSeatName(int seat);

    //returns true if seat claim was successful
    protected abstract bool claimSeat(int seat);

    //starts sit down animation
    protected abstract void startSitDownAnimation();

    //handles script-specific things on completion of sit down animation
    protected abstract void handleCompletedSitDown();

    //starts get up animation
    protected abstract void startGetUpAnimation();

    //handles script-specific things on completion of get up animation
    protected abstract void handleCompletedGetUp();

    //called when hitting shift while sitting down
    protected abstract void attemptSeatShift();

    public void unlockPlayer(GameObject plr_prefab)
    {
        player_prefab = plr_prefab;

        my_animation_controller = plr_prefab.GetComponent<AnimationController>();

        plr_camera = player_prefab.GetComponent<CameraMove>().cameraHolder.transform.GetChild(0).GetComponent<Camera>();
        player_prefab.GetComponent<CameraMove>().SetMouseSensitvity(player_UI_canvas.GetComponent<UniversalSettingsController>().GetCameraSensitivity());
        player_prefab.GetComponent<CameraMove>().Initialize();

        //begin control interfacing
        primary_info.SetActive(false);

        //free player movement, show initial pop-up notification, begin gameplay
        can_pause = true;
        player_prefab.GetComponent<PlayerMove>().Initialize();
        interactables_check_coroutine = StartCoroutine(interactablesCheck());
        activate();
        if (hints_setting == true && HUD_setting < 2 && SceneManager.GetActiveScene().name.CompareTo("IntroSequence") != 0)
        {
            secondary_script.displayPopupNotification(0);
        }
    }

    //used to clear default buttons and minimized list entries
    protected void resetButtons()
    {
        //hide default buttons
        foreach (Transform t in default_view.transform.GetChild(1).GetChild(4))
        {
            t.gameObject.SetActive(false);
            t.transform.GetChild(2).GetComponent<UnityEngine.UI.Image>().sprite = button_rounded_edge;
            t.transform.GetChild(3).GetComponent<UnityEngine.UI.Image>().sprite = button_rounded_edge;
        }

        //hide default dividers
        foreach (Transform t in default_view.transform.GetChild(1).GetChild(5))
        {
            t.gameObject.SetActive(false);
        }

        //hide minimized list entries
        foreach (Transform t in minimized_view.transform.GetChild(1))
        {
            t.gameObject.SetActive(false);
        }
    }

    //used to instantiate buttons/list entries for either default view or minimized list
    protected void initializePrimaryInfo()
    {
        //hide existing buttons and list entries
        resetButtons();

        //if default or minimized view, then set visual buttons/list entries
        if (HUD_setting < 3)
        {
            default_view.SetActive(HUD_setting < 2); //default
            minimized_view.SetActive(HUD_setting == 2); //minimized

            GameObject frame = default_view.transform.GetChild(1).gameObject;
            if (HUD_setting == 2) //if minimized list
            {
                frame = minimized_view.transform.GetChild(1).gameObject;
            }

            //do nothing if no info
            if (current_info == null)
            {
                return;
            }

            //initialize background/title/border visual if default or essential view
            if (HUD_setting < 2)
            {
                current_info.initializeDefaultFrame(frame.transform);
            }

            //initialize button visuals
            for (int i = 0; i < current_info.numOptions(); i++)
            {
                current_info.getButtons()[i].updateVisibility(true);
                current_info.getButtons()[i].createVisual(HUD_setting, current_info.getLayout(), i, frame);
            }
        }
    }

    //used to update buttons that may no longer be interactable
    protected void updateButtons(HUDInfo temp_info)
    {
        for (int b = 0; b < current_info.numOptions(); b++)
        {
            current_info.getButtons()[b].updateInteractable(temp_info.getButtons()[b].getInteractable());
        }
    }

    //returns true if looking to the left
    public bool isLookingLeft()
    {
        return (Vector3.SignedAngle(player_prefab.transform.forward, plr_camera.transform.forward, player_prefab.transform.up) < 0.0f);
    }

    //returns true if object is to the left of the player
    public bool objectIsLeftOfPlayer(GameObject look_object)
    {
        Vector3 to_target = (look_object.transform.position - player_prefab.transform.position).normalized;
        return (Vector3.Cross(player_prefab.transform.forward, to_target).y < 0);
    }

    public int currentSeat()
    {
        return curr_seat;
    }

    //used by settings
    public void setHUD(int new_hud)
    {
        if (new_hud != HUD_setting)
        {
            if (new_hud >= 0 && new_hud < 5)
            {
                HUD_setting = new_hud;
            }
            default_view.SetActive(HUD_setting < 2); //default
            minimized_view.SetActive(HUD_setting == 2); //minimized
            control_update_flag = true; //forces an update
            secondary_script.updateSecondaryInfoConfiguration(HUD_setting);
        }
    }

    //used by settings
    public void setCameraSensitivity(float sensitivity)
    {
        if (player_prefab != null)
        {
            player_prefab.GetComponent<CameraMove>().SetMouseSensitvity(sensitivity);
        }
    }

    //used by settings
    public void setHintsEnabled(bool enabled)
    {
        hints_setting = enabled;
        ReferenceAssistor.Instance.hints_manager.hints_overlay.SetActive(hints_setting);
    }

    public void setCursorVisibility(bool visibility)
    {
        cursor.SetActive(visibility);
    }

    protected void updateCursorMode()
    {
        //update cursor mode (either default or manual cursor)
        cursor.transform.GetChild(0).gameObject.SetActive(current_ray_target == null || !current_ray_target.name.Contains("manual_options"));
        cursor.transform.GetChild(1).gameObject.SetActive(current_ray_target != null && current_ray_target.name.Contains("manual_options"));
    }

    protected void updateCursorMode(bool default_active)
    {
        cursor.transform.GetChild(0).gameObject.SetActive(default_active);
        cursor.transform.GetChild(1).gameObject.SetActive(!default_active);
    }

    public bool isActive()
    {
        return is_active;
    }

    public bool isPaused()
    {
        return paused;
    }

    public bool canPause()
    {
        return can_pause;
    }

    public void pause()
    {
        UnityEngine.Cursor.visible = true;
        UnityEngine.Cursor.lockState = CursorLockMode.None;
        pause_default_menu.SetActive(true);
        pause_settings_menu.SetActive(false);
        pause_controls_menu.SetActive(false);
        secondary_script.checkStationFunctionsInput(true);
        secondary_script.setSecondaryInfoVisibility(false);
        paused = true;
        cursor.SetActive(false);
    }

    public void unpause()
    {
        UnityEngine.Cursor.visible = false;
        UnityEngine.Cursor.lockState = CursorLockMode.Locked;
        pause_default_menu.SetActive(false);
        pause_settings_menu.SetActive(false);
        pause_controls_menu.SetActive(false);
        pause_confirm_quit_menu.SetActive(false);
        secondary_script.setSecondaryInfoVisibility(is_active && HUD_setting < 2);
        secondary_script.setPermanentOverlayVisibility(is_active && HUD_setting == 0);
        secondary_script.setSittingOverlayVisibility(is_active && is_sitting && control_check_coroutine != null && HUD_setting == 0);
        paused = false;
        cursor.SetActive(is_active && plr_camera != null && plr_camera.gameObject.activeInHierarchy && HUD_setting != 4 && !secondary_script.isDisplayingPopupNotification());
    }

    public void activate()
    {
        is_active = true;
        can_pause = true;
        if (paused == false)
        {
            unpause();
        }
    }

    public void deactivate(bool allow_pausing, bool free_cursor)
    {
        is_active = false;
        can_pause = allow_pausing;
        secondary_script.setSecondaryInfoVisibility(false);
        secondary_script.checkStationFunctionsInput(true);
        if (allow_pausing == false && paused == true)
        {
            unpause();
        }
        if (free_cursor == true)
        {
            UnityEngine.Cursor.visible = true;
            UnityEngine.Cursor.lockState = CursorLockMode.None;
        }
        cursor.SetActive(false);
    }

    public GameObject getPlayerCamera()
    {
        return plr_camera.gameObject;
    }

    public SecondaryScript getSecondaryScript()
    {
        return secondary_script;
    }

    public int getHUD()
    {
        return HUD_setting;
    }

    public bool hintsEnabled()
    {
        return hints_setting;
    }

    public bool isSitting()
    {
        return is_sitting;
    }

    protected void onSittingChange()
    {
        default_view.transform.GetChild(0).gameObject.SetActive(!is_sitting);
        default_view.transform.GetChild(1).gameObject.SetActive(is_sitting);
        minimized_view.transform.GetChild(0).gameObject.SetActive(!is_sitting);
        minimized_view.transform.GetChild(1).gameObject.SetActive(is_sitting);
    }

    protected void updateInfoOverlayOffset()
    {
        if (current_ray_target == null || !current_ray_target.name.Contains("manual_options") || HUD_setting > 1)
        {
            secondary_script.updateInfoOverlayOffset(0.0f);
        }
        else
        {
            secondary_script.updateInfoOverlayOffset(120.0f);
        }
    }

    //runs on Update() time
    protected IEnumerator interactablesCheck()
    {
        while (is_sitting == false)
        {
            yield return null;
            checkForPause();
            checkForInteractables();
        }
        interactables_check_coroutine = null;
    }

    //runs on Update() time
    protected IEnumerator pauseCheck()
    {
        do
        {
            yield return null;
            checkForPause();
        }
        while (control_check_coroutine == null && interactables_check_coroutine == null);
    }

    //updates the interactable UI element
    protected void updateInteractableIndicator(Color c, string interaction_name, string button_option)
    {
        foreach (Transform t in default_view.transform.GetChild(0).GetChild(1))
        {
            t.GetComponent<UnityEngine.UI.RawImage>().color = c;
        }
        default_view.transform.GetChild(0).GetChild(2).GetComponent<TMP_Text>().color = c;
        default_view.transform.GetChild(0).GetChild(2).GetComponent<TMP_Text>().SetText(interaction_name);
        default_view.transform.GetChild(0).GetChild(3).GetChild(4).GetComponent<TMP_Text>().SetText(button_option);
        minimized_view.transform.GetChild(0).GetChild(0).GetComponent<TMP_Text>().SetText(button_option);
    }

    //called by interactablesCheck()
    protected void checkForInteractables()
    {
        if (!paused && is_active && player_prefab != null && !secondary_script.isDisplayingPopupNotification())
        {
            int closest_seat = getClosestSeat();
            if (closest_seat >= 0) //can sit
            {
                updateInteractableIndicator(getSeatColor(closest_seat), getSeatName(closest_seat), "SIT DOWN");
                primary_info.SetActive(true);

                if (UnityEngine.Input.GetKeyDown(input_options[13][0])) //trying to sit down
                {
                    is_sitting = claimSeat(closest_seat);
                    if (is_sitting == true)
                    {
                        curr_seat = closest_seat;
                        onSittingChange();
                        primary_info.SetActive(false);
                        player_prefab.GetComponent<CameraMove>().LockCamera();
                        player_prefab.GetComponent<CameraMove>().cameraHolder.parent = player_prefab.GetComponent<CameraMove>().headTransform;
                        startSitDownAnimation();
                        StartCoroutine(pauseCheck());
                    }
                }
            }
            else //can't sit, check for interaction
            {
                string closest_interaction = ReferenceAssistor.Instance.interaction_manager.checkForInteractables(player_prefab.transform.position);
                if (string.IsNullOrEmpty(closest_interaction) == false) //can interact
                {
                    InteractionManager.InteractionInfo interaction_info = ReferenceAssistor.Instance.interaction_manager.getInteractionInfo(closest_interaction);
                    updateInteractableIndicator(interaction_info.interaction_color, interaction_info.interaction_name, interaction_info.interaction_action_label);
                    primary_info.SetActive(true);

                    if (UnityEngine.Input.GetKeyDown(input_options[13][0])) //trying to interact
                    {
                        interaction_info.interaction_handler.activateInteraction(interaction_info.interaction_name);
                        ReferenceAssistor.Instance.interaction_manager.removeInteraction(interaction_info.interaction_name);
                        primary_info.SetActive(false);
                    }
                    return;
                }
                primary_info.SetActive(false);
            }

            return;
        }
        primary_info.SetActive(false);
    }

    //called by AnimatorHandler.cs when sit down animation is completed
    public void onSitDownAnimationCompleted()
    {
        handleCompletedSitDown();
        player_prefab.GetComponent<CameraMove>().parentRotationLock = true;
        player_prefab.GetComponent<CameraMove>().UnlockCamera(new Vector2(0.0f, 30.0f));

        my_animation_controller.setIKActive(true);
        my_animation_controller.setIKHead(true);
        my_animation_controller.setIKLeftArm(true);
        my_animation_controller.setIKRightArm(true);
        resetIK();

        secondary_script.setSittingOverlayVisibility(HUD_setting == 0);

        ray_target_check_coroutine = StartCoroutine(rayCheck());
        control_check_coroutine = StartCoroutine(controlCheck());
        onShiftChange();
    }

    //called by AnimatorHandler.cs when get up animation is completed
    public void onGetUpAnimationCompleted()
    {
        handleCompletedGetUp();
        my_animation_controller.setIKActive(true);
        my_animation_controller.setIKHead(true);
        my_animation_controller.setIKLeftArm(false);
        my_animation_controller.setIKRightArm(false);

        player_prefab.GetComponent<PlayerMove>().Initialize();

        curr_seat = -1;
        interactables_check_coroutine = StartCoroutine(interactablesCheck());
    }

    public void initiateGetUp()
    {
        is_sitting = false;

        my_animation_controller.setIKActive(false);

        current_ray_target = null;
        updateCursorMode();
        updateInfoOverlayOffset();

        primary_info.SetActive(false);
        secondary_script.setSittingOverlayVisibility(false);
        secondary_script.setSittingRightSideVisibility(false);

        resetButtons();
        onSittingChange();

        resetIK();
        startGetUpAnimation();
        StartCoroutine(pauseCheck());
    }

    protected void updateIK()
    {
        if (current_controllable != null) //IControllable, move hand
        {
            bool looking_left = objectIsLeftOfPlayer(current_ray_target.gameObject);

            IIKTargetable target_IK = current_controllable as IIKTargetable;
            if (target_IK != null)
            {
                //set hand agnostic stuff first
                my_animation_controller.setHandPose(target_IK.getHandPose());
                my_animation_controller.setLerpSpeed(target_IK.getLerpSpeed());

                //set the animation type
                if (target_IK.getHandInteractionType() != AnimatorHandler.HandInteractionType.None)
                {
                    my_animation_controller.setHandInteractionType(target_IK.getHandInteractionType());
                }
                else
                {
                    //set to none, abort
                    my_animation_controller.setRightArmIKTransform(null, Vector3.zero);
                    my_animation_controller.setLeftArmIKTransform(null);
                    return;
                }

                if (looking_left == true)
                {
                    //move the left arm target
                    my_animation_controller.setLeftArmIKTransform(target_IK.getIKTarget(current_ray_target.gameObject));
                    my_animation_controller.setAnimatorLayerWeight("LeftHandLayer", 1f);

                    //stop moving right arm
                    my_animation_controller.setRightArmIKTransform(null, Vector3.zero);
                }
                else
                {
                    //move the right arm target
                    my_animation_controller.setRightArmIKTransform(target_IK.getIKTarget(current_ray_target.gameObject), target_IK.getRightHandOffset());
                    my_animation_controller.setAnimatorLayerWeight("RightHandLayer", 1f);

                    //flip the arm rotation if the control needs it, usually for controls like the aux power lever
                    my_animation_controller.flipRightArmIKRotation(target_IK.getRightHandFlip());

                    //stop moving left arm
                    my_animation_controller.setLeftArmIKTransform(null);
                }
            }
            else //otherwise fallback to normal IK mode
            {
                if (looking_left == true)
                {
                    my_animation_controller.setLeftArmIKTransform(current_ray_target.transform);
                }
                else
                {
                    my_animation_controller.setRightArmIKTransform(current_ray_target.transform, Vector3.zero);
                }
            }
        }
        else
        {
            resetIK();
        }
    }

    //resets IK (called when not looking at a control)
    protected void resetIK()
    {
        my_animation_controller.setLeftArmIKTransform(null);
        my_animation_controller.setRightArmIKTransform(null, Vector3.zero);
        my_animation_controller.resetLerpSpeed();
        my_animation_controller.setAnimatorLayerWeight("RightHandLayer", 0.0f);
        my_animation_controller.setAnimatorLayerWeight("LeftHandLayer", 0.0f);
        my_animation_controller.setHandInteractionType(AnimatorHandler.HandInteractionType.None);
    }

    //runs on FixedUpdate() time (this code is meant to improve raycast consistency/avoid flickering)
    protected IEnumerator rayCheck()
    {
        float cooldown = 0.0f;
        current_ray_target = null;
        while (true)
        {
            if (plr_camera != null && is_active == true)
            {
                if (Physics.Raycast(new Ray(plr_camera.transform.position, plr_camera.transform.forward), out RaycastHit hit, RAYCAST_RANGE, LayerMask.GetMask("RayTarget")))
                {
                    if (current_ray_target == null || current_ray_target.name.CompareTo(hit.collider.gameObject.name) != 0)
                    {
                        current_ray_target = hit.collider;
                        control_update_flag = true;
                    }
                    cooldown = 0.0f;
                }
                else
                {
                    cooldown += Time.fixedDeltaTime;
                    if (cooldown >= 0.12f)
                    {
                        current_ray_target = null;
                        cooldown = 0.0f;
                    }
                }
            }
            else
            {
                cooldown = 0.0f;
                current_ray_target = null;
            }

            yield return new WaitForFixedUpdate();
        }
    }

    private void checkForPause()
    {
        //handle pausing and unpausing
        if (Input.GetKeyDown(KeyCode.Escape) == true && can_pause == true)
        {
            if (paused == false)
            {
                pause();
            }
            else
            {
                unpause();
            }
        }
    }

    //runs on Update() time
    protected IEnumerator controlCheck()
    {
        while (is_sitting == true)
        {
            yield return null;
            checkForPause();
            checkForControlsAndInputs();
        }

        StopCoroutine(ray_target_check_coroutine);
        control_check_coroutine = null;
        ray_target_check_coroutine = null;
    }

    //called by controlCheck() every frame, checks if trying to unsit/shift then checks for RayTargets
    protected void checkForControlsAndInputs()
    {
        if (plr_camera != null)
        {
            if (!paused && is_active)
            {
                //-----------------------------------------------CHECK FOR UNSEATING/SHIFTING--------------------------------------------------
                if (player_prefab.GetComponent<PlayerMove>().IsShifting() == false)
                {
                    //check if trying to unseat
                    if (UnityEngine.Input.GetKeyDown(input_options[13][0])) //trying to stand up
                    {
                        initiateGetUp();
                        return;
                    }

                    //check if trying to shift
                    if (UnityEngine.Input.GetKeyDown(KeyCode.LeftShift) || UnityEngine.Input.GetKeyDown(KeyCode.RightShift)) //trying to shift
                    {
                        attemptSeatShift();
                    }
                }

                //----------------------------------------------------CHECK FOR RAYTARGETS------------------------------------------------------
                if (current_ray_target != null) //check if raycast hit something
                {
                    //check if current HUDInfo is different from RayTarget HUDInfo
                    if (control_update_flag == true)
                    {
                        if (current_info != null && current_info.numOptions() > 0)
                        {
                            foreach (Button b in current_info.getButtons())
                            {
                                b.updateVisibility(false); //disconnect old buttons from visual updates
                            }
                        }

                        HUDInfo temp_info = checkRayTarget(Vector3.Distance(plr_camera.transform.position, current_ray_target.ClosestPoint(plr_camera.transform.position)));
                        current_info = temp_info;
                        
                        if (current_info != null)
                        {
                            control_update_flag = false;
                            if (HUD_setting < 3) //default or minimized
                            {
                                initializePrimaryInfo();
                            }
                            updateCursorMode();
                            updateInfoOverlayOffset();
                            secondary_script.updateSecondaryControlInformation(current_info);
                        }
                    }
                    else if (current_info != null && HUD_setting < 3) //default or minimized
                    {
                        updateButtons(current_info);
                    }

                    //only if update if info exists
                    if (current_info != null)
                    {
                        //handle info showing/hiding
                        if (current_info.hasInfo() == true)
                        {
                            //check if trying to show/hide info with tab key
                            if (UnityEngine.Input.GetKeyDown(KeyCode.Tab) && HUD_setting == 0)
                            {
                                secondary_script.toggleControlInformationVisibility(current_info);
                            }
                        }

                        //handle power consumption for power-consuming controls
                        if (current_info.getConsumesPower() == true)
                        {
                            secondary_script.updatePowerConsumption(current_info);
                        }

                        //---------------------------------------------------HANDLE IK--------------------------------------------------------------
                        updateIK();

                        //---------------------------------------------------HANDLE INPUTS----------------------------------------------------------
                        List<KeyCode> current_inputs = new List<KeyCode>(); //get all inputted keys
                        for (int b = 0; b < current_info.numOptions(); b++)
                        {
                            Button curr_button = current_info.getButtons()[b];
                            bool pressed = false;
                            for (int i = 0; i < input_options[curr_button.getControlIndex()].Length; i++)
                            {
                                if (curr_button.getTogglable() == false)
                                {
                                    if (UnityEngine.Input.GetKey(input_options[curr_button.getControlIndex()][i])) //GetKey
                                    {
                                        pressed = true;
                                    }
                                }
                                else
                                {
                                    if (UnityEngine.Input.GetKeyDown(input_options[curr_button.getControlIndex()][i])) //GetKeyDown
                                    {
                                        pressed = true;
                                    }
                                }
                                if (pressed == true)
                                {
                                    current_inputs.Add(input_options[curr_button.getControlIndex()][i]);
                                    curr_button.highlight(Time.deltaTime);
                                    break;
                                }
                            }
                            if (pressed == false)
                            {
                                curr_button.darken(Time.deltaTime);
                            }
                        }

                        //-------------------------------------------FINAL ADJUSTMENTS--------------------------------------------------------------
                        primary_info.SetActive(true); //show UI indicator
                        secondary_script.setSittingOverlayVisibility(HUD_setting == 0);
                        float dt = Mathf.Min(Time.deltaTime, 1.0f / 30.0f);
                        if (current_controllable != null)
                        {
                            current_controllable.handleInputs(current_inputs, current_ray_target.gameObject, dt, currentSeat()); //call when all inputs have been checked
                        }
                        return;
                    }
                }
            }

            secondary_script.setSittingRightSideVisibility(false);
            primary_info.SetActive(false); //hide UI indicator if not looking at a control
            resetIK();
            updateCursorMode(true);
            updateInfoOverlayOffset();
        }
    }
}