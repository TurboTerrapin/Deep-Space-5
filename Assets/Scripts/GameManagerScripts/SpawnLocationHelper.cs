/*
    SpawnLocationHelper.cs
    - Handles allocating locations for randomly-spawned items (asteroids, mines, etc.)    
    - Handles spawning collectible items in WorldRoot
    Contributor(s): Henryk Musial, Jake Schott
    Last Updated: 12/4/2026
*/

using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Unity.Netcode;
using UnityEngine;

//contains info for an off-limits spawn location (ex. RLGL spectacle) at the start of a scenario
public struct OffLimitsSpawnLocation
{
    public Vector3 position;
    public float radius;

    public OffLimitsSpawnLocation(Vector3 position, float radius)
    {
        this.position = position;
        this.radius = radius;
    }
}

public class SpawnLocationHelper
{
    //CLASS CONSTANTS
    private static int MAX_SPAWN_LOCATION_SEARCH_ATTEMPTS = 30;
    private static Vector3[] CLUSTER_SPAWN_POINTS = new Vector3[]
    {
        new Vector3(15.0f, 0.0f, 0.0f),
        new Vector3(-0.5f, 0.0f, 5.5f),
        new Vector3(-0.75f, -5.25f, -5.0f),
        new Vector3(3.7f, 7.05f, 12.85f),
        new Vector3(-1.95f, 15.0f, 1.5f),
        new Vector3(9.4f, 11.4f, -9.6f),
        new Vector3(9.55f, 10.85f, 4.05f),
        new Vector3(-11.75f, 10.65f, 8.1f),
        new Vector3(-8.85f, 0.0f, 15.3f),
        new Vector3(-17.2f, 4.05f, -6.1f),
        new Vector3(-5.4f, 10.8f, -9.55f),
        new Vector3(-9.7f, -12.45f, 11.5f),
        new Vector3(-15.05f, -2.8f, 3.75f),
        new Vector3(-11.3f, -3.25f, -17.15f),
        new Vector3(-0.05f, -19.5f, -3.5f),
        new Vector3(-0.05f, -17.25f, -16.75f),
        new Vector3(-12.5f, -13.05f, -5.05f),
        new Vector3(11.25f, -13.85f, -6.5f),
        new Vector3(0.25f, -0.2f, -16.25f),
        new Vector3(5.3f, -15.5f, 11.2f),
        new Vector3(12.25f, -1.2f, -12.05f),
        new Vector3(11.95f, -4.3f, 12.2f),
    };

