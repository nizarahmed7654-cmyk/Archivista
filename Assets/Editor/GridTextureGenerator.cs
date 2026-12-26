using UnityEngine;
using UnityEditor;

/// <summary>
/// Creates a tileable grid texture for the editor canvas background.
/// Menu: Archivista / Create Grid Texture
///
/// After running, assign the generated texture to the GridTexture RawImage
/// in EditorScene and set UV Rect to tile it (e.g. W:20 H:11).
/// </summary>
public class GridTextureGenerator
{
    [MenuItem("Archivista/Create Grid Texture")]
    static void Create()
    {
        // Texture size — one grid cell
        int   size      = 160;   // px per cell
        int   lineW     = 1;     // thin line width
        int   majorLine = 2;     // major line width (every 4 cells — use separate texture)

        // Fine grid color  — R0 G0 B0 A8  (very subtle)
        Color lineColor  = new Color(1f, 1f, 1f, 0.035f);
        // Background — transparent
        Color bg         = new Color(0f, 0f, 0f, 0f);

        var tex    = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Repeat;

        // Fill with transparent
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                tex.SetPixel(x, y, bg);

        // Draw horizontal line at y=0
        for (int x = 0; x < size; x++)
            for (int t = 0; t < lineW; t++)
                tex.SetPixel(x, t, lineColor);

        // Draw vertical line at x=0
        for (int y = 0; y < size; y++)
            for (int t = 0; t < lineW; t++)
                tex.SetPixel(t, y, lineColor);

        tex.Apply();

        // Save
        string folder = "Assets/Textures";
        if (!System.IO.Directory.Exists(folder))
            System.IO.Directory.CreateDirectory(folder);

        string path = folder + "/EditorGrid.png";
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        AssetDatabase.Refresh();

        // Import settings
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType   = TextureImporterType.Default;
        importer.wrapMode      = TextureWrapMode.Repeat;
        importer.filterMode    = FilterMode.Bilinear;
        importer.mipmapEnabled = false;
        importer.sRGBTexture   = false;
        importer.SaveAndReimport();

        Debug.Log("[GridTexture] Created at " + path +
                  " — assign to GridTexture RawImage, set UV Rect W:20 H:11");
    }

    [MenuItem("Archivista/Create Major Grid Texture")]
    static void CreateMajor()
    {
        // Larger cell for major grid lines (every 4 minor cells)
        int   size      = 160;
        Color lineColor = new Color(1f, 1f, 1f, 0.06f);  // slightly brighter
        Color bg        = new Color(0f, 0f, 0f, 0f);

        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Repeat;

        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                tex.SetPixel(x, y, bg);

        // 1px lines on edges
        for (int x = 0; x < size; x++) { tex.SetPixel(x, 0, lineColor); tex.SetPixel(x, 1, lineColor); }
        for (int y = 0; y < size; y++) { tex.SetPixel(0, y, lineColor); tex.SetPixel(1, y, lineColor); }

        tex.Apply();

        string folder = "Assets/Textures";
        if (!System.IO.Directory.Exists(folder))
            System.IO.Directory.CreateDirectory(folder);

        string path = folder + "/EditorGridMajor.png";
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        AssetDatabase.Refresh();

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType   = TextureImporterType.Default;
        importer.wrapMode      = TextureWrapMode.Repeat;
        importer.filterMode    = FilterMode.Bilinear;
        importer.mipmapEnabled = false;
        importer.sRGBTexture   = false;
        importer.SaveAndReimport();

        Debug.Log("[GridTexture] Major grid created at " + path +
                  " — assign to second RawImage above GridTexture, UV Rect W:5 H:3");
    }
}
