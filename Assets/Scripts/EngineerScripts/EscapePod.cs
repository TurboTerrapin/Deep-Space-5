/*
    EscapePod.cs
    - Acts as a decoy
    Contributor(s): Jake Schott
    Last Updated: 12/3/2026
*/

using Unity.Netcode;
using UnityEngine;

public class EscapePod : MonoBehaviour, IDamageable
{
    //CLASS CONSTANTS
    private static float EXPLOSION_SIZE = 10.0f;
    private static Color EXPLOSION_COLOR = ReferenceAssistor.COLOR_OPTIONS[2];

    private float escape_pod_health = 5.0f;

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
            ReferenceAssistor.Instance.effects_handler.createExplosion(transform.position, EXPLOSION_SIZE, false, EXPLOSION_COLOR);
            ReferenceAssistor.Instance.scenario_manager.removeInactiveEscapePod(gameObject);
            GetComponent<NetworkObject>().Despawn(true);
        }
    }
}