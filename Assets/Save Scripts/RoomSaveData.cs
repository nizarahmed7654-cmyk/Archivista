using UnityEngine;
using System.Collections.Generic;

[System.Serializable]
public class RoomSaveData
{
    public string projectId;
    public string projectName;
    public string timestamp;
    public string thumbnailPath; 

    // Base Architecture
    public FloorData baseFloorData; 

    // Window/Door Modifications
    public List<SavedWindowData> modifiedWindows = new List<SavedWindowData>();
    public List<SavedDoorData> modifiedDoors = new List<SavedDoorData>();

    // Textures (global — applied when no room is defined or as fallback)
    public string wallMaterialName;
    public string floorMaterialName;
    public string ceilingMaterialName;

    // Per-room definitions (empty list = no rooms traced in editor)
    public List<SavedRoomDefinition> roomDefinitions = new List<SavedRoomDefinition>();

    // Furniture
    public List<SavedFurnitureData> placedFurniture = new List<SavedFurnitureData>();

    // Appliances
    public List<SavedApplianceData> placedAppliances = new List<SavedApplianceData>();

    // Decorations
    public List<SavedDecorationData> placedDecorations = new List<SavedDecorationData>();

    // Lights (placed by LightPlacer — floor/wall/ceiling)
    public List<SavedLightData> placedLights = new List<SavedLightData>();

    // Furniture Lights (placed by FurnitureLightMenuUI — on furniture surfaces)
    public List<SavedFurnitureLightData> placedFurnitureLights = new List<SavedFurnitureLightData>();
}

[System.Serializable]
public class SavedWindowData
{
    public float worldStartX;
    public float worldStartZ;
    public float worldEndX;
    public float worldEndZ;

    public float currentSill;
    public float currentTop;
    public float savedWinWidth;
    public bool isPlaced;
}

[System.Serializable]
public class SavedDoorData
{
    public float worldStartX;
    public float worldStartZ;
    public float worldEndX;
    public float worldEndZ;

    public float doorHeight;
    public float savedDoorWidth;
    public bool isPlaced;
}

[System.Serializable]
public class SavedFurnitureData
{
    public string instanceId;
    // prefabAssetName = entry.prefab.name — guaranteed unique, no category ambiguity
    public string prefabAssetName;
    public Vector3 position;
    public Quaternion rotation;
    public Vector3 scale;
}

[System.Serializable]
public class SavedApplianceData
{
    public string instanceId;
    public string parentInstanceId;   // empty = no parent furniture
    public string prefabAssetName;
    // If parented to furniture, save LOCAL transform so attachment survives
    public bool useLocalTransform;
    public Vector3 position;          // world if useLocalTransform==false
    public Vector3 localPosition;     // relative to furniture if useLocalTransform==true
    public Quaternion rotation;
    public Quaternion localRotation;
    public Vector3 scale;
}

[System.Serializable]
public class SavedDecorationData
{
    public string instanceId;
    public string parentInstanceId;
    public string prefabAssetName;
    public bool useLocalTransform;
    public Vector3 position;
    public Vector3 localPosition;
    public Quaternion rotation;
    public Quaternion localRotation;
    public Vector3 scale;
}

[System.Serializable]
public class SavedLightData
{
    public string instanceId;
    public string parentInstanceId;
    public string prefabAssetName;
    public bool useLocalTransform;
    public Vector3 position;
    public Vector3 localPosition;
    public Quaternion rotation;
    public Quaternion localRotation;
    public Vector3 scale;
}

[System.Serializable]
public class SavedFurnitureLightData
{
    public string instanceId;
    public string parentInstanceId;
    public string prefabAssetName;    // matched against FurnitureLightEntry.prefab.name
    public Vector3 localPosition;
    public Quaternion localRotation;
    public Vector3 scale;
}

[System.Serializable]
public class SavedRoomDefinition
{
    public string roomId;           // matches RoomData.roomId
    public string roomName;         // "Living Room", "Bedroom 1", etc.
    public int[]  lineIndices;      // indices into FloorData.lines[]
    public string wallMatName;      // wall material name (empty = global fallback)
    public string floorMatName;     // floor material name (empty = global fallback)
    public string ceilingMatName;   // ceiling material name (empty = global fallback)
    public float  colorR, colorG, colorB; // editor polygon tint
}
