/*
    ValuablePointMapMarker.cs
    - Tracks a list of items and removes map marker once all are found
    Contributor(s): Jake Schott
    Last Updated: 12/4/2026
*/

using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;

public class ValuablePointMapMarker : NetworkBehaviour
{
    private List<GameObject> items_to_track = new List<GameObject>();

    public void addItem(GameObject item_to_add)
    {
        if (NetworkManager.Singleton.IsHost == false)
        {
            return;
        }

        items_to_track.Add(item_to_add);
    }

    public void removeItem(GameObject item_to_remove)
    {
        if (NetworkManager.Singleton.IsHost == false || GetComponent<NetworkObject>().IsSpawned == false)
        {
            return;
        }

        items_to_track.Remove(item_to_remove);

        //check if any items are left
        foreach (GameObject item in items_to_track)
        {
            if (item != null)
            {
                return;
            }
        }

        //no more items connected to this point so despawn
        GetComponent<NetworkObject>().Despawn(true);
    }
}
