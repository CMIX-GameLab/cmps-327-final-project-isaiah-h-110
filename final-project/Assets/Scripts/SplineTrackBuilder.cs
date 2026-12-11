using UnityEngine;
using UnityEngine.Splines;
using UnityEngine.Rendering;
using System.Collections.Generic;

public class SplineTrackBuilder : MonoBehaviour
{
    public SplineContainer source;
    [Min(0)] public int splineIndex;
    [Min(0.1f)] public float roadWidth = 40f;
    [Min(0.1f)] public float visualSpacing = 1f;
    [Min(0.1f)] public float collisionSpacing = 2f;
    public bool useSplineBanking;
    public Material roadMaterial;
    public PhysicsMaterial physicsMaterial;
    [Min(0.1f)] public float textureRepeatDistance = 10f;

    [Header("Width Zones")]
    public bool enableWidthZones = true;
    [Range(2, 16)] public int bankSubdivisions = 6;
    [System.Serializable]
    public class ProfilePoint
    {
        [Range(0f, 1f)] public float position;
        public float leftExpansion, rightExpansion, leftElevation, rightElevation;
    }
    [System.Serializable]
    public class WidthZone
    {
        public string name = "Width Zone";
        [Range(0f, 1f)] public float start = 0.2f, end = 0.3f;
        public float leftExpansion = 15f, rightExpansion = 15f;
        [Min(0f)] public float transitionDistance = 40f;
        public bool advancedProfile;
        public List<ProfilePoint> profile = new List<ProfilePoint> { new ProfilePoint(), new ProfilePoint { position = 0.5f, rightExpansion = 20f, rightElevation = 3f }, new ProfilePoint { position = 1f } };
    }
    public List<WidthZone> widthZones = new List<WidthZone>();

    public Vector2 GetHalfWidths(float fraction, float length)
    {
        Vector2 widths = Vector2.one * roadWidth * 0.5f;
        if (enableWidthZones && length > 0f)
        {
            bool closed = source.Splines[splineIndex].Closed;
            foreach (WidthZone zone in widthZones)
            {
                if (zone == null) continue;
                float start = Mathf.Clamp01(zone.start), end = Mathf.Clamp01(zone.end);
                if (!closed && end < start) continue;
                float span = end - start;
                if (closed && span < 0f) span += 1f;
                if (span <= 0f) continue;
                float offset = fraction - start;
                if (closed) offset = Mathf.Repeat(offset, 1f);
                float weight = 0f;
                if (offset >= 0f && offset <= span) weight = 1f;
                else if (zone.transitionDistance > 0f)
                {
                    float gap = closed ? Mathf.Min(offset - span, 1f - offset) : offset < 0f ? -offset : offset - span;
                    weight = 1f - Mathf.SmoothStep(0f, 1f, gap * length / zone.transitionDistance);
                }
                Vector4 p = EvaluateProfile(zone, Mathf.Clamp01(offset / span));
                if (closed && offset > span && 1f - offset < offset - span) p = EvaluateProfile(zone, 0f);
                widths += new Vector2(p.x, p.y) * weight;
            }
        }
        return new Vector2(Mathf.Max(0.5f, widths.x), Mathf.Max(0.5f, widths.y));
    }

