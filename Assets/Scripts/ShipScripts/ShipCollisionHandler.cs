/*
    ShipCollisionHandler.cs
    - Deals with collision impacts
    - Communicates to ShipHealth 
    Contributor(s): Henryk Musial
    Last Updated: 12/10/2026
*/

using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

public class ShipCollisionHandler : MonoBehaviour
{
    //CLASS CONSTANTS
    private static float COLLISION_DAMAGE_INFLICTION_PER_UNIT_OF_MASS_AT_MAX_SPEED = 0.05f; //does 25 damage to object if traveling at max speed
    private static float NOT_FORWARD_SECTION_COLLISION_MODIFIER = 0.5f; //does half as much damage if not the forward section
    private static float SHIP_DAMAGE_RELATIVE_TO_INFLICTED_DAMAGE_MODIFIER = 0.5f; //does half as much damage to ship as it does to the collision object

    public List<Collider> shipColliders = new List<Collider>();

    private ShipHealth shipHealth;
    private ImpulseThrottle impulseThrottle;
    private SublightBurst sublightBurst;
    private EngineCoolantSupply engineCoolantSupply;

    private void Start()
    {
        shipHealth = GetComponent<ShipHealth>();
        impulseThrottle = ReferenceAssistor.Instance.module_handlers[0].GetComponent<ImpulseThrottle>();
        sublightBurst = ReferenceAssistor.Instance.module_handlers[0].GetComponent<SublightBurst>();
        engineCoolantSupply = ReferenceAssistor.Instance.module_handlers[2].GetComponent<EngineCoolantSupply>();

        //if not host, destroy this and colliders
        if (NetworkManager.Singleton.IsHost == false)
        {
            foreach (Collider collider in shipColliders)
            {
                GameObject.Destroy(collider.gameObject);
            }
            Destroy(this);
        }
    }

    public void HandleCollision(Collider shipSectionCollider, Collider impactObjectCollider)
    {
        //ignore explosion colliders
        if (impactObjectCollider.GetComponent<Explosion>() != null)
        {
            return;
        }

        //get mass of object
        Rigidbody impactObjectRigidbody = impactObjectCollider.GetComponent<Rigidbody>();
        float mass = 1.0f;
        if (impactObjectRigidbody != null)
        {
            mass = impactObjectRigidbody.mass;
        }

        //calculate damage based on ship speed and collider volume
        float ship_speed_relative_to_max = Mathf.Max((impulseThrottle.getCurrentImpulse() * engineCoolantSupply.getMaxImpulseSpeedBasedOnEngineTemperature()), Mathf.Ceil(sublightBurst.getSublightBurstFactor()));
        float damage_to_deal = (ship_speed_relative_to_max * mass * COLLISION_DAMAGE_INFLICTION_PER_UNIT_OF_MASS_AT_MAX_SPEED);
        if (damage_to_deal <= 0.0f)
        {
            return;
        }

        //check section
        int sectionIndex = shipColliders.IndexOf(shipSectionCollider);
        if (sectionIndex > 0)
        {
            damage_to_deal *= NOT_FORWARD_SECTION_COLLISION_MODIFIER; //adjust damage (not a head-on collision)
        }

        //damage the object being impacted
        IDamageable[] damage_targets = impactObjectCollider.GetComponents<IDamageable>();
        foreach (IDamageable damage_target in damage_targets)
        {
            damage_target.damage(damage_to_deal, IDamageable.DamageType.Collision);
        }

        //damage the ship directly
        shipHealth.damageSection(damage_to_deal * SHIP_DAMAGE_RELATIVE_TO_INFLICTED_DAMAGE_MODIFIER, sectionIndex);
    }
}