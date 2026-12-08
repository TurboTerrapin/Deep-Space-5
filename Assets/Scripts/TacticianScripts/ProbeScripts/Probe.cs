/*
    Probe.cs
    - Alerts ProbeController.cs when damaged
    - Handles visual things
    Contributor(s): Jake Schott
    Last Updated: 12/1/2026
*/

using System.Collections;
using UnityEngine;

public class Probe : MonoBehaviour, IDamageable
{
    private ProbeController probe_controller;
    private CollectibleItem collectible_item;

    private void Start()
    {
        probe_controller = ReferenceAssistor.Instance.module_handlers[1].GetComponent<ProbeController>();
        collectible_item = GetComponent<CollectibleItem>();
    }

    public void damage(float damage, IDamageable.DamageType damage_type)
    {
        probe_controller.damageProbe(damage);
    }

    //orange flashing
    public void toggleSelfDestructVisual()
    {
        GetComponent<MapItem>().setColor(ReferenceAssistor.COLOR_OPTIONS[2]);
        GetComponent<AudioSource>().Play();
        GetComponent<MeshRenderer>().renderingLayerMask = RenderingLayerMask.defaultRenderingLayerMask;
        StopAllCoroutines();
        StartCoroutine(selfDestruct());
    }

    IEnumerator selfDestruct()
    {
        //runs until destroyed
        while (true) 
        {
            collectible_item.setEmissiveMeshes(ReferenceAssistor.Instance.lit_orange);
            transform.GetChild(1).gameObject.SetActive(true);
            yield return new WaitForSeconds(0.1f);

            collectible_item.setEmissiveMeshes(ReferenceAssistor.Instance.pure_black); 
            transform.GetChild(1).gameObject.SetActive(false);
            yield return new WaitForSeconds(0.1f);
        }
    }
}