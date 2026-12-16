using UnityEngine;

public static class SceneData
{
    public static string targetUI = null;
}

public class PauseMenuController : MonoBehaviour
{
    public GameObject PauseMenu;
    public GameObject ControlsMenu;
    public GameObject SettingsMenu;
    public GameObject ConfirmQuitMenu;
    public GameObject PlayerStatuses;

    private void UpdatePlayerStatuses(bool active)
    {
        if (PlayerStatuses == null)
        {
            return;
        }

        PlayerStatuses.SetActive(active);
    }

    private void OnEnable()
    {
        UpdatePlayerStatuses(true);
    }

    public void Unpause()
    {
        UpdatePlayerStatuses(false);
        SwitchTo(transform.parent.gameObject);
    }

    public void HandleResumeButtonClick()
    {
        PauseMenu.SetActive(false);
        PrimaryScript.Instance.unpause();
    }

    public void HandleControlsButtonClick()
    {
        SwitchTo(ControlsMenu);
    }

    public void HandleSettingsButtonClick()
    {
        SwitchTo(SettingsMenu);
    }

    public void HandleMainMenuButtonClick()
    {
        SwitchTo(ConfirmQuitMenu);
    }

    private void SwitchTo(GameObject target)
    {
        PauseMenu.SetActive(false);
        ControlsMenu.SetActive(false);
        SettingsMenu.SetActive(false);
        ConfirmQuitMenu.SetActive(false);

        target.SetActive(true);
    }
}