    //returns a list of coordinates of length num_points that is of at least min_distance from each other and not intersecting with off-limits locations
    public static List<Vector3> generateSpawnLocations(float min_distance, int num_points, List<OffLimitsSpawnLocation> off_limits_locations)
    {
        Vector3 world_root_center = new Vector3(0.0f, 0.0f, ScenarioManager.BOUNDARY_SIZE * 0.5f);
        List<Vector3> spawn_locations = new List<Vector3>(num_points);
        float spawn_area_radius = ScenarioManager.BOUNDARY_SIZE * 0.45f;
        float spawn_area_height = ScenarioManager.BOUNDARY_ALTITUDE * 2.0f;

        float cell_size = min_distance / Mathf.Sqrt(3.0f); //grid cell size = minDistance / sqrt(3)

        //any two points in adjacent cells are within minDistance
        int grid_width = Mathf.CeilToInt((2.0f * spawn_area_radius) / cell_size);
        int grid_height = Mathf.CeilToInt(spawn_area_height / cell_size);

        //initialize 3D grid array to store indices of points and populate (-1 for empty cell)
        int[,,] grid = new int[grid_width, grid_height, grid_width];
        for (int i = 0; i < grid_width; i++)
        {
            for (int j = 0; j < grid_height; j++)
            {
                for (int k = 0; k < grid_width; k++)
                {
                    grid[i, j, k] = -1;
                }
            }
        }

        //helper to get grid cell coordinates for a point
        Vector3Int getGridCoordinate(Vector3 point)
        {
            //convert from world coordinates (centered at 0) to grid indices
            float x = point.x + spawn_area_radius; //shift so min is 0
            float y = point.y + spawn_area_height / 2.0f;
            float z = point.z + spawn_area_radius;

            int xi = Mathf.FloorToInt(x / cell_size);
            int yi = Mathf.FloorToInt(y / cell_size);
            int zi = Mathf.FloorToInt(z / cell_size);
            return new Vector3Int(Mathf.Clamp(xi, 0, grid_width - 1), Mathf.Clamp(yi, 0, grid_height - 1), Mathf.Clamp(zi, 0, grid_width - 1));
        }

        //helper to test if point is too close to any existing point
        bool isValid(Vector3 point)
        {
            Vector3Int coordinate = getGridCoordinate(point);

            //check cells in a 3 x 3 x 3 neighborhood
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        int nx = coordinate.x + dx;
                        int ny = coordinate.y + dy;
                        int nz = coordinate.z + dz;

                        if (nx < 0 || nx >= grid_width || ny < 0 || ny >= grid_height || nz < 0 || nz >= grid_width) //neighbor index is outside of grid bounds
                        {
                            continue; //skip
                        }

                        int idx = grid[nx, ny, nz];

                        if (idx != -1 && Vector3.Distance(point, spawn_locations[idx]) < min_distance) //cell is occupied and fails euclidean distance check
                        {
                            return false; //point is invalid
                        }
                    }
                }
            }

            if (off_limits_locations != null)
            {
                for (int i = 0; i < off_limits_locations.Count; i++)
                {
                    float required_distance = off_limits_locations[i].radius + min_distance;
                    if (Vector3.Distance(point, off_limits_locations[i].position) < required_distance)
                    {
                        return false; //point is invalid
                    }
                }
            }

            return true; //valid point
        }

        //generate spawn points
        for (int i = 0; i < num_points; i++)
        {
            bool found = false;

            for (int attempt = 0; attempt < MAX_SPAWN_LOCATION_SEARCH_ATTEMPTS; attempt++)
            {
                //calculate a random point within the volume of a cylinder 
                float angle = Random.Range(0f, 2.0f * Mathf.PI); //random angle between 0 & 360 deg
                float r = spawn_area_radius * Mathf.Sqrt(Random.Range(0f, 1.0f)); //random radius sqrt for uniform distribution on circle 

                //convert polar xz coords to cartesian
                float x = r * Mathf.Cos(angle);
                float z = r * Mathf.Sin(angle);

                float y = Random.Range(-spawn_area_height / 2.0f, spawn_area_height / 2.0f); //random height 

                Vector3 candidate_point = new Vector3(x, y, z);

                if (isValid(candidate_point))
                {
                    spawn_locations.Add(candidate_point);
                    Vector3Int coord = getGridCoordinate(candidate_point);
                    grid[coord.x, coord.y, coord.z] = spawn_locations.Count - 1; //store point index
                    found = true;
                    break;
                }
            }

            //fallback just in case
            if (!found)
            {
                //generate a point without a min distance check
                float angle = Random.Range(0f, 2.0f * Mathf.PI);
                float r = spawn_area_radius * Mathf.Sqrt(Random.Range(0f, 1.0f));
                float x = r * Mathf.Cos(angle);
                float z = r * Mathf.Sin(angle);
                float y = Random.Range(-spawn_area_height / 2.0f, spawn_area_height / 2.0f);
                spawn_locations.Add(new Vector3(x, y, z));
            }
        }

        //add world_root_center
        for (int i = 0; i < spawn_locations.Count; i++)
        {
            spawn_locations[i] += world_root_center;
        }

        return spawn_locations;
    }


    //called by generatePathLocation() and PilotingSystem.CalculatePoint()
    public static Vector2 getBoundaryPointFromAngle(float ang)
    {
        Vector2 return_point = Vector2.zero;
        float path_slope = Mathf.Tan(Mathf.Deg2Rad * ang);
        return_point.x = ((ScenarioManager.BOUNDARY_SIZE * 0.5f) * (ScenarioManager.BOUNDARY_SIZE * 0.5f)) / (1.0f + (path_slope * path_slope));
        return_point.x = Mathf.Sqrt(return_point.x);
        return_point.y = return_point.x * path_slope;
        return return_point;
    }

    //called by generatePaths() to generate the points for the entrance/exit channels
    public static Vector2 generatePathLocation()
    {
        float path_angle = Random.Range(0.0f, 15.0f);
        Vector2 path_point = getBoundaryPointFromAngle(path_angle);
        //determine if the path point will be above or below the midline of the circle/boundary
        if (Random.Range(0, 2) == 0)
        {
            path_point.y *= -1;
        }
        return path_point;
    }

    //spawns a cluster at the given point
    public static void spawnCollectibleCluster(Vector3 cluster_position)
    {
        GameObject valuable_point_map_marker = GameObject.Instantiate(ReferenceAssistor.Instance.valuable_point_map_marker, ReferenceAssistor.Instance.world_root.transform);
        valuable_point_map_marker.transform.localPosition = cluster_position;
        valuable_point_map_marker.GetComponent<NetworkObject>().SynchronizeTransform = true;
        valuable_point_map_marker.GetComponent<NetworkObject>().SpawnWithOwnership(0, true);
        valuable_point_map_marker.GetComponent<NetworkObject>().TrySetParent(ReferenceAssistor.Instance.world_root);
        ValuablePointMapMarker vpmm = valuable_point_map_marker.GetComponent<ValuablePointMapMarker>();

        List<int> possible_collectible_points = Enumerable.Range(0, CLUSTER_SPAWN_POINTS.Length).ToList();
        for (int k = 0; k < CLUSTER_SPAWN_POINTS.Length; k++)
        {
            int item_index;
            if (Random.Range(0, 3) < 2) //spawn utility item
            {
                item_index = ReferenceAssistor.Instance.scenario_manager.getRandomUtilityItemIndex();
            }
            else //spawn torpedo item
            {
                item_index = ReferenceAssistor.Instance.scenario_manager.getRandomTorpedoItemIndex() + 4;
            }

            int spawn_index = Random.Range(0, possible_collectible_points.Count);
            ReferenceAssistor.Instance.scenario_manager.spawnCollectibleItem(cluster_position + CLUSTER_SPAWN_POINTS[possible_collectible_points[spawn_index]], item_index, vpmm);
            possible_collectible_points.Remove(possible_collectible_points[spawn_index]);
        }
    }

    //spawns collectible items
    public static List<OffLimitsSpawnLocation> spawnCollectibleClusters(int number_of_clusters, Vector2 origin_point, float minimum_distance_from_origin_point, float outer_radius)
    {
        //track cluster positions to add as off-limits spawn locations
        List<OffLimitsSpawnLocation> off_limits_locations = new List<OffLimitsSpawnLocation>();

        //spawn collectible clusters
        List<Vector3> occupied_cluster_spawns = new List<Vector3>();
        for (int i = 0; i < number_of_clusters; i++)
        {
            bool location_found = false;
            Vector3 cluster_position = Vector3.zero;
            while (location_found == false)
            {
                location_found = true;
                Vector2 cluster_adjustment = (minimum_distance_from_origin_point + Random.Range(0.0f, outer_radius)) * Random.onUnitCircle;
                cluster_position = new Vector3(origin_point.x + cluster_adjustment.x, Random.Range(-60.0f, 60.0f), origin_point.y + cluster_adjustment.y);
                foreach (Vector3 existing_location in occupied_cluster_spawns)
                {
                    if (Vector3.Distance(existing_location, cluster_position) < 300.0f)
                    {
                        location_found = false;
                        break;
                    }
                }
            }

            //spawn the cluster and record its position as an off-limits spawn location
            spawnCollectibleCluster(cluster_position);
            off_limits_locations.Add(new OffLimitsSpawnLocation((cluster_position - new Vector3(0.0f, 0.0f, 2500.0f)), 100.0f));
        }

        return off_limits_locations;
    }
}