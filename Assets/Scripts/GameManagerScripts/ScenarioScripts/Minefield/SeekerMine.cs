/*
    SeekerMine.cs
    Contributor(s): Henryk Musial
*/

using Unity.Netcode;
using UnityEngine;
using System.Collections;

public class SeekerMine : Mine, IDamageable, ITorpedoTargetable
{
    private static float MOVE_SPEED = 35.0f;
    private static float ROTATION_SPEED = 2.0f;
    private static Color EXPLOSION_COLOR = new Color(1.0f, 0.0f, 0.0f);

    private void Start()
    {
        move_speed = MOVE_SPEED;
        rotation_speed = ROTATION_SPEED;
        explosion_color = EXPLOSION_COLOR;

        target_ship = ReferenceAssistor.Instance.spaceship.transform;
        mine_light_material = mine_light.GetComponent<Renderer>().material;
        mine_shield_material = new Material(mine_shield.GetComponent<Renderer>().material);
        mine_shield.GetComponent<Renderer>().material = mine_shield_material;
        mine_field = GameObject.FindGameObjectWithTag("ScenarioHandler").GetComponent<Minefield>();

        if (NetworkManager.Singleton.IsHost == false)
        {
            Component.Destroy(GetComponent<Collider>());
        }

        StartCoroutine(MineController());
    }

    IEnumerator MineController()
    {
        while (target_ship != null)
        {
            if (currently_disabled == false && currently_resetting == false && ReferenceAssistor.Instance.scenario_manager.getGameOver() == false)
            {
                float distance_to_ship = Vector3.Distance(transform.position, target_ship.position);

                float distance_to_escape_pod = float.MaxValue;
                GameObject closest_escape_pod = ReferenceAssistor.Instance.scenario_manager.getClosestEscapePodInRange(transform.position, Minefield.DETECTION_RANGE);
                if (closest_escape_pod != null)
                {
                    distance_to_escape_pod = Vector3.Distance(transform.position, closest_escape_pod.transform.position);
                }

                if ((distance_to_escape_pod < distance_to_ship) && (distance_to_escape_pod < Minefield.DETECTION_RANGE))
                {
                    LookAtTarget(closest_escape_pod.transform); //target escape pod
                    MoveTowardTarget();
                }
                else if (distance_to_ship < mine_field.getMineDetectionRange())
                {
                    LookAtTarget(target_ship.transform); //target ship
                    MoveTowardTarget();
                }
            }

            yield return null;
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        // If touching the ship or escape pod and not permanently disabled, detonate
        if (permanently_disabled == false && health > 0.0f && (collision.gameObject.transform.parent.name.CompareTo("ShipColliders") == 0 || collision.transform.name.Contains("EscapePodActual") == true) && ReferenceAssistor.Instance.scenario_manager.getGameOver() == false)
        {
            Explode();
        }
    }
}