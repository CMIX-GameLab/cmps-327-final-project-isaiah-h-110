using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System;

[CustomEditor(typeof(SplineTrackBuilder))]
public class SplineTrackBuilderEditor : Editor
{
    const string Folder = "Assets/GeneratedTrackMeshes";
    const string Group = "Generated Track";

    bool showWidthPreview = true;
    int selectedZone, placement;
    float placementStart;
    bool showDistances = true, focusZone;
    float markerSpacing = 100f;

    void Changed(SplineTrackBuilder builder)
    {
        PrefabUtility.RecordPrefabInstancePropertyModifications(builder);
        EditorUtility.SetDirty(builder);
        EditorSceneManager.MarkSceneDirty(builder.gameObject.scene);
        Repaint(); SceneView.RepaintAll();
    }

    float ProjectFraction(Vector3 point, Vector3[] centers, float[] distances, float length)
    {
        float best = float.PositiveInfinity, fraction = 0f;
        for (int i = 1; i < centers.Length; i++)
        {
            Vector3 d = centers[i] - centers[i - 1];
            float t = Mathf.Clamp01(Vector3.Dot(point - centers[i - 1], d) / Mathf.Max(0.000001f, d.sqrMagnitude));
            float error = (point - Vector3.Lerp(centers[i - 1], centers[i], t)).sqrMagnitude;
            if (error < best) { best = error; fraction = Mathf.Lerp(distances[i - 1], distances[i], t) / length; }
        }
        return fraction;
    }

    float DragMarker(SplineTrackBuilder builder, float fraction, Vector3[] centers, float[] distances, float length, string label)
    {
        Vector3 p = centers[NearestSample(distances, fraction * length)];
        Handles.color = Color.yellow;
        EditorGUI.BeginChangeCheck();
        Vector3 moved = Handles.FreeMoveHandle(p, HandleUtility.GetHandleSize(p) * 0.15f, Vector3.zero, Handles.SphereHandleCap);
        if (!EditorGUI.EndChangeCheck()) return fraction;
        Undo.RecordObject(builder, label);
        return ProjectFraction(moved, centers, distances, length);
    }


    void OnSceneGUI()
    {
        SplineTrackBuilder builder = (SplineTrackBuilder)target;
        if (!showWidthPreview || !builder.enableWidthZones || builder.source == null || builder.splineIndex < 0 || builder.splineIndex >= builder.source.Splines.Count || builder.source.Splines[builder.splineIndex].Count < 2) return;
        // Sample world distance, matching the generator's distance-based zone coordinates.
        float length = builder.source.CalculateLength(builder.splineIndex);
        if (length < 0.01f) return;
        int count = Mathf.Clamp(Mathf.CeilToInt(length / 2f), 128, 10000);
        Vector3[] centers = new Vector3[count + 1], rights = new Vector3[count + 1];
        float[] distances = new float[count + 1];
        for (int i = 0; i <= count; i++)
        {
            float t = (float)i / count;
            centers[i] = builder.source.EvaluatePosition(builder.splineIndex, t);
            Vector3 up = builder.useSplineBanking ? (Vector3)builder.source.EvaluateUpVector(builder.splineIndex, t) : Vector3.up;
            rights[i] = Vector3.Cross(up, (Vector3)builder.source.EvaluateTangent(builder.splineIndex, t)).normalized;
            if (i > 0) distances[i] = distances[i - 1] + Vector3.Distance(centers[i - 1], centers[i]);
        }
        length = distances[count];
        if (length < 0.01f) return;
        Event ev = Event.current;
        if (placement != 0 && !EditorApplication.isPlayingOrWillChangePlaymode)
        {
            if (ev.type == EventType.Layout) HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
            if (ev.type == EventType.KeyDown && ev.keyCode == KeyCode.Escape) { placement = 0; ev.Use(); Repaint(); }
            if (ev.type == EventType.MouseDown && ev.button == 0 && !ev.alt)
            {
                int nearest = 0; float best = float.PositiveInfinity;
                for (int i = 0; i <= count; i++)
                {
                    float error = (HandleUtility.WorldToGUIPoint(centers[i]) - ev.mousePosition).sqrMagnitude;
                    if (error < best) { best = error; nearest = i; }
                }
                float fraction = distances[nearest] / length;
                if (placement == 1) { placementStart = fraction; placement = 2; }
                else
                {
                    Undo.RecordObject(builder, "Place Width Zone");
                    bool closed = builder.source.Splines[builder.splineIndex].Closed;
                    builder.widthZones.Add(new SplineTrackBuilder.WidthZone { name = "Width Zone " + (builder.widthZones.Count + 1), start = closed ? placementStart : Mathf.Min(placementStart, fraction), end = closed ? fraction : Mathf.Max(placementStart, fraction) });
                    selectedZone = builder.widthZones.Count - 1; placement = 0; Changed(builder);
                }
                ev.Use(); Repaint();
            }
            Handles.BeginGUI(); GUILayout.BeginArea(new Rect(12, 12, 320, 45), EditorStyles.helpBox); GUILayout.Label(placement == 1 ? "Click track START (Esc cancels)" : "Click track END (Esc cancels)"); GUILayout.EndArea(); Handles.EndGUI();
        }
        if (showDistances)
        {
            Handles.color = Color.white;
            for (float d = 0f; d < length; d += Mathf.Max(10f, markerSpacing)) Handles.Label(centers[NearestSample(distances, d)] + Vector3.up, $"{d:F0} m / {d / length:F3}");
        }
        Vector3 previousLeft = Vector3.zero, previousRight = Vector3.zero;
        for (int i = 0; i <= count; i++)
        {
            Vector2 widths = builder.GetHalfWidths(distances[i] / length, length);
            Vector2 heights = builder.GetEdgeElevations(distances[i] / length, length);
            Vector3 left = centers[i] - rights[i] * widths.x + Vector3.up * (heights.x + 0.15f), right = centers[i] + rights[i] * widths.y + Vector3.up * (heights.y + 0.15f);
            Handles.color = Mathf.Abs(widths.x - builder.roadWidth * 0.5f) + Mathf.Abs(widths.y - builder.roadWidth * 0.5f) > 0.01f ? Color.cyan : Color.gray;
            if (i > 0) { Handles.DrawLine(previousLeft, left); Handles.DrawLine(previousRight, right); }
            previousLeft = left; previousRight = right;
        }
        for (int i = 0; i < builder.widthZones.Count; i++)
        {
            SplineTrackBuilder.WidthZone zone = builder.widthZones[i];
            if (zone == null) continue;
            int a = NearestSample(distances, zone.start * length), b = NearestSample(distances, zone.end * length);
            Handles.color = Color.yellow;
            DrawBoundary(builder, centers[a], rights[a], zone.start, length, zone.name + " Start");
            DrawBoundary(builder, centers[b], rights[b], zone.end, length, zone.name + " End");
            if (i != selectedZone || EditorApplication.isPlayingOrWillChangePlaymode) continue;
            if (placement != 0) continue;
            float start = DragMarker(builder, zone.start, centers, distances, length, "Move Zone Start");
            float end = DragMarker(builder, zone.end, centers, distances, length, "Move Zone End");
            if (start != zone.start || end != zone.end) { zone.start = start; zone.end = end; Changed(builder); }
            float span = zone.end - zone.start;
            if (span < 0f && builder.source.Splines[builder.splineIndex].Closed) span += 1f;
            if (span <= 0f) continue;
            float middle = zone.start + span * 0.5f;
            if (middle > 1f) middle -= 1f;
            int m = NearestSample(distances, middle * length);
            if (focusZone) { focusZone = false; SceneView.lastActiveSceneView?.Frame(new Bounds(centers[m], Vector3.one * Mathf.Max(builder.roadWidth * 2f, span * length)), false); }
            if (zone.advancedProfile)
            {
                foreach (SplineTrackBuilder.ProfilePoint point in zone.profile)
                {
                    if (point == null) continue;
                    float f = zone.start + span * point.position;
                    if (f > 1f) f -= 1f;
                    int k = NearestSample(distances, f * length);
                    Vector2 w = builder.GetHalfWidths(f, length), h = builder.GetEdgeElevations(f, length);
                    EditProfilePoint(builder, point, centers[k] - rights[k] * w.x + Vector3.up * h.x, -rights[k], true);
                    EditProfilePoint(builder, point, centers[k] + rights[k] * w.y + Vector3.up * h.y, rights[k], false);
                }
                continue;
            }
            Vector2 widths = builder.GetHalfWidths(middle, length);
            if (rights[m].sqrMagnitude < 0.001f) continue;
            EditWidth(builder, zone, centers[m], -rights[m], widths.x, true);
            EditWidth(builder, zone, centers[m], rights[m], widths.y, false);
        }
    }

    void EditProfilePoint(SplineTrackBuilder builder, SplineTrackBuilder.ProfilePoint point, Vector3 position, Vector3 direction, bool left)
    {
        Handles.color = left ? Color.green : Color.magenta;
        float size = HandleUtility.GetHandleSize(position) * 0.18f;
        EditorGUI.BeginChangeCheck();
        Vector3 moved = Handles.Slider(position, direction, size, Handles.ArrowHandleCap, 0.5f);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(builder, "Edit Profile Width");
            float delta = Vector3.Dot(moved - position, direction);
            if (left) point.leftExpansion += delta; else point.rightExpansion += delta;
            Changed(builder);
        }
        Handles.color = Color.cyan;
        EditorGUI.BeginChangeCheck();
        moved = Handles.Slider(position, Vector3.up, size, Handles.ArrowHandleCap, 0.25f);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(builder, "Edit Profile Elevation");
            if (left) point.leftElevation += moved.y - position.y; else point.rightElevation += moved.y - position.y;
            Changed(builder);
        }
        Handles.Label(position + Vector3.up * size, $"{point.position:F2}");
    }

    int NearestSample(float[] distances, float distance)
    {
        int i = Array.BinarySearch(distances, distance);
        return i >= 0 ? i : Mathf.Clamp(~i, 0, distances.Length - 1);
    }

    void DrawBoundary(SplineTrackBuilder builder, Vector3 center, Vector3 right, float fraction, float length, string label)
    {
        Vector2 widths = builder.GetHalfWidths(fraction, length);
        Handles.DrawLine(center - right * widths.x, center + right * widths.y);
        Handles.Label(center + Vector3.up * 2f, label);
    }

    void EditWidth(SplineTrackBuilder builder, SplineTrackBuilder.WidthZone zone, Vector3 center, Vector3 direction, float width, bool left)
    {
        Vector3 position = center + direction * width + Vector3.up * 0.5f;
        Handles.color = left ? Color.green : Color.magenta;
        EditorGUI.BeginChangeCheck();
        Vector3 moved = Handles.Slider(position, direction, HandleUtility.GetHandleSize(position) * 0.2f, Handles.ArrowHandleCap, 0.5f);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(builder, "Edit Track Width Zone");
            float delta = Vector3.Dot(moved - position, direction);
            if (left) zone.leftExpansion += Mathf.Max(0.5f - width, delta);
            else zone.rightExpansion += Mathf.Max(0.5f - width, delta);
            PrefabUtility.RecordPrefabInstancePropertyModifications(builder);
            EditorUtility.SetDirty(builder);
            EditorSceneManager.MarkSceneDirty(builder.gameObject.scene);
            Repaint();
        }
    }

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        SplineTrackBuilder builder = (SplineTrackBuilder)target;
        showWidthPreview = EditorGUILayout.Toggle("Show Width Preview", showWidthPreview);
        if (builder.widthZones.Count > 0)
        {
            string[] names = builder.widthZones.ConvertAll(zone => zone == null ? "Empty Zone" : zone.name).ToArray();
            selectedZone = EditorGUILayout.Popup("Scene Width Handles", Mathf.Clamp(selectedZone, 0, names.Length - 1), names);
        }
        showDistances = EditorGUILayout.Toggle("Show Distance Markers", showDistances);
        markerSpacing = Mathf.Max(10f, EditorGUILayout.FloatField("Marker Spacing", markerSpacing));
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if (GUILayout.Button(placement == 0 ? "Place Zone in Scene" : "Cancel Placement")) { placement = placement == 0 ? 1 : 0; showWidthPreview = true; SceneView.RepaintAll(); }
            if (builder.widthZones.Count > 0 && GUILayout.Button("Focus Selected Zone")) { focusZone = true; SceneView.RepaintAll(); }
        }
        if (GUI.changed) SceneView.RepaintAll();
        EditorGUILayout.HelpBox("Cyan = modified width; gray = baseline; yellow = zone boundaries. Green/magenta arrows edit the selected zone. Regenerate to apply. Overlapping zones add together.", MessageType.Info);
        EditorGUILayout.HelpBox("Generate after editing the spline. Disable any previous road collider before testing. Generated meshes are saved as project assets.", MessageType.Info);
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if (GUILayout.Button("Generate Track")) Generate(builder);
            if (GUILayout.Button("Clear Track") && EditorUtility.DisplayDialog("Clear Track", "Remove generated track objects? Mesh assets are retained for Undo and safety.", "Clear", "Cancel")) Clear(builder);
        }
    }

    void Generate(SplineTrackBuilder builder)
    {
        Mesh visual = null, collision = null;
        try
        {
            visual = builder.BuildMesh(builder.visualSpacing, false, out int visualWarnings);
            collision = builder.BuildMesh(builder.collisionSpacing, true, out int collisionWarnings);
            if (visualWarnings + collisionWarnings > 0 && !EditorUtility.DisplayDialog("Tight turns detected", "Some turns may fold the road edges at their local width. Reduce the width or expansion, or broaden the turns. Generate anyway?", "Generate", "Cancel"))
            {
                DestroyImmediate(visual);
                DestroyImmediate(collision);
                return;
            }
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "GeneratedTrackMeshes");
            AssetDatabase.CreateAsset(visual, AssetDatabase.GenerateUniqueAssetPath(Folder + "/TrackVisual.asset"));
            AssetDatabase.CreateAsset(collision, AssetDatabase.GenerateUniqueAssetPath(Folder + "/TrackCollision.asset"));
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Generate Track");
            Clear(builder);
            GameObject root = CreateChild(Group, builder.transform);
            GameObject road = CreateChild("Visual Road", root.transform);
            road.AddComponent<MeshFilter>().sharedMesh = visual;
            road.AddComponent<MeshRenderer>().sharedMaterial = builder.roadMaterial;
            GameObject surface = CreateChild("Collision Road", root.transform);
            MeshCollider collider = surface.AddComponent<MeshCollider>();
            collider.sharedMesh = collision;
            collider.sharedMaterial = builder.physicsMaterial;
            int ground = LayerMask.NameToLayer("Ground");
            if (ground >= 0) surface.layer = ground;
            else Debug.LogWarning("Ground layer missing. Assign the collision road layer manually.", surface);
            if (builder.generateGuardrails) GenerateRails(builder, root.transform, visual, collision);
            Undo.CollapseUndoOperations(undo);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(builder.gameObject.scene);
        }
        catch (Exception e)
        {
            if (visual != null && !AssetDatabase.Contains(visual)) DestroyImmediate(visual);
            if (collision != null && !AssetDatabase.Contains(collision)) DestroyImmediate(collision);
            Debug.LogError(e.Message, builder);
        }
    }

    void GenerateRails(SplineTrackBuilder builder, Transform parent, Mesh visual, Mesh collision)
    {
        GameObject root = CreateChild("Guardrails", parent);
        int layer = LayerMask.NameToLayer("Guardrail");
        if (layer < 0) Debug.LogWarning("Create a Guardrail layer and regenerate. Rails use Default until then.", root);
        else root.layer = layer;
        foreach (bool left in new[] { true, false })
        {
            if (left ? !builder.leftGuardrail : !builder.rightGuardrail) continue;
            string side = left ? "Left" : "Right";
            GameObject rail = CreateChild(side + " Rail", root.transform);
            bool rock = builder.railVisualMode == SplineTrackBuilder.RailVisualMode.RockLedge;
            if (builder.railVisualMode != SplineTrackBuilder.RailVisualMode.Invisible)
            {
                rail.AddComponent<MeshFilter>().sharedMesh = SaveRailMesh(rock ? builder.BuildRockLedge(visual, left) : builder.BuildRail(visual, left, false), side + (rock ? "RockLedge" : "Rail"));
                rail.AddComponent<MeshRenderer>().sharedMaterial = rock && builder.rockMaterial != null ? builder.rockMaterial : builder.guardrailMaterial;
            }
            if (builder.generateColliders)
            {
                Mesh physical = SaveRailMesh(builder.BuildRail(collision, left, false), side + "RailCollision");
                if (physical.vertexCount > 0)
                {
                    MeshCollider collider = rail.AddComponent<MeshCollider>();
                    collider.sharedMesh = physical;
                    collider.sharedMaterial = builder.guardrailPhysicsMaterial;
                }
            }
            if (builder.generatePosts && builder.railVisualMode == SplineTrackBuilder.RailVisualMode.Standard)
            {
                GameObject posts = CreateChild(side + " Posts", root.transform);
                posts.AddComponent<MeshFilter>().sharedMesh = SaveRailMesh(builder.BuildRail(visual, left, true), side + "Posts");
                posts.AddComponent<MeshRenderer>().sharedMaterial = builder.guardrailMaterial;
            }
        }
    }

    Mesh SaveRailMesh(Mesh mesh, string name)
    {
        AssetDatabase.CreateAsset(mesh, AssetDatabase.GenerateUniqueAssetPath(Folder + "/" + name + ".asset"));
        return mesh;
    }

    GameObject CreateChild(string name, Transform parent)
    {
        GameObject child = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(child, "Create Track Object");
        child.transform.SetParent(parent, false);
        child.layer = parent.gameObject.layer;
        return child;
    }

    void Clear(SplineTrackBuilder builder)
    {
        Transform root = builder.transform.Find(Group);
        if (root != null) Undo.DestroyObjectImmediate(root.gameObject);
        EditorSceneManager.MarkSceneDirty(builder.gameObject.scene);
    }
}
