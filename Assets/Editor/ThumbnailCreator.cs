// Assets/Editor/ThumbnailCreator.cs
using UnityEditor;
using UnityEngine;
using System.IO;

public class ThumbnailCreator
{
    [MenuItem("Archivista/Generate Model Thumbnails")]
    static void Generate()
    {
        string folder = "Assets/UI/ModelThumbs";
        if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);

        // ── Change this path to match your prefab folder ──
        string[] guids = AssetDatabase.FindAssets("t:Prefab",
            new[] { "Assets/Appliance Model/LIVING ROOM" });

        int count = 0;

        foreach (string guid in guids)
        {
            string     path   = AssetDatabase.GUIDToAssetPath(guid);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab) continue;

            Texture2D thumb = RenderThumb(prefab, 256);
            if (thumb == null) { Debug.LogWarning("Skipped: " + prefab.name); continue; }

            string outPath = folder + "/" + prefab.name + "_thumb.png";
            File.WriteAllBytes(outPath, thumb.EncodeToPNG());
            Object.DestroyImmediate(thumb);
            count++;
        }

        AssetDatabase.Refresh();
        Debug.Log("Done — " + count + " thumbnails saved to " + folder);
    }

    // ── Core renderer ─────────────────────────────────────────────
    static Texture2D RenderThumb(GameObject prefab, int size)
    {
        // 1. Spawn the prefab temporarily in the scene
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        if (!instance) return null;

        // 2. Fix the rotation — undo Unity's -90 X import rotation
        //    This sets the model upright as it would look in the game
        instance.transform.position = new Vector3(0f, -9999f, 0f); // far away, out of view
        instance.transform.rotation = Quaternion.Euler(0f, 0f, 0f); // upright

        // If your models still look wrong, try one of these instead:
        // instance.transform.rotation = Quaternion.Euler(0f, 180f, 0f);  // flipped
        // instance.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // counter the -90 import

        // 3. Get bounds so we can frame the camera properly
        Bounds bounds = GetBounds(instance);
        if (bounds.size == Vector3.zero)
        {
            Object.DestroyImmediate(instance);
            return null;
        }

        // 4. Create a temporary camera
        var camGO = new GameObject("_ThumbCam");
        var cam   = camGO.AddComponent<Camera>();
        cam.clearFlags       = CameraClearFlags.SolidColor;
        cam.backgroundColor  = new Color(0.063f, 0.067f, 0.125f, 0f); // transparent dark
        cam.orthographic     = false;
        cam.fieldOfView      = 20f;   // narrow FOV = less distortion
        cam.nearClipPlane    = 0.01f;
        cam.farClipPlane     = 1000f;
        cam.cullingMask      = ~0;    // render everything

        // 5. Position camera — slightly above and to the right for a 3/4 view
        Vector3 center = bounds.center;
        float   size3d = bounds.extents.magnitude;
        float   dist   = size3d / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1f;

        // Angle: 30° above, 45° to the right — gives a clean 3/4 product shot
        Quaternion camAngle  = Quaternion.Euler(30f, -45f, 0f);
        camGO.transform.position = center - camAngle * Vector3.forward * dist;
        camGO.transform.LookAt(center);

        // 6. Render to RenderTexture
        var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.Render();

        // 7. Read pixels into Texture2D
        RenderTexture.active = rt;
        var result = new Texture2D(size, size, TextureFormat.RGBA32, false);
        result.ReadPixels(new Rect(0, 0, size, size), 0, 0);
        result.Apply();

        // 8. Clean up everything temporary
        RenderTexture.active  = null;
        cam.targetTexture     = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(camGO);
        Object.DestroyImmediate(instance);

        return result;
    }

    static Bounds GetBounds(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds();

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            b.Encapsulate(renderers[i].bounds);
        return b;
    }
}