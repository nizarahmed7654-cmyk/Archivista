#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;

public class DoorNormalizer : EditorWindow
{
    private GameObject _prefab;
    private float      _targetHeight = 2.1f;
    private float      _targetWidth  = 1.0f;

    [MenuItem("Archivista/Normalize Door Model")]
    public static void ShowWindow()
        => GetWindow<DoorNormalizer>("Door Normalizer");

    void OnGUI()
    {
        GUILayout.Label("Door Model Normalizer", EditorStyles.boldLabel);
        EditorGUILayout.Space();

        _prefab       = (GameObject)EditorGUILayout.ObjectField("Door Prefab", _prefab, typeof(GameObject), false);
        _targetHeight = EditorGUILayout.FloatField("Target Height (m)", _targetHeight);
        _targetWidth  = EditorGUILayout.FloatField("Target Width  (m)", _targetWidth);

        EditorGUILayout.Space();
        if (_prefab == null)
        {
            EditorGUILayout.HelpBox("Drag a door prefab above.", MessageType.Info);
            return;
        }

        if (GUILayout.Button("Normalize", GUILayout.Height(36)))
            Normalize();

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox(
            "Sets the prefab rotation and scale so the door face is in the XY plane " +
            "(facing Z) and is exactly TargetWidth × TargetHeight metres.\n\n" +
            "Handles all import orientations automatically.",
            MessageType.None);
    }

    void Normalize()
    {
        // ── Step 1: Measure raw bounds at identity ────────────────────
        var tmp1  = Instantiate(_prefab, Vector3.zero, Quaternion.identity);
        Bounds raw = GetBounds(tmp1);
        DestroyImmediate(tmp1);

        if (raw.size == Vector3.zero)
        {
            Debug.LogError("[DoorNormalizer] No renderers found on prefab.");
            return;
        }

        float sx = raw.size.x, sy = raw.size.y, sz = raw.size.z;
        Debug.Log($"[DoorNormalizer] Raw bounds  X={sx:F3}  Y={sy:F3}  Z={sz:F3}");

        // ── Step 2: Determine correct rotation ────────────────────────
        // Target orientation: Width=X, Height=Y, Depth=Z (face in XY plane, facing +Z)
        //
        // We identify Height axis (tallest), Width axis (second), Depth axis (thinnest)
        // then apply the single rotation that maps them to Y, X, Z respectively.

        Vector3 correctedEuler = Vector3.zero;

        if (sy >= sx && sy >= sz)
        {
            // Y is already Height — good. Now check Width axis.
            if (sz > sx)
            {
                // Width is on Z (e.g. Door.fbx): rotate 90° on Y → Z becomes X, X becomes -Z
                correctedEuler = new Vector3(0f, 90f, 0f);
                Debug.Log("[DoorNormalizer] Width on Z → rotating 90° Y");
            }
            else
            {
                // Width already on X — no rotation needed
                correctedEuler = Vector3.zero;
                Debug.Log("[DoorNormalizer] Already upright, no rotation needed");
            }
        }
        else if (sz >= sx && sz >= sy)
        {
            // Z is Height (model lying flat) → rotate -90° on X
            correctedEuler = new Vector3(-90f, 0f, 0f);
            Debug.Log("[DoorNormalizer] Height on Z (flat) → rotating -90° X");
        }
        else if (sx >= sy && sx >= sz)
        {
            // X is Height (model on its side) → rotate 90° on Z
            correctedEuler = new Vector3(0f, 0f, 90f);
            Debug.Log("[DoorNormalizer] Height on X (sideways) → rotating 90° Z");
        }

        // Apply rotation to prefab
        Undo.RecordObject(_prefab.transform, "Normalize Door Model");
        _prefab.transform.localEulerAngles = correctedEuler;

        // ── Step 3: Re-measure bounds after rotation ──────────────────
        var tmp2   = Instantiate(_prefab, Vector3.zero, Quaternion.identity);
        Bounds b   = GetBounds(tmp2);
        DestroyImmediate(tmp2);

        float measW = b.size.x;   // After rotation, width must be on X
        float measH = b.size.y;   // Height on Y

        Debug.Log($"[DoorNormalizer] Post-rotation  X={b.size.x:F3}  Y={b.size.y:F3}  Z={b.size.z:F3}");

        if (measW < 0.001f || measH < 0.001f)
        {
            Debug.LogError("[DoorNormalizer] Bounds still invalid after rotation.");
            return;
        }

        // ── Step 4: Apply scale ───────────────────────────────────────
        Vector3 cur = _prefab.transform.localScale;
        float   scX = cur.x * (_targetWidth  / measW);
        float   scY = cur.y * (_targetHeight / measH);

        _prefab.transform.localScale = new Vector3(scX, scY, cur.z);
        EditorUtility.SetDirty(_prefab);
        AssetDatabase.SaveAssets();

        Debug.Log($"[DoorNormalizer] Done — rotation={correctedEuler}  scale=({scX:F4}, {scY:F4}, {cur.z:F4})");
        EditorUtility.DisplayDialog("Door Normalizer",
            $"Done!\nWidth:  {_targetWidth}m  →  was {measW:F3} units\n" +
            $"Height: {_targetHeight}m  →  was {measH:F3} units\n" +
            $"Rotation: {correctedEuler}\n" +
            $"Scale: ({scX:F3}, {scY:F3}, {cur.z:F3})",
            "OK");
    }

    static Bounds GetBounds(GameObject go)
    {
        Bounds b = new Bounds(); bool has = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        { if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds); }
        return b;
    }
}
#endif