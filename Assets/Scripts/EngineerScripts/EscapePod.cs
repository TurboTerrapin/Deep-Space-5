/*
    EscapePod.cs
    - Acts as a decoy
    Contributor(s): Jake Schott
    Last Updated: 12/6/2026
*/

using Unity.Netcode;
using UnityEngine;

public class EscapePod : MonoBehaviour, IDamageable
{
    //CLASS CONSTANTS
    private static Color EXPLOSION_COLOR = ReferenceAssistor.COLOR_OPTIONS[2];
    private static float EXPLOSION_SIZE = 4.0f;
    private static float EXPLOSION_DAMAGE = 0.25f;

    private float escape_pod_health = 7.0f;

    private void Start()
    {
        ReferenceAssistor.Instance.scenario_manager.addActiveEscapePod(gameObject);
    }

    public void damage(float damage, IDamageable.DamageType damage_type)
    {
        if (NetworkManager.Singleton.IsHost == false || escape_pod_health <= 0.0f)
        {
            return;
        }

        escape_pod_health = Mathf.Max(0.0f, escape_pod_health - damage);

        //handle destruction
        if (escape_pod_health <= 0.0f)
        {
            ReferenceAssistor.Instance.effects_handler.createExplosion(transform.position, EXPLOSION_SIZE, EXPLOSION_DAMAGE, EXPLOSION_COLOR);
            ReferenceAssistor.Instance.scenario_manager.removeInactiveEscapePod(gameObject);
            GetComponent<NetworkObject>().Despawn(true);
        }
    }
}