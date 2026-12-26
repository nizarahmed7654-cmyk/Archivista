#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;

public class LightNormalizer : EditorWindow
{
    private GameObject _prefab;
    private float      _targetHeight = 1.5f;   // default floor lamp height in metres

    [MenuItem("Archivista/Normalize Light Model")]
    public static void ShowWindow()
        => GetWindow<LightNormalizer>("Light Normalizer");

    void OnGUI()
    {
        GUILayout.Label("Light Model Normalizer", EditorStyles.boldLabel);
        EditorGUILayout.Space();

        _prefab       = (GameObject)EditorGUILayout.ObjectField("Light Prefab", _prefab, typeof(GameObject), false);
        _targetHeight = EditorGUILayout.FloatField("Target height (m)", _targetHeight);

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox(
            "Typical sizes:\n" +
            "  Floor lamp:    1.5 m\n" +
            "  Table lamp:    0.5 m\n" +
            "  Wall sconce:   0.3 m\n" +
            "  Ceiling light: 0.2 m",
            MessageType.None);
        EditorGUILayout.Space();

        if (_prefab == null)
        {
            EditorGUILayout.HelpBox("Drag a light prefab above.", MessageType.Info);
            return;
        }

        if (GUILayout.Button("Normalize Scale", GUILayout.Height(36)))
            Normalize();
    }

    void Normalize()
    {
        string assetPath = AssetDatabase.GetAssetPath(_prefab);
        if (string.IsNullOrEmpty(assetPath))
        {
            EditorUtility.DisplayDialog("Error", "Prefab not found in project assets.", "OK");
            return;
        }

        // Measure bounds on a temp instance (ignores Light components — mesh only)
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(_prefab);
        instance.hideFlags  = HideFlags.HideAndDontSave;

        try
        {
            Bounds b = GetMeshBounds(instance);

            if (b.size == Vector3.zero)
            {
                EditorUtility.DisplayDialog("Error", "No renderers found on prefab.", "OK");
                return;
            }

            float currentHeight = b.size.y;
            if (currentHeight < 0.0001f)
            {
                EditorUtility.DisplayDialog("Error", "Model height is zero — cannot scale.", "OK");
                return;
            }

            float factor = _targetHeight / currentHeight;

            // Bake into prefab
            using (var scope = new PrefabUtility.EditPrefabContentsScope(assetPath))
            {
                Transform root   = scope.prefabContentsRoot.transform;
                float cur = root.localScale.x; float abs = cur * factor; root.localScale = new Vector3(abs, abs, abs);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string msg = $"Done!\n\nScale factor applied: ×{factor:F4}\n" +
                         $"Model height: {currentHeight:F3} → {_targetHeight} m";
            Debug.Log("[LightNormalizer] " + msg);
            EditorUtility.DisplayDialog("Light Normalizer", msg, "OK");
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    static Bounds GetMeshBounds(GameObject root)
    {
        Bounds b = new Bounds(); bool has = false;
        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            // Skip extremely large helper meshes
            if (r.bounds.size.magnitude > 50f) continue;
            if (!has) { b = r.bounds; has = true; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }
}
#endif