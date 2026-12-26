// FloorPlanData.cs — shared data classes
using UnityEngine;

public enum EditTool { Move, Resize, Break, Delete, DrawWall, DrawWindow, DrawDoor, Erase, RoomSelect }

[System.Serializable]
public class LineData
{
    public float  x1, y1, x2, y2;
    public string type; // "wall" | "window" | "door"
}

[System.Serializable]
public class RoomData
{
    public string roomId;           // GUID — unique per room
    public string roomName;         // "Living Room", "Bedroom 1", etc.
    public int[]  lineIndices;      // indices into FloorData.lines[]
    public string wallMatName;      // Material name for walls facing INTO this room
    public string floorMatName;     // Material name for this room's floor area
    public string ceilingMatName;   // Material name for this room's ceiling area
    public float  colorR, colorG, colorB; // editor tint color (alpha always 0.22)
    public Vector2[] polygon;       // exact closed loop for floor/ceiling generation
}

[System.Serializable]
public class FloorData
{
    public int        image_width;
    public int        image_height;
    public string     image_path;
    public LineData[] lines;
    public RoomData[] rooms;        // defined in editor, null = no rooms traced yet
}