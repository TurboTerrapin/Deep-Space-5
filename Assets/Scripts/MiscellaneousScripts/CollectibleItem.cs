/*
    CollectibleItem.cs
    - Implements ITractorBeamable
    - Used for items that can be collected once pulled in by the tractor beam
    - Handles illuminating/hiding objects (activated/deactivated by ShipBeacon in captain position)
    Contributor(s): Jake Schott
    Last Updated: 12/6/2026
*/

using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class CollectibleItem : MonoBehaviour, ITractorBeamable, IDamageable
{
    //CLASS CONSTANTS
    private static RenderingLayerMask illuminated_layer = (1 << 0) | (1 << 1);

    [SerializeField]
    private int item_category; //0 = normal items, 1 = torpedoes
    [SerializeField]
    private int item_index; //index according to ShipInventory
    [SerializeField]
    private float item_health = 5.0f;
    [SerializeField]
    private Color explosion_color;
    [SerializeField]
    private float explosion_size;
    [SerializeField]
    private float explosion_damage;

    private MeshRenderer collectible_mesh_renderer;

    private string serial_number; //unique identifier
    private bool is_active_probe = false;
    private ValuablePointMapMarker valuable_point_map_marker;
    private Dictionary<int, Material> emissive_material_tracker = new Dictionary<int, Material>();
    private Material[] collectible_materials_list;

    private void Start()
    {
        //if not host, destroy collider/rigidbody and rely on Network Object to send transform updates through host
        if (NetworkManager.Singleton.IsHost == false)
        {
            Component.Destroy(transform.GetComponent<Collider>());
        }

        collectible_mesh_renderer = GetComponent<MeshRenderer>();
        is_active_probe = (transform.GetComponent<Probe>() != null);
        collectible_materials_list = GetComponent<MeshRenderer>().materials;
        for (int i = 0; i < collectible_materials_list.Length; i++)
        {
            if (collectible_materials_list[i].GetColor("_EmissionColor") != Color.black)
            {
                emissive_material_tracker.Add(i, collectible_materials_list[i]);
            }
        }
        setIlluminated(true);
    }

    private void OnDestroy()
    {
        //remove item from corresponding map marker list
        if (valuable_point_map_marker != null && valuable_point_map_marker.GetComponent<NetworkObject>().IsSpawned == true)
        {
            valuable_point_map_marker.removeItem(gameObject);
        }
    }

    public void damage(float damage, IDamageable.DamageType damage_type)
    {
        if (NetworkManager.Singleton == null || NetworkManager.Singleton.IsHost == false || is_active_probe == true || item_health <= 0.0f) //probe damage handled by Probe.cs
        {
            return;
        }

        item_health = Mathf.Max(0.0f, item_health - damage);

        //handle destruction
        if (item_health <= 0.0f)
        {
            //explode and destroy
            ReferenceAssistor.Instance.effects_handler.createExplosion(transform.position, explosion_size, explosion_damage, explosion_color);
            GetComponent<NetworkObject>().Despawn(true);
        }
    }

    public void setIlluminated(bool illuminated)
    {
        if (is_active_probe == true)
        {
            return;
        }

        if (illuminated == true)
        {
            collectible_mesh_renderer.renderingLayerMask = illuminated_layer;
            foreach (KeyValuePair<int, Material> kvp in emissive_material_tracker)
            {
                collectible_materials_list[kvp.Key] = kvp.Value;
            }
        }
        else
        {
            collectible_mesh_renderer.renderingLayerMask = RenderingLayerMask.defaultRenderingLayerMask;
            setEmissiveMeshes(ReferenceAssistor.Instance.pure_black);
        }

        collectible_mesh_renderer.materials = collectible_materials_list;
    }

    public void setEmissiveMeshes(Material to_set_to)
    {
        foreach (KeyValuePair<int, Material> kvp in emissive_material_tracker)
        {
            collectible_materials_list[kvp.Key] = to_set_to;
        }
        collectible_mesh_renderer.materials = collectible_materials_list;
    }

    public void setValuablePointMapMarker(ValuablePointMapMarker marker)
    {
        valuable_point_map_marker = marker;
        valuable_point_map_marker.addItem(gameObject);
    }

    public bool getTractorBeamable()
    {
        return true;
    }

    public Texture getItemTexture()
    {
        return ReferenceAssistor.Instance.spaceship.GetComponent<ShipInventory>().getItemTexture(item_category, item_index);
    }

    public Color getItemColor()
    {
        return ReferenceAssistor.Instance.spaceship.GetComponent<ShipInventory>().getItemColor(item_category, item_index);
    }

    public int getItemCategory()
    {
        return item_category;
    }

    public int getItemIndex()
    {
        return item_index;
    }

    public string getSerialNumber()
    {
        return serial_number;
    }

    public float getExplosionSize()
    {
        return explosion_size;
    }

    public float getExplosionDamage()
    {
        return explosion_damage;
    }

    public void setItemCategory(int category)
    {
        if (category < 0 || category > 1)
        {
            return;
        }
        item_category = category;   
    }

    public void setItemIndex(int index)
    {
        if (index < 0)
        {
            return;
        }

        if (item_category == 0)
        {
            if (index >= ShipInventory.ITEM_NAMES.Count)
            {
                return;
            }
        }
        else
        {
            if (index >= ShipInventory.TORPEDO_NAMES.Count)
            {
                return;
            }
        }

        item_index = index;
    }

    public void setSerialNumber(string serial_num)
    {
        serial_number = serial_num;
    }
}