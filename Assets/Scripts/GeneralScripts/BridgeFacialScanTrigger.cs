/*
    BridgeFacialScanTrigger.cs
    - Used to send information to CrewManifest.cs about if the local player is nearby and facing the bridge facial scanner
    Contributor(s): Jake Schott
    Last Updated: 11/27/2026
*/

using UnityEngine;
using System.Collections;

public class BridgeFacialScanTrigger : MonoBehaviour
{
    private CrewManifest crew_manifest;
    private Coroutine player_rotation_checker_coroutine = null;

    private void Start()
    {
        crew_manifest = ReferenceAssistor.Instance.module_handlers[4].GetComponent<CrewManifest>();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.gameObject == ReferenceAssistor.Instance.player_manager.getLocalPlayer() && player_rotation_checker_coroutine == null)
        {
            player_rotation_checker_coroutine = StartCoroutine(playerRotationChecker(other.gameObject));
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (player_rotation_checker_coroutine != null)
        {
            player_rotation_checker_coroutine = null;
        }
    }

    IEnumerator playerRotationChecker(GameObject player_to_check)
    {
        GameObject player_camera = player_to_check.GetComponent<CameraMove>().GetCamera();
        do
        {
            float y_angle = player_to_check.transform.localRotation.eulerAngles.y;
            float x_angle = player_camera.transform.rotation.eulerAngles.x;
            if ((x_angle > 355.0f || x_angle < 15.0f) && (y_angle > 70.0f && y_angle < 110.0f) && crew_manifest.crew_manifest_display.activeSelf == true)
            {
                crew_manifest.localPlayerEnteredScanner();
            }
            else
            {
                crew_manifest.localPlayerLeftScanner();
            }

            yield return null;
        } 
        while (player_rotation_checker_coroutine != null);

        crew_manifest.localPlayerLeftScanner();
    }
}