/*
    CrewManifest.cs
    - Handles displaying crew member names from within the bridge
    - Handles logic behind the bridge facial scannr
    Contributor(s): Jake Schott
    Last Updated: 11/27/2026
*/

using System.Collections;
using System.Collections.Generic;
using Steamworks;
using TMPro;
using Unity.Netcode;
using UnityEngine;

public class CrewManifest : NetworkBehaviour
{
    //CLASS CONSTANTS
    private static Vector3[] BRIDGE_FACIAL_SCANNER_POSITIONS = { new Vector3(0.0f, 0.0f, 0.2f), new Vector3(0.0f, 0.0f, -0.2f) };
    private static float BRIDGE_FACIAL_SCANNER_COOLDOWN_TIME = 10.0f;

    private struct CrewMemberData
    {
        public string first_name;
        public string last_name;
        public int selected_clothing_option;
        public GameObject corresponding_crew_manifest_section;

        public CrewMemberData(string f_name, string l_name, int clothing_option)
        {
            first_name = f_name;
            last_name = l_name;
            selected_clothing_option = clothing_option;
            corresponding_crew_manifest_section = null;
        }
    }

    public GameObject bridge_facial_scanner;
    public GameObject crew_manifest_display;
    public AudioSource face_scanned_sound;
    public Color default_color;

    private Material[] bridge_facial_scanner_materials;
    private Dictionary<ulong, CrewMemberData> crew_member_data = new Dictionary<ulong, CrewMemberData>(); //key steam ID, value crew member data
    private Dictionary<ulong, Coroutine> facial_scan_cooldowns = new Dictionary<ulong, Coroutine>(); //key steam ID, value face scan cooldown coroutine

    private void Start()
    {
        bridge_facial_scanner_materials = bridge_facial_scanner.GetComponent<MeshRenderer>().materials;
        StartCoroutine(facialScannerBouncer());
    }

    private void swapFacialScannerLitMaterial(Material to_switch_to)
    {
        bridge_facial_scanner_materials[1] = to_switch_to;
        bridge_facial_scanner.GetComponent<MeshRenderer>().materials = bridge_facial_scanner_materials;
    }

    public void localPlayerEnteredScanner()
    {
        playerFacialScannedRPC(SteamClient.SteamId);
    }

    public void localPlayerLeftScanner()
    {
        if (facial_scan_cooldowns.ContainsKey(SteamClient.SteamId) == true && facial_scan_cooldowns[SteamClient.SteamId] == null)
        {
            playerFacialScanCooldownRPC(SteamClient.SteamId);
        }
    }

    IEnumerator facialScannerBouncer()
    {
        float elapsed_time = 0.0f;
        while (true)
        {
            //on
            swapFacialScannerLitMaterial(ReferenceAssistor.Instance.lit_neon);
            while (crew_manifest_display.activeSelf == true)
            {
                elapsed_time += Time.deltaTime;

                float move_percentage = Mathf.PingPong(elapsed_time, 1.0f);
                bridge_facial_scanner.transform.localPosition = Vector3.Lerp(BRIDGE_FACIAL_SCANNER_POSITIONS[0], BRIDGE_FACIAL_SCANNER_POSITIONS[1], move_percentage);

                yield return null;
            }

            //off
            swapFacialScannerLitMaterial(ReferenceAssistor.Instance.pure_black);
            while (crew_manifest_display.activeSelf == false)
            {
                yield return null;
            }
        }
    }

    public void reportAsReady()
    {
        string crew_member_name = CustomizeCharacterMenu.GetFirstName().ToUpper() + " " + CustomizeCharacterMenu.GetLastName().ToUpper();
        transmitCrewMemberNameRPC(SteamClient.SteamId, crew_member_name, CustomizeCharacterMenu.GetSelectedClothingOption());
    }

    public string getPlayerFirstInitialAndLastName(ulong player_id)
    {
        if (crew_member_data.ContainsKey(player_id) == true)
        {
            CrewMemberData cmd = crew_member_data[player_id];
            return cmd.first_name[0] + ". " + cmd.last_name;
        }
        return "";
    }