    public Vector4 EvaluateProfile(WidthZone zone, float t)
    {
        if (!zone.advancedProfile || zone.profile == null || zone.profile.Count == 0) return new Vector4(zone.leftExpansion, zone.rightExpansion, 0f, 0f);
        ProfilePoint a = null, b = null;
        foreach (ProfilePoint p in zone.profile)
        {
            if (p == null) continue;
            if (p.position <= t && (a == null || p.position > a.position)) a = p;
            if (p.position >= t && (b == null || p.position < b.position)) b = p;
        }
        a = a ?? b; b = b ?? a;
        if (a == null) return Vector4.zero;
        return Vector4.Lerp(new Vector4(a.leftExpansion, a.rightExpansion, a.leftElevation, a.rightElevation), new Vector4(b.leftExpansion, b.rightExpansion, b.leftElevation, b.rightElevation), Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a.position, b.position, t)));
    }

    public Vector2 GetEdgeElevations(float fraction, float length)
    {
        Vector2 heights = Vector2.zero;
        if (!enableWidthZones || length <= 0f) return heights;
        bool closed = source.Splines[splineIndex].Closed;
        foreach (WidthZone zone in widthZones)
        {
            if (zone == null || !zone.advancedProfile) continue;
            float span = zone.end - zone.start, offset = fraction - zone.start;
            if (closed) { if (span < 0f) span += 1f; offset = Mathf.Repeat(offset, 1f); }
            if (span <= 0f) continue;
            float gap = offset < 0f ? -offset : offset > span ? offset - span : 0f;
            bool before = offset < 0f || (closed && offset > span && 1f - offset < gap);
            if (before && closed) gap = 1f - offset;
            float weight = gap <= 0f ? 1f : zone.transitionDistance > 0f ? 1f - Mathf.SmoothStep(0f, 1f, gap * length / zone.transitionDistance) : 0f;
            Vector4 p = EvaluateProfile(zone, before ? 0f : Mathf.Clamp01(offset / span));
            heights += new Vector2(p.z, p.w) * weight;
        }
        return heights;
    }

    // Preserve the main road and curve only the outer extension (or outer half when narrowed).
    public Vector3 SurfacePoint(Vector3 center, Vector3 right, Vector2 widths, Vector2 heights, int column)
    {
        int n = Mathf.Clamp(bankSubdivisions, 2, 16);
        bool left = column <= n;
        float width = left ? widths.x : widths.y, height = left ? heights.x : heights.y;
        float inner = Mathf.Min(roadWidth * 0.5f, width * 0.9f);
        float t = left ? 1f - (float)column / n : (float)(column - n - 1) / n;
        float lateral = column <= n ? Mathf.Lerp(width, inner, 1f - t) : Mathf.Lerp(inner, width, t);
        return center + right * lateral * (left ? -1f : 1f) + Vector3.up * height * Mathf.SmoothStep(0f, 1f, t);
    }

    int RoadColumns => Mathf.Clamp(bankSubdivisions, 2, 16) * 2 + 2;

    Vector3[] RoadEdges(Mesh road)
    {
        Vector3[] all = road.vertices;
        int columns = RoadColumns, rings = all.Length / columns;
        Vector3[] edges = new Vector3[rings * 2];
        for (int i = 0; i < rings; i++) { edges[i * 2] = all[i * columns]; edges[i * 2 + 1] = all[i * columns + columns - 1]; }
        return edges;
    }

    [Header("Guardrails")]
    public bool generateGuardrails = true;
    public bool leftGuardrail = true, rightGuardrail = true;
    [Min(0.1f)] public float guardrailHeight = 1.5f;
    [Min(0.05f)] public float guardrailThickness = 0.25f;
    [Min(0f)] public float edgeOffset = 0.25f;
    public Material guardrailMaterial;
    public PhysicsMaterial guardrailPhysicsMaterial;
    public bool generateColliders = true, generatePosts = true;
    [Min(0.5f)] public float postSpacing = 5f;
    public enum RailVisualMode { Standard, RockLedge, Invisible }
    [Header("Rock Ledge Visuals")]
    public RailVisualMode railVisualMode = RailVisualMode.RockLedge;
    public Material rockMaterial;
    [Min(0.1f)] public float rockLedgeHeight = 2.5f;
    [Min(0.1f)] public float rockLedgeWidth = 3f;
    [Min(0f)] public float heightVariation = 0.75f;
    [Min(0f)] public float widthVariation = 0.5f;
    [Min(0.1f)] public float rockSegmentLength = 3f;
    [Range(1, 8)] public int rockLayers = 3;
    [Range(0f, 1f)] public float surfaceRoughness = 0.4f;
    [Min(0.1f)] public float rockTextureRepeatDistance = 4f;
    public int randomSeed = 1;

    [System.Serializable]
    public class RailOpening
    {
        [Range(0f, 1f)] public float start, end;
        public bool left = true, right = true;
    }
    public List<RailOpening> railOpenings = new List<RailOpening>();

    public Mesh BuildMesh(float spacing, bool collision, out int tightTurns)
    {
        tightTurns = 0;
        if (source == null || splineIndex >= source.Splines.Count || source.Splines[splineIndex].Count < 2)
            throw new System.InvalidOperationException("Assign a valid spline with at least two knots.");

        Spline spline = source.Splines[splineIndex];
        bool closed = spline.Closed;
        float length = source.CalculateLength(splineIndex);
        if (length < 0.01f) throw new System.InvalidOperationException("Spline has no usable length.");
        int samples = Mathf.Clamp(Mathf.CeilToInt(length / Mathf.Min(spacing, 0.5f)) * 2, 128, 100000);
        float[] distances = new float[samples + 1];
        Vector3 previous = source.EvaluatePosition(splineIndex, 0f);
        for (int i = 1; i <= samples; i++)
        {
            Vector3 position = source.EvaluatePosition(splineIndex, (float)i / samples);
            distances[i] = distances[i - 1] + Vector3.Distance(previous, position);
            previous = position;
        }
        length = distances[samples];
        int segments = Mathf.Clamp(Mathf.CeilToInt(length / Mathf.Max(0.1f, spacing)), closed ? 3 : 1, 50000);
        int rings = closed && collision ? segments : segments + 1;
        int columns = RoadColumns;
        Vector3[] vertices = new Vector3[rings * columns];
        Vector2[] uv = new Vector2[vertices.Length];
        int[] triangles = new int[segments * (columns - 1) * 6];
        int sample = 1;
        Vector3 lastCenter = Vector3.zero, lastRight = Vector3.zero;
        Vector3 firstCenter = Vector3.zero, firstRight = Vector3.zero;
        Vector2 lastWidths = Vector2.zero, firstWidths = Vector2.zero;
        for (int i = 0; i < rings; i++)
        {
            float distance = length * i / segments;
            while (sample < samples && distances[sample] < distance) sample++;
            float t = (sample - 1 + Mathf.InverseLerp(distances[sample - 1], distances[sample], distance)) / samples;
            if (closed && i == segments) t = 0f;
            Vector3 center = source.EvaluatePosition(splineIndex, t);
            Vector3 forward = source.EvaluateTangent(splineIndex, t);
            Vector3 up = useSplineBanking ? (Vector3)source.EvaluateUpVector(splineIndex, t) : Vector3.up;
            Vector3 right = Vector3.Cross(up, forward).normalized;
            if (right.sqrMagnitude < 0.001f) throw new System.InvalidOperationException("Invalid or vertical spline tangent. Adjust the spline knots.");
            Vector2 widths = GetHalfWidths(closed && i == segments ? 0f : distance / length, length);
            if (i == 0) { firstCenter = center; firstRight = right; firstWidths = widths; }
            else if (IsTight(lastCenter, lastRight, center, right, lastWidths, widths)) tightTurns++;
            Vector2 heights = GetEdgeElevations(closed && i == segments ? 0f : distance / length, length);
            for (int c = 0; c < columns; c++)
            {
                Vector3 point = SurfacePoint(center, right, widths, heights, c);
                vertices[i * columns + c] = transform.InverseTransformPoint(point);
                uv[i * columns + c] = new Vector2((Vector3.Dot(point - center, right) + widths.x) / (widths.x + widths.y), distance / textureRepeatDistance);
            }
            lastCenter = center;
            lastRight = right;
            lastWidths = widths;
        }
        if (closed && collision && IsTight(lastCenter, lastRight, firstCenter, firstRight, lastWidths, firstWidths)) tightTurns++;
        for (int i = 0; i < segments; i++)
        {
            for (int c = 0; c < columns - 1; c++)
            {
                int a = i * columns + c, b = ((i + 1) % rings) * columns + c, j = (i * (columns - 1) + c) * 6;
                triangles[j] = a; triangles[j + 1] = b; triangles[j + 2] = a + 1;
                triangles[j + 3] = a + 1; triangles[j + 4] = b; triangles[j + 5] = b + 1;
            }
        }
        Mesh mesh = new Mesh { name = collision ? "Track Collision" : "Track Visual", indexFormat = IndexFormat.UInt32 };
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.uv = uv;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    public bool RailOpen(float t, bool left)
    {
        foreach (RailOpening opening in railOpenings)
            if (opening != null && (left ? opening.left : opening.right) && (opening.start <= opening.end ? t >= opening.start && t <= opening.end : t >= opening.start || t <= opening.end)) return true;
        return false;
    }

    public Mesh BuildRail(Mesh road, bool left, bool posts)
    {
        Vector3[] edges = RoadEdges(road);
        int rings = edges.Length / 2;
        int segments = road.triangles.Length / (6 * (RoadColumns - 1));
        List<Vector3> vertices = new List<Vector3>();
        List<int> triangles = new List<int>();
        float distance = 0f, nextPost = 0f;
        for (int i = 0; i < segments; i++)
        {
            int j = (i + 1) % rings;
            Vector3 a = RailCenter(edges, i, left), b = RailCenter(edges, j, left);
            float length = Vector3.Distance(a, b);
            bool open = RailOpen((float)(i + 0.5f) / segments, left);
            if (!posts && !open)
            {
                AddRailRing(vertices, edges, i, left, guardrailThickness);
                AddRailRing(vertices, edges, j, left, guardrailThickness);
                AddBoxTriangles(triangles, vertices.Count - 8);
            }
            if (posts && length > 0.001f)
            {
                while (nextPost < distance + length)
                {
                    float t = (nextPost - distance) / length;
                    if (!RailOpen((i + t) / segments, left))
                    {
                        Vector3 center = Vector3.Lerp(a, b, t);
                        Vector3 forward = (b - a).normalized;
                        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
                        float half = guardrailThickness;
                        AddRing(vertices, center - forward * half, right, half, guardrailHeight * 1.1f);
                        AddRing(vertices, center + forward * half, right, half, guardrailHeight * 1.1f);
                        AddBoxTriangles(triangles, vertices.Count - 8);
                    }
                    nextPost += Mathf.Max(0.5f, postSpacing);
                }
            }
            distance += length;
        }
        Mesh mesh = new Mesh { name = posts ? "Rail Posts" : "Guardrail", indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    public Mesh BuildRockLedge(Mesh road, bool left)
    {
        Vector3[] edges = RoadEdges(road);
        int segments = road.triangles.Length / (6 * (RoadColumns - 1)), layers = Mathf.Clamp(rockLayers, 1, 8);
        int profile = layers * 2 + 2;
        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<int> triangles = new List<int>();
        float[] distances = new float[segments + 1];
        for (int i = 1; i <= segments; i++)
            distances[i] = distances[i - 1] + Vector3.Distance(RailCenter(edges, i - 1, left), RailCenter(edges, i, left));
        bool closed = source.Splines[splineIndex].Closed;
        bool[] open = new bool[segments];
        for (int i = 0; i < segments; i++) open[i] = RailOpen((i + 0.5f) / segments, left);

        // Reuse cross sections between adjacent segments; duplicate only the UV seam.
        for (int i = 0; i <= segments; i++)
        {
            int ring = closed && i == segments ? 0 : i;
            Vector3 center = RailCenter(edges, ring, left);
            Vector3 outward = Vector3.ProjectOnPlane(transform.TransformPoint(edges[ring * 2 + 1]) - transform.TransformPoint(edges[ring * 2]), Vector3.up).normalized * (left ? -1f : 1f);
            float d = distances[ring], total = distances[segments];
            float height = Mathf.Max(guardrailHeight, rockLedgeHeight + heightVariation * RockNoise(d, total, closed, left, 0));
            float width = Mathf.Max(guardrailThickness, rockLedgeWidth + widthVariation * RockNoise(d, total, closed, left, 1));
            for (int j = 0; j < profile; j++)
            {
                bool outer = j > 0 && j <= layers + 1;
                float level = outer ? (float)(j - 1) / layers : j == 0 ? 0f : (float)(profile - j) / layers;
                float rough = RockNoise(d, total, closed, left, j + 2) * surfaceRoughness;
                float offset = outer ? Mathf.Max(guardrailThickness, width * (1f - 0.25f * level) + rough) : Mathf.Clamp(rough, -guardrailThickness * 0.5f, guardrailThickness * 0.5f);
                float y = level == 0f ? -0.15f : Mathf.Max(0.05f, height * level + Mathf.Clamp(rough, -height / (layers * 3f), height / (layers * 3f)) * Mathf.Sin(level * Mathf.PI));
                vertices.Add(transform.InverseTransformPoint(center + outward * offset + Vector3.up * y));
                uv.Add(new Vector2((outer ? width + y : y) / rockTextureRepeatDistance, distances[i] / rockTextureRepeatDistance));
            }
        }
        for (int i = 0; i < segments; i++)
        {
            if (open[i]) continue;
            int a = i * profile, b = a + profile;
            for (int j = 0; j < profile; j++)
            {
                int k = (j + 1) % profile;
                AddRockTriangle(triangles, a + j, a + k, b + j, left);
                AddRockTriangle(triangles, a + k, b + k, b + j, left);
            }
            if (i == 0 ? !closed || open[segments - 1] : open[i - 1]) AddRockCap(vertices, uv, triangles, a, profile, layers, left);
            if (i == segments - 1 ? !closed || open[0] : open[i + 1]) AddRockCap(vertices, uv, triangles, b, profile, layers, !left);
        }
        Mesh mesh = new Mesh { name = "Rock Ledge", indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    float RockNoise(float distance, float total, bool closed, bool left, int channel)
    {
        float x = distance / Mathf.Max(0.1f, rockSegmentLength);
        float seed = (randomSeed % 100000) * 0.137f + channel * 19.31f + (left ? 47.3f : 0f);
        float value = Mathf.PerlinNoise(x, seed);
        if (closed && total > 0f) value = Mathf.Lerp(value, Mathf.PerlinNoise(x - total / Mathf.Max(0.1f, rockSegmentLength), seed), Mathf.SmoothStep(0f, 1f, distance / total));
        return value * 2f - 1f;
    }

    void AddRockTriangle(List<int> triangles, int a, int b, int c, bool reverse)
    {
        triangles.Add(a);
        triangles.Add(reverse ? c : b);
        triangles.Add(reverse ? b : c);
    }

    void AddRockCap(List<Vector3> vertices, List<Vector2> uv, List<int> triangles, int start, int profile, int layers, bool reverse)
    {
        int cap = vertices.Count;
        for (int j = 0; j < profile; j++)
        {
            vertices.Add(vertices[start + j]);
            uv.Add(uv[start + j]);
        }
        for (int j = 0; j < layers; j++)
        {
            int inner = j == 0 ? 0 : profile - j;
            int nextInner = profile - j - 1;
            AddRockTriangle(triangles, cap + inner, cap + nextInner, cap + j + 1, reverse);
            AddRockTriangle(triangles, cap + nextInner, cap + j + 2, cap + j + 1, reverse);
        }
    }

    Vector3 RailCenter(Vector3[] edges, int i, bool left)
    {
        Vector3 a = transform.TransformPoint(edges[i * 2]), b = transform.TransformPoint(edges[i * 2 + 1]);
        return (left ? a : b) + Vector3.ProjectOnPlane(b - a, Vector3.up).normalized * (left ? edgeOffset : -edgeOffset);
    }

    void AddRailRing(List<Vector3> vertices, Vector3[] edges, int i, bool left, float thickness)
    {
        Vector3 right = Vector3.ProjectOnPlane(transform.TransformPoint(edges[i * 2 + 1]) - transform.TransformPoint(edges[i * 2]), Vector3.up).normalized;
        AddRing(vertices, RailCenter(edges, i, left), right, thickness * 0.5f, guardrailHeight);
    }

    void AddRing(List<Vector3> vertices, Vector3 center, Vector3 right, float half, float height)
    {
        Vector3 a = center - right * half - Vector3.up * 0.1f, b = center + right * half - Vector3.up * 0.1f;
        vertices.Add(transform.InverseTransformPoint(a));
        vertices.Add(transform.InverseTransformPoint(b));
        vertices.Add(transform.InverseTransformPoint(b + Vector3.up * (height + 0.1f)));
        vertices.Add(transform.InverseTransformPoint(a + Vector3.up * (height + 0.1f)));
    }

    void AddBoxTriangles(List<int> triangles, int start)
    {
        int[] faces = { 0, 1, 4, 1, 5, 4, 1, 2, 5, 2, 6, 5, 2, 3, 6, 3, 7, 6, 3, 0, 7, 0, 4, 7, 0, 3, 1, 1, 3, 2, 4, 5, 7, 5, 6, 7 };
        foreach (int index in faces) triangles.Add(start + index);
    }

    bool IsTight(Vector3 a, Vector3 rightA, Vector3 b, Vector3 rightB, Vector2 widthsA, Vector2 widthsB)
    {
        float angle = Vector3.Angle(rightA, rightB) * Mathf.Deg2Rad;
        return angle > 0.0001f && Vector3.Distance(a, b) / angle <= Mathf.Max(Mathf.Max(widthsA.x, widthsA.y), Mathf.Max(widthsB.x, widthsB.y));
    }
}
