using UnityEngine;
using UnityEditor;
using System.IO;
using System.Text;

public class ModelNormalizer : EditorWindow
{
    private GameObject sourceModel;
    private string     outputFolder    = "Assets/NormalizedPrefabs";
    private float      targetMetreSize = 1f;
    private string     diagnosticLog   = "";

    [MenuItem("Archivista/Normalize Model")]
    public static void ShowWindow()
    {
        GetWindow<ModelNormalizer>("Model Normalizer");
    }

    void OnGUI()
    {
        GUILayout.Label("Archivista - Model Normalizer", EditorStyles.boldLabel);
        GUILayout.Space(5);
        GUILayout.Label("Fixes pivot, scale, rotation and Read/Write for any FBX/OBJ.", EditorStyles.helpBox);
        GUILayout.Space(10);

        sourceModel     = (GameObject)EditorGUILayout.ObjectField("Source Model (FBX/OBJ)", sourceModel, typeof(GameObject), false);
        targetMetreSize = EditorGUILayout.FloatField("Natural size in metres (longest side)", targetMetreSize);
        outputFolder    = EditorGUILayout.TextField("Output Folder", outputFolder);

        GUILayout.Space(10);

        if (GUILayout.Button("Diagnose Model", GUILayout.Height(30)))
        {
            if (sourceModel == null) { diagnosticLog = "Assign a model first."; return; }
            diagnosticLog = DiagnoseModel(sourceModel);
        }

        if (!string.IsNullOrEmpty(diagnosticLog))
        {
            GUILayout.Space(5);
            GUILayout.Label("Diagnosis:", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(diagnosticLog, MessageType.Info);
        }

        GUILayout.Space(5);

        if (GUILayout.Button("Fix All and Save Prefab", GUILayout.Height(40)))
        {
            if (sourceModel == null) { EditorUtility.DisplayDialog("Error", "Assign a model first.", "OK"); return; }
            NormalizeModel();
        }

        GUILayout.Space(10);
        GUILayout.Label("Use the _Normalized prefab in WindowPlacerUI Window Models list.", EditorStyles.helpBox);
    }

    // ── Returns world-space bounds of a GO at identity transform ─────────
    static bool GetBounds(GameObject go, out Bounds b)
    {
        b = new Bounds(Vector3.zero, Vector3.zero);
        bool found = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (!found) { b = r.bounds; found = true; }
            else b.Encapsulate(r.bounds);
        }
        // Sanity: reject garbage infinity values from corrupt FBX
        if (found && (float.IsInfinity(b.size.x) || float.IsNaN(b.size.x) ||
                      b.size.magnitude > 100000f))
        {
            found = false;
            Debug.LogWarning("[Normalizer] Bounds contain infinity/NaN — FBX vertex data may be corrupt.");
        }
        return found;
    }

    string DiagnoseModel(GameObject model)
    {
        var sb = new StringBuilder();

        string assetPath = AssetDatabase.GetAssetPath(model);
        var importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer != null)
        {
            sb.AppendLine(importer.isReadable ? "OK  Read/Write ON" : "FIX Read/Write OFF");
            sb.AppendLine("    Scale Factor: " + importer.globalScale);
        }

        var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
        inst.transform.position   = Vector3.zero;
        inst.transform.rotation   = Quaternion.identity;
        inst.transform.localScale = Vector3.one;

        if (!GetBounds(inst, out Bounds b))
        {
            DestroyImmediate(inst);
            return sb.ToString() + "ERROR: No valid bounds — FBX may have corrupt vertex data.";
        }

        sb.AppendLine("    Size:   " + b.size.ToString("F3"));
        sb.AppendLine("    Centre: " + b.center.ToString("F3"));
        sb.AppendLine(b.center.magnitude < 0.01f ? "OK  Pivot centred" : "FIX Pivot offset " + b.center.magnitude.ToString("F3") + "m");

        float sx = b.size.x, sy = b.size.y, sz = b.size.z;
        float longest = Mathf.Max(sx, sy, sz);
        sb.AppendLine(Mathf.Abs(longest - targetMetreSize) < 0.05f
            ? "OK  Scale correct"
            : "FIX Scale: longest=" + longest.ToString("F3") + "m target=" + targetMetreSize + "m");

        // Axis diagnosis
        sb.AppendLine("    X=" + sx.ToString("F3") + " Y=" + sy.ToString("F3") + " Z=" + sz.ToString("F3"));
        string needed = DetectRotation(sx, sy, sz).ToString();
        sb.AppendLine(needed == "(0.0, 0.0, 0.0, 1.0)" ? "OK  Axes correct" : "FIX Rotation needed: " + needed);

