using UnityEngine;
using UnityEditor;

/// <summary>
/// Creates a white rounded rectangle PNG sprite in Assets/Icons/
/// Use it as Source Image on any UI Image component.
/// Menu: Archivista / Create Rounded Rect Sprite
/// </summary>
public class RoundedRectGenerator
{
    [MenuItem("Archivista/Create Rounded Rect Sprite")]
    static void Create()
    {
        int width   = 256;
        int height  = 256;
        int radius  = 40;   // corner radius in pixels

        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                tex.SetPixel(x, y, IsInsideRounded(x, y, width, height, radius)
                    ? Color.white : Color.clear);
            }
        }
        tex.Apply();

        // Save PNG to Assets/Icons/
        string folder = "Assets/Icons";
        if (!System.IO.Directory.Exists(folder))
            System.IO.Directory.CreateDirectory(folder);

        string path = folder + "/RoundedRect.png";
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        AssetDatabase.Refresh();

        // Set import settings to Sprite
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType        = TextureImporterType.Sprite;
        importer.spriteImportMode   = SpriteImportMode.Single;
        importer.spriteBorder       = new Vector4(radius, radius, radius, radius);
        importer.mipmapEnabled      = false;
        importer.SaveAndReimport();

        Debug.Log($"[RoundedRect] Created sprite at {path} — drag it to Source Image on your cards.");
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static bool IsInsideRounded(int x, int y, int w, int h, int r)
    {
        // corners
        int x1 = r, x2 = w - r;
        int y1 = r, y2 = h - r;

        if (x >= x1 && x <= x2) return true;
        if (y >= y1 && y <= y2) return true;

        // four corner circles
        if (x < x1 && y < y1) return Dist(x, y, x1, y1) <= r;
        if (x > x2 && y < y1) return Dist(x, y, x2, y1) <= r;
        if (x < x1 && y > y2) return Dist(x, y, x1, y2) <= r;
        if (x > x2 && y > y2) return Dist(x, y, x2, y2) <= r;

        return false;
    }

    static float Dist(int x, int y, int cx, int cy)
        => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
}