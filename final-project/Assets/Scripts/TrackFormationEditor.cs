using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[CustomEditor(typeof(TrackFormation))]
public class TrackFormationEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var formation = (TrackFormation)target;
        EditorGUILayout.HelpBox("Overrides use zero-based indices. Grid uses rows and columns; Corridor uses Object Count per side; Diamond Size is the number of steps from center to tip. Center Prefab replaces the diamond center. Overrides take priority over the weighted pool. Generate replaces only the generated group. Yellow preview markers indicate missing ground.", MessageType.Info);
        if (formation.snapToGround && formation.groundLayer.value == 0) EditorGUILayout.HelpBox("Select a ground layer or disable Snap To Ground.", MessageType.Warning);
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorUtility.IsPersistent(formation)))
        {
            if (formation.randomizePrefabs && GUILayout.Button("Randomize Seed"))
            {
                Undo.RecordObject(formation, "Randomize Formation Seed");
                formation.randomSeed = System.Guid.NewGuid().GetHashCode();
                PrefabUtility.RecordPrefabInstancePropertyModifications(formation);
                EditorUtility.SetDirty(formation);
                EditorSceneManager.MarkSceneDirty(formation.gameObject.scene);
                SceneView.RepaintAll();
            }
            if (GUILayout.Button("Generate Formation")) Generate(formation);
            if (GUILayout.Button("Clear Formation"))
            {
                Undo.IncrementCurrentGroup();
                int group = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName("Clear Formation");
                Clear(formation);
                Undo.CollapseUndoOperations(group);
                EditorSceneManager.MarkSceneDirty(formation.gameObject.scene);
            }
        }
    }

    private static void Generate(TrackFormation formation)
    {
        Physics.SyncTransforms();
        var placements = formation.GetPlacements();
        if (placements.Count == 0) { Debug.LogWarning("Formation has no positions.", formation); return; }
        foreach (var p in placements)
        {
            if (p.prefab == null || !PrefabUtility.IsPartOfPrefabAsset(p.prefab))
            { Debug.LogWarning("Assign prefab assets from the Project window for every placement.", formation); return; }
        }
        if (formation.GeneratedRoot != null && !EditorUtility.DisplayDialog("Regenerate formation?", "Existing generated objects and manual edits inside the generated group will be replaced.", "Generate", "Cancel")) return;
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Generate Formation");
        Clear(formation);
        var root = new GameObject("Generated Formation");
        Undo.RegisterCreatedObjectUndo(root, "Create Formation Group");
        Undo.SetTransformParent(root.transform, formation.transform, "Parent Formation Group");
        root.transform.localPosition = Vector3.zero;
        root.transform.localRotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;
        Undo.RecordObject(formation, "Assign Formation Group");
        formation.GeneratedRoot = root.transform;
        int missingGround = 0;
        for (int i = 0; i < placements.Count; i++)
        {
            var p = placements[i];
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(p.prefab, root.transform);
            Undo.RegisterCreatedObjectUndo(instance, "Place Prefab");
            Undo.RecordObject(instance.transform, "Position Prefab");
            instance.transform.SetPositionAndRotation(p.position, p.rotation);
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
            if (formation.lockEnemyMovement)
                foreach (var enemy in instance.GetComponentsInChildren<RaceEnemy>(true))
                {
                    Undo.RecordObject(enemy, "Lock Enemy Movement");
                    enemy.movementMode = RaceEnemy.MovementMode.Stationary;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(enemy);
                }
            if (!p.groundFound) missingGround++;
        }
        PrefabUtility.RecordPrefabInstancePropertyModifications(formation);
        EditorUtility.SetDirty(formation);
        EditorSceneManager.MarkSceneDirty(formation.gameObject.scene);
        Undo.CollapseUndoOperations(group);
        if (missingGround > 0) Debug.LogWarning($"{missingGround} placements missed the ground and used their original height.", formation);
    }

    private static void Clear(TrackFormation formation)
    {
        Undo.RecordObject(formation, "Clear Formation Reference");
        if (formation.GeneratedRoot != null && formation.GeneratedRoot.parent == formation.transform)
            Undo.DestroyObjectImmediate(formation.GeneratedRoot.gameObject);
        formation.GeneratedRoot = null;
        PrefabUtility.RecordPrefabInstancePropertyModifications(formation);
        EditorUtility.SetDirty(formation);
    }

    private void OnSceneGUI()
    {
        var formation = (TrackFormation)target;
        if (!formation.showPreview || EditorApplication.isPlaying) return;
        var placements = formation.GetPlacements();
        for (int i = 0; i < placements.Count; i++)
        {
            var p = placements[i];
            Handles.color = !p.groundFound ? Color.yellow : p.prefab == null ? Color.red : Color.cyan;
            float size = HandleUtility.GetHandleSize(p.position) * .09f;
            Handles.SphereHandleCap(0, p.position, Quaternion.identity, size, EventType.Repaint);
            if (placements.Count <= 100) Handles.Label(p.position + Vector3.up * size, $"{i}: {(p.prefab != null ? p.prefab.name : "Missing prefab")}");
            if (formation.facePathDirection) Handles.DrawLine(p.position, p.position + p.rotation * Vector3.forward * size * 3);
        }
    }
}