    public void updateCrewManifest()
    {
        GameObject lobby_handler = GameObject.Find("LobbyHandler");
        if (lobby_handler == null)
        {
            return;
        }

        List<ulong> plr_steam_ids = lobby_handler.GetComponent<LobbyHandler>().getPlayerSteamIDsInLobby();
        for (int i = 0; i < 4; i++)
        {
            if (i < plr_steam_ids.Count && crew_member_data.ContainsKey(plr_steam_ids[i]))
            {
                CrewMemberData cmd = crew_member_data[plr_steam_ids[i]];
                crew_manifest_display.transform.GetChild(1).GetChild(i).GetChild(1).GetComponent<TMP_Text>().SetText(getPlayerFirstInitialAndLastName(plr_steam_ids[i]));
                crew_manifest_display.transform.GetChild(1).GetChild(i).GetComponent<CanvasGroup>().alpha = 1.0f;
                ManualColorSwitcher.changeColor(crew_manifest_display.transform.GetChild(1).GetChild(i).gameObject, CustomizeCharacterMenu.CLOTHING_OPTION_CORRESPONDING_COLORS[cmd.selected_clothing_option]);
                crew_manifest_display.transform.GetChild(1).GetChild(i).GetChild(2).gameObject.SetActive(true);
                cmd.corresponding_crew_manifest_section = crew_manifest_display.transform.GetChild(1).GetChild(i).gameObject;
                crew_member_data[plr_steam_ids[i]] = cmd;
            }
            else
            {
                crew_manifest_display.transform.GetChild(1).GetChild(i).GetChild(1).GetComponent<TMP_Text>().SetText("----------------------");
                crew_manifest_display.transform.GetChild(1).GetChild(i).GetComponent<CanvasGroup>().alpha = 0.08f;
                ManualColorSwitcher.changeColor(crew_manifest_display.transform.GetChild(1).GetChild(i).gameObject, default_color);
                crew_manifest_display.transform.GetChild(1).GetChild(i).GetChild(2).gameObject.SetActive(false);
            }
        }
    }

    private void updateFacialScanStatus(ulong steam_id, bool enabled, float fill_amount)
    {
        GameObject facial_scan_section = crew_member_data[steam_id].corresponding_crew_manifest_section;
        if (facial_scan_section != null)
        {
            float a = 1.0f;
            if (enabled == false)
            {
                a = 0.2f;
            }
            facial_scan_section.transform.GetChild(2).GetComponent<CanvasGroup>().alpha = a;
            facial_scan_section.transform.GetChild(2).GetChild(1).GetComponent<UnityEngine.UI.Image>().fillAmount = fill_amount;
            facial_scan_section.transform.GetChild(2).GetChild(3).gameObject.SetActive(!enabled);
            facial_scan_section.transform.GetChild(2).GetChild(4).gameObject.SetActive(enabled);
        }
    }

    IEnumerator facialScanCooldown(ulong steam_id)
    {
        float cooldown_time = BRIDGE_FACIAL_SCANNER_COOLDOWN_TIME;

        while (cooldown_time > 0.0f)
        {
            cooldown_time = Mathf.Max(0.0f, cooldown_time - Time.deltaTime);

            updateFacialScanStatus(steam_id, true, cooldown_time / BRIDGE_FACIAL_SCANNER_COOLDOWN_TIME);

            yield return null;
        }

        updateFacialScanStatus(steam_id, false, 0.0f);
        facial_scan_cooldowns.Remove(steam_id);
    }

    [Rpc(SendTo.Everyone)]
    private void transmitCrewMemberNameRPC(ulong steam_id, string crew_member_name, int crew_member_clothing_option)
    {
        if (crew_member_data.ContainsKey(steam_id) == false)
        {
            string first_name = crew_member_name.Substring(0, crew_member_name.IndexOf(" "));
            string last_name = crew_member_name.Substring(first_name.Length + 1);
            crew_member_data.Add(steam_id, new CrewMemberData(first_name, last_name, crew_member_clothing_option));
        }
        updateCrewManifest();
    }

    [Rpc(SendTo.Everyone)]
    private void playerFacialScannedRPC(ulong steam_id)
    {
        if (facial_scan_cooldowns.ContainsKey(steam_id) == false)
        {
            face_scanned_sound.Play();
            facial_scan_cooldowns.Add(steam_id, null);
        }
        else
        {
            if (facial_scan_cooldowns[steam_id] != null)
            {
                face_scanned_sound.Play();
                StopCoroutine(facial_scan_cooldowns[steam_id]);
                facial_scan_cooldowns[steam_id] = null;
            }
        }
        updateFacialScanStatus(steam_id, true, 1.0f);
    }

    [Rpc(SendTo.Everyone)]
    private void playerFacialScanCooldownRPC(ulong steam_id)
    {
        if (facial_scan_cooldowns.ContainsKey(steam_id) == false)
        {
            facial_scan_cooldowns.Add(steam_id, null);
        }
        else
        {
            if (facial_scan_cooldowns[steam_id] != null)
            {
                StopCoroutine(facial_scan_cooldowns[steam_id]);
            }
        }
        facial_scan_cooldowns[steam_id] = StartCoroutine(facialScanCooldown(steam_id));
    }
}