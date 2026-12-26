#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using System.Linq;

public class FurnitureNormalizer : EditorWindow
{
    private GameObject _prefab;
    private float      _targetMetres = 2.0f;   // longest side target in Unity metres

    [MenuItem("Archivista/Normalize Furniture Model")]
    public static void ShowWindow()
        => GetWindow<FurnitureNormalizer>("Furniture Normalizer");

    void OnGUI()
    {
        GUILayout.Label("Furniture Model Normalizer", EditorStyles.boldLabel);
        EditorGUILayout.Space();

        _prefab       = (GameObject)EditorGUILayout.ObjectField("Furniture Prefab", _prefab, typeof(GameObject), false);
        _targetMetres = EditorGUILayout.FloatField("Target size — longest side (m)", _targetMetres);

        EditorGUILayout.Space();

        if (_prefab == null)
        {
            EditorGUILayout.HelpBox("Drag a furniture prefab above, then click Normalize.", MessageType.Info);
            return;
        }

        if (GUILayout.Button("Normalize", GUILayout.Height(36)))
            Normalize();

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox(
            "Fixes:\n" +
            "  • -90° X rotation (Blender Z-up FBX export)\n" +
            "  • Enormous or microscopic scale (baked to longest side = target)\n" +
            "  • Grounds model so base sits at Y = 0\n\n" +
            "Skips helper/invisible meshes that inflate bounds.\n" +
            "Bakes result directly into the prefab.",
            MessageType.None);
    }

    // ── Normalize ─────────────────────────────────────────────────────

    void Normalize()
    {
        string assetPath = AssetDatabase.GetAssetPath(_prefab);
        if (string.IsNullOrEmpty(assetPath))
        {
            EditorUtility.DisplayDialog("Error", "Prefab not found in project assets.", "OK");
            return;
        }

        // Spawn a temp copy to take measurements
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(_prefab);
        instance.hideFlags  = HideFlags.HideAndDontSave;

        try
        {
            // ── 1. Fix rotation ────────────────────────────────────────
            // eulerAngles returns 0-360, so -90° X is stored as 270°
            float xEuler = instance.transform.eulerAngles.x;
            bool  badX   = Mathf.Abs(Mathf.DeltaAngle(xEuler, 270f)) < 5f   // -90 stored as 270
                        || Mathf.Abs(Mathf.DeltaAngle(xEuler,  90f)) < 5f;

            if (badX)
            {
                instance.transform.rotation =
                    Quaternion.Euler(90f, 0f, 0f) * instance.transform.rotation;
                Debug.Log($"[FurnitureNormalizer] Fixed X rotation ({xEuler:F1}°).");
            }
            else
            {
                // Also catch models lying flat without obvious rotation value
                Bounds quick = GetFilteredBounds(instance);
                if (quick.size != Vector3.zero)
                {
                    float hy = quick.size.y;
                    float hz = Mathf.Max(quick.size.x, quick.size.z);
                    if (hz > 0f && hy / hz < 0.15f)
                    {
                        instance.transform.rotation =
                            Quaternion.Euler(90f, 0f, 0f) * instance.transform.rotation;
                        Debug.Log($"[FurnitureNormalizer] Corrected flat-lying model (Y/Hz={hy/hz:F2}).");
                    }
                }
            }

            // ── 2. Measure filtered bounds ─────────────────────────────
            Bounds b = GetFilteredBounds(instance);
            if (b.size == Vector3.zero)
            {
                EditorUtility.DisplayDialog("Error", "No renderers found on prefab.", "OK");
                return;
            }
            Debug.Log($"[FurnitureNormalizer] Measured bounds: {b.size}");

            // ── 3. Scale to target ─────────────────────────────────────
            float longest = Mathf.Max(b.size.x, b.size.y, b.size.z);
            if (longest < 0.0001f)
            {
                EditorUtility.DisplayDialog("Error", "Bounds too small to normalize.", "OK");
                return;
            }
            float factor = _targetMetres / longest;
            instance.transform.localScale *= factor;
            Debug.Log($"[FurnitureNormalizer] Scaled ×{factor:F4}  ({longest:F3}m → {_targetMetres}m)");

            // ── 4. Ground at Y = 0 ─────────────────────────────────────
            Bounds b2   = GetFilteredBounds(instance);
            float  yOff = -b2.min.y;
            instance.transform.position = new Vector3(0f, yOff, 0f);
            Debug.Log($"[FurnitureNormalizer] Grounded (Y offset {yOff:F4})");

            // ── 5. Bake into prefab ────────────────────────────────────
            Vector3    bakedPos   = instance.transform.localPosition;
            Quaternion bakedRot   = instance.transform.localRotation;
            Vector3    bakedScale = instance.transform.localScale;

            using (var scope = new PrefabUtility.EditPrefabContentsScope(assetPath))
            {
                Transform root     = scope.prefabContentsRoot.transform;
                root.localPosition = bakedPos;
                root.localRotation = bakedRot;
                root.localScale    = bakedScale;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string msg = $"Done!\n\nRotation: {bakedRot.eulerAngles}\n" +
                         $"Scale:    {bakedScale}\n" +
                         $"Longest side: {_targetMetres} m";
            Debug.Log("[FurnitureNormalizer] " + msg);
            EditorUtility.DisplayDialog("Furniture Normalizer", msg, "OK");
        }
        finally
        {
            DestroyImmediate(instance);
        }
    }

    // ── Filtered bounds — skips helper meshes with inflated volume ────

    static Bounds GetFilteredBounds(GameObject root)
    {
        var renderers = root.GetComponentsInChildren<Renderer>(false);
        if (renderers.Length == 0) return new Bounds(Vector3.zero, Vector3.zero);

        var withVol = renderers
            .Select(r => (r, vol: r.bounds.size.x * r.bounds.size.y * r.bounds.size.z))
            .OrderBy(x => x.vol)
            .ToList();

        float median = withVol[withVol.Count / 2].vol;

        // Keep renderers whose volume is not absurdly larger than the median
        var valid = withVol
            .Where(x => x.vol > 0.000001f &&
                        (median < 0.000001f || x.vol < median * 50f))
            .Select(x => x.r)
            .ToList();

        if (valid.Count == 0) valid.Add(withVol[0].r);

        foreach (var x in withVol.Where(x => !valid.Contains(x.r)))
            Debug.Log($"  [FurnitureNormalizer] Skipped helper '{x.r.gameObject.name}' vol={x.vol:F2}");

        Bounds combined = valid[0].bounds;
        for (int i = 1; i < valid.Count; i++)
            combined.Encapsulate(valid[i].bounds);

        return combined;
    }
}
#endif