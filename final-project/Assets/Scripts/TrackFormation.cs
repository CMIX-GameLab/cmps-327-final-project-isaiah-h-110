using System;
using System.Collections.Generic;
using UnityEngine;

public class TrackFormation : MonoBehaviour
{
    public enum Shape { StraightLine, CurvedLine, Circle, Grid, Zigzag, Custom, Corridor, Diamond }
    [Serializable] public class PrefabOverride { [Min(0)] public int index; public GameObject prefab; }
    [Serializable] public class WeightedPrefab { public GameObject prefab; [Min(0f)] public float weight = 1f; }
    public Shape formationType;
    public GameObject defaultPrefab;
    [Min(1)] public int objectCount = 10;
    [Min(.01f)] public float spacing = 3f;
    [Range(-360f, 360f)] public float curveAngle = 60f;
    [Min(.01f)] public float circleRadius = 5f;
    public GameObject centerPrefab;
    [Min(1)] public int rows = 3, columns = 3;
    [Min(0f)] public float zigzagWidth = 4f;
    public List<Vector3> customPositions = new List<Vector3>();
    public List<PrefabOverride> prefabOverrides = new List<PrefabOverride>();
    [Header("Additional Formations")]
    [Min(.01f)] public float corridorWidth = 6f;
    [Range(1, 30)] public int diamondSize = 3;
    public bool fillDiamond = true;
    [Header("Prefab Selection")]
    public bool randomizePrefabs;
    public int randomSeed = 1;
    public List<WeightedPrefab> weightedPrefabPool = new List<WeightedPrefab>();
    public bool lockEnemyMovement;
    [Header("Placement")]
    public bool snapToGround = true;
    public LayerMask groundLayer;
    public float heightOffset = .75f;
    [Min(.01f)] public float probeHeight = 20f, probeDepth = 50f;
    public bool alignToSurface, facePathDirection;
    public Vector3 rotationOffset;
    public bool showPreview = true;
    [SerializeField, HideInInspector] private Transform generatedRoot;
    public Transform GeneratedRoot { get => generatedRoot; set => generatedRoot = value; }

    public struct Placement
    {
        public GameObject prefab;
        public Vector3 position;
        public Quaternion rotation;
        public bool groundFound;
    }

    public List<Placement> GetPlacements()
    {
        var points = new List<Vector3>();
        int count = Mathf.Clamp(objectCount, 1, 2000);
        float step = Mathf.Max(.01f, spacing);
        float angle = curveAngle * Mathf.Deg2Rad;
        if (formationType == Shape.Custom) points.AddRange(customPositions);
        else if (formationType == Shape.Corridor)
        {
            for (int i = 0; i < Mathf.Min(count, 1000); i++)
            {
                points.Add(new Vector3(-corridorWidth * .5f, 0, i * step));
                points.Add(new Vector3(corridorWidth * .5f, 0, i * step));
            }
        }
        else if (formationType == Shape.Diamond)
        {
            int size = Mathf.Clamp(diamondSize, 1, 30);
            for (int z = -size; z <= size; z++)
            {
                int width = size - Mathf.Abs(z);
                for (int x = -width; x <= width; x++)
                    if ((fillDiamond || Mathf.Abs(x) == width) && (centerPrefab == null || x != 0 || z != 0)) points.Add(new Vector3(x * step, 0, z * step));
            }
        }
        else if (formationType == Shape.Grid)
        {
            int r = Mathf.Clamp(rows, 1, 100), c = Mathf.Clamp(columns, 1, 100);
            for (int y = 0; y < r; y++)
                for (int x = 0; x < c && points.Count < 2000; x++)
                    points.Add(new Vector3((x - (c - 1) * .5f) * step, 0, y * step));
        }
        else for (int i = 0; i < count; i++)
        {
            Vector3 p = Vector3.forward * (i * step);
            switch (formationType)
            {
                case Shape.CurvedLine:
                    if (count > 1 && Mathf.Abs(angle) > .0001f)
                    {
                        float a = angle * i / (count - 1), radius = step * (count - 1) / angle;
                        p = new Vector3(radius * (1 - Mathf.Cos(a)), 0, radius * Mathf.Sin(a));
                    }
                    break;
                case Shape.Circle:
                    float theta = i * Mathf.PI * 2 / count;
                    p = new Vector3(Mathf.Sin(theta), 0, Mathf.Cos(theta)) * Mathf.Max(.01f, circleRadius);
                    break;
                case Shape.Zigzag:
                    p.x = (i % 2 == 0 ? -1 : 1) * zigzagWidth * .5f;
                    break;
            }
            points.Add(p);
        }
        var result = new List<Placement>();
        var random = new System.Random(randomSeed);
        for (int i = 0; i < points.Count; i++)
        {
            GameObject prefab = SelectPrefab(random);
            foreach (var item in prefabOverrides) if (item != null && item.index == i && item.prefab != null) prefab = item.prefab;
            Vector3 direction = Vector3.forward;
            if (formationType == Shape.Circle && points.Count > 1) direction = new Vector3(points[i].z, 0, -points[i].x);
            else if (formationType != Shape.Grid && formationType != Shape.Corridor && formationType != Shape.Diamond && points.Count > 1) direction = i < points.Count - 1 ? points[i + 1] - points[i] : points[i] - points[i - 1];
            result.Add(BuildPlacement(prefab, points[i], direction));
        }
        if ((formationType == Shape.Circle || formationType == Shape.Diamond) && centerPrefab != null) result.Add(BuildPlacement(centerPrefab, Vector3.zero, Vector3.forward));
        return result;
    }

    private GameObject SelectPrefab(System.Random random)
    {
        if (randomizePrefabs)
        {
            double total = 0;
            foreach (var item in weightedPrefabPool)
                if (item != null && item.prefab != null && item.weight > 0f) total += item.weight;
            if (total > 0)
            {
                double roll = random.NextDouble() * total;
                foreach (var item in weightedPrefabPool)
                    if (item != null && item.prefab != null && item.weight > 0f)
                    {
                        roll -= item.weight;
                        if (roll < 0) return item.prefab;
                    }
            }
        }
        return defaultPrefab;
    }

    private Placement BuildPlacement(GameObject prefab, Vector3 localPoint, Vector3 localDirection)
    {
        Vector3 position = transform.TransformPoint(localPoint), up = transform.up;
        bool found = !snapToGround;
        if (snapToGround)
        {
            foreach (var hit in SortedHits(position))
            {
                if (generatedRoot != null && hit.collider.transform.IsChildOf(generatedRoot)) continue;
                if (hit.collider.transform.IsChildOf(transform)) continue;
                position = hit.point;
                if (alignToSurface) up = hit.normal;
                found = true;
                break;
            }
        }
        position += (snapToGround ? Vector3.up : transform.up) * heightOffset;
        Vector3 forward = facePathDirection ? transform.TransformDirection(localDirection) : transform.forward;
        forward = Vector3.ProjectOnPlane(forward, up);
        if (forward.sqrMagnitude < .0001f) forward = Vector3.Cross(transform.right, up);
        if (forward.sqrMagnitude < .0001f) forward = Vector3.Cross(Vector3.right, up);
        if (forward.sqrMagnitude < .0001f) forward = Vector3.Cross(Vector3.forward, up);
        return new Placement { prefab = prefab, position = position, rotation = Quaternion.LookRotation(forward, up) * Quaternion.Euler(rotationOffset), groundFound = found };
    }

    private RaycastHit[] SortedHits(Vector3 position)
    {
        var hits = Physics.RaycastAll(position + Vector3.up * probeHeight, Vector3.down, probeHeight + probeDepth, groundLayer, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        return hits;
    }
}
