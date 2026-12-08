/*
    StatTracker.cs
    - Handles tracking of miscellaneous stats on a given run
    - Can be used for Steam achievements
    Contributor(s): Jake Schott
    Last Updated: 11/26/2026
*/

using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;
using TMPro;
using UnityEngine.SceneManagement;

public class StatTracker : NetworkBehaviour
{
    public GameObject ship_statistics_display;

    private Dictionary<string, int> session_stats = new Dictionary<string, int>() { 
        { "AnomaliesFaced", 0 },
        { "DestructAttempts", 0 },
        { "ItemsCollected", 0 },
        { "SignalJams", 0 },
        { "MessagesSent", 0 },
        { "TorpedoesFired", 0 },
        { "ProbesLaunched", 0 },
        { "ModulesFixed", 0 },
        { "BatteriesUsed", 0 },
        { "ItemsEjected", 0 },
        { "PowerRestarts", 0 },
    };

    public void incrementStat(string stat_category)
    {
        if (NetworkManager.Singleton.IsHost == true && SceneManager.GetActiveScene().name.CompareTo("TrainingEnvironment") != 0)
        {
            if (session_stats.ContainsKey(stat_category) == true)
            {
                int incremented_value = session_stats[stat_category] + 1;
                updateShipStatCategoryRPC(stat_category, incremented_value);
            }
        }
    }

    public void displayShipStatistics()
    {
        foreach (KeyValuePair<string, int> kvp in session_stats)
        {
            TMP_Text stat_label = ship_statistics_display.transform.Find(kvp.Key).GetComponent<TMP_Text>();
            stat_label.SetText(kvp.Value.ToString() + " " + stat_label.text);
        }
    }

    [Rpc(SendTo.Everyone)]

    private void updateShipStatCategoryRPC(string category, int value)
    {
        session_stats[category] = value;
    }
}