        DestroyImmediate(inst);
        return sb.ToString();
    }

    // ── Detect what rotation to apply so X=wide, Y=tall, Z=thin ─────────
    static Quaternion DetectRotation(float sx, float sy, float sz)
    {
        // Find which axis is thinnest (depth) and which is tallest (height)
        // Goal: depth -> Z, height -> Y, width -> X

        // Case: model is lying flat — Z is largest (depth became height)
        if (sz > sx && sz > sy)
            return Quaternion.Euler(-90f, 0f, 0f); // rotate X to bring Z down to depth

        // Case: model is on its side — X is smallest (width became depth)
        if (sx < sz && sx < sy && sz > sy)
            return Quaternion.Euler(0f, 0f, 90f);

        // Case: Y is smallest — height became depth
        if (sy < sx && sy < sz)
            return Quaternion.Euler(90f, 0f, 0f);

        return Quaternion.identity;
    }

    void NormalizeModel()
    {
        // 1. Enable Read/Write
        string assetPath = AssetDatabase.GetAssetPath(sourceModel);
        var importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
        if (importer != null) { importer.isReadable = true; importer.SaveAndReimport(); }

        // 2. Instantiate at world origin, identity rot, scale 1
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(sourceModel);
        instance.transform.position   = Vector3.zero;
        instance.transform.rotation   = Quaternion.identity;
        instance.transform.localScale = Vector3.one;

        // 3. Measure initial bounds
        if (!GetBounds(instance, out Bounds b0))
        {
            DestroyImmediate(instance);
            EditorUtility.DisplayDialog("Error",
                "No valid bounds found.\nThis FBX has corrupt vertex data and cannot be normalized automatically.\nTry re-exporting from your 3D software.", "OK");
            return;
        }

        // 4. Detect and apply rotation correction
        //    COMBINE with existing rotation — do NOT replace it
        float sx = b0.size.x, sy = b0.size.y, sz = b0.size.z;
        Quaternion fixRot = DetectRotation(sx, sy, sz);
        if (fixRot != Quaternion.identity)
        {
            // Apply correction ON TOP of whatever rotation the FBX already has
            instance.transform.rotation = fixRot * instance.transform.rotation;
            Debug.Log("[Normalizer] Applied rotation: " + fixRot.eulerAngles);
        }

        // 5. Re-measure bounds after rotation
        if (!GetBounds(instance, out Bounds b1))
        {
            DestroyImmediate(instance);
            EditorUtility.DisplayDialog("Error", "Bounds invalid after rotation.", "OK");
            return;
        }

        // 6. Move instance so its bounds centre sits at world origin
        //    This makes recentring trivial and avoids InverseTransformPoint issues
        instance.transform.position += -b1.center;

        // 7. Create wrapper at origin — NO rotation on wrapper, ever
        var wrapper = new GameObject(sourceModel.name + "_Normalized");
        wrapper.transform.position   = Vector3.zero;
        wrapper.transform.rotation   = Quaternion.identity;
        wrapper.transform.localScale = Vector3.one;

        // Parent instance — worldPositionStays=false so local = world (both at origin)
        instance.transform.SetParent(wrapper.transform, false);
        // Preserve the world position we already set
        instance.transform.position = Vector3.zero + (-b1.center);
        // Convert to local since wrapper is at origin too
        instance.transform.localPosition = -b1.center;

        // 8. Re-measure and scale wrapper so longest side = targetMetreSize
        if (!GetBounds(wrapper, out Bounds b2))
        {
            DestroyImmediate(wrapper);
            EditorUtility.DisplayDialog("Error", "Bounds invalid after parenting.", "OK");
            return;
        }

        float longest = Mathf.Max(b2.size.x, b2.size.y, b2.size.z);
        if (longest > 0.0001f)
            wrapper.transform.localScale = Vector3.one * (targetMetreSize / longest);

        // 9. Save prefab
        if (!Directory.Exists(outputFolder)) Directory.CreateDirectory(outputFolder);
        AssetDatabase.Refresh();

        string prefabPath = outputFolder + "/" + sourceModel.name + "_Normalized.prefab";
        var saved = PrefabUtility.SaveAsPrefabAsset(wrapper, prefabPath);
        DestroyImmediate(wrapper);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 10. Verify
        var check = (GameObject)PrefabUtility.InstantiatePrefab(saved);
        check.transform.position = Vector3.zero;
        GetBounds(check, out Bounds finalB);
        DestroyImmediate(check);

        string result = "Saved: " + prefabPath + "\n\nFinal size:\n"
            + "  Width  (X): " + finalB.size.x.ToString("F3") + "m\n"
            + "  Height (Y): " + finalB.size.y.ToString("F3") + "m\n"
            + "  Depth  (Z): " + finalB.size.z.ToString("F3") + "m";

        diagnosticLog = result;
        EditorUtility.DisplayDialog("Done!", result, "OK");
        EditorGUIUtility.PingObject(saved);
        Debug.Log("[Normalizer] " + result);
    }
}