# Project Context & Save/Load PRD (Product Requirements Document)

## Overview
This document provides context and requirements for another AI agent to implement a complete **Save, Load, and Gallery System** for the Archivista 3 project. Currently, the project allows a user to generate a 3D floorplan from a 2D image, modify walls/windows/doors, apply textures, and place furniture. However, there is no way to save the final modified room state or load it later.

The main objective is to save the fully modified room (including placed furniture, applied textures, and modified wall/window/door parameters) and allow the user to access these saved rooms from the existing "Gallery" option (`galleryPanel` in `SceneFlowManager.cs`).

---

## 1. Current Architecture & State Management

To implement saving and loading, you must understand where the current state is stored in the active scene:

### 1.1 Base Room Geometry (`FloorData` & `MeshBuilder.cs`)
- **Generation:** A Python script generates a `data.json` which is deserialized into `FloorData` (containing an array of `LineData` for walls, windows, and doors).
- **Modification:** Users can edit these lines in a 2D UI. The final confirmed `FloorData` is passed to `MeshBuilder.cs` via `meshBuilder.Build(loadedData)`.
- **Markers:** When the mesh is built, `MeshBuilder` spawns `WindowMarker` and `DoorMarker` components. These components hold specific user modifications:
  - `WindowMarker`: `currentSill`, `currentTop`, `savedWinWidth`, `isPlaced`.
  - `DoorMarker`: `doorHeight`, `savedDoorWidth`, `isPlaced`.

### 1.2 Textures (`TextureUIManager.cs`)
- Textures are applied globally to the `houseContainer`'s `MeshRenderer`.
- The renderer has exactly 5 materials, but only the first 3 are customizable:
  - `materials[0]`: Wall Material
  - `materials[1]`: Floor Material
  - `materials[2]`: Ceiling Material
- The names or resource paths of these active materials need to be tracked.

### 1.3 Furniture Placement (`FurniturePlacer.cs`)
- Furniture is spawned as child objects of `furnitureContainer`.
- Every placed item has a `FurnitureItem` script attached, which references a `FurnitureEntry` (`sourceEntry`).
- The `sourceEntry` contains the prefab reference or label needed to reconstruct the item.
- Key properties: Position (`transform.position`), Rotation (`transform.rotation`), and Scale (`transform.localScale`).

---

## 2. Save Data Structure Requirements

You will need to create a new serializable class (e.g., `RoomSaveData.cs`) to encapsulate the entire project state. 

### Recommended Structure:
```csharp
[System.Serializable]
public class RoomSaveData
{
    public string projectId;
    public string projectName;
    public string timestamp;
    public string thumbnailPath; // Path to a captured screenshot for the Gallery

    // 1. Base Architecture
    public FloorData baseFloorData; // The original or 2D-edited lines

    // 2. Window/Door Modifications
    public List<SavedWindowData> modifiedWindows;
    public List<SavedDoorData> modifiedDoors;

    // 3. Textures
    public string wallMaterialName;
    public string floorMaterialName;
    public string ceilingMaterialName;

    // 4. Furniture
    public List<SavedFurnitureData> placedFurniture;
}

[System.Serializable]
public class SavedFurnitureData
{
    public string prefabLabel; // Used to lookup the FurnitureEntry in categories
    public Vector3 position;
    public Quaternion rotation;
    public Vector3 scale;
}
```

---

## 3. Implementation Steps for the AI

### Step 1: Serialization System
- Create a `SaveManager.cs` script.
- Implement a method to extract the current state from `MeshBuilder`, `TextureUIManager`, and `FurniturePlacer` into a `RoomSaveData` object.
- Serialize the object to JSON and save it in `Application.persistentDataPath` (e.g., in a `/Saves` folder).

### Step 2: Thumbnail Capture
- Implement a mechanism to take a screenshot (via a `Camera.Render()` to a `RenderTexture` or similar) when the user clicks "Save".
- Save the thumbnail as a PNG alongside the JSON save file.

### Step 3: The Gallery UI
- Populate the existing `galleryPanel` (found in `SceneFlowManager.cs`) with a grid/list of saved projects.
- Read the `/Saves` directory, parse the metadata of each JSON, and load the respective thumbnail PNGs.
- Create UI prefabs for a "Save Slot" that displays the thumbnail, name, and timestamp, along with a "Load" and "Delete" button.

### Step 4: Deserialization & Reconstruction (Loading)
When the user clicks "Load" on a gallery item:
1. **Reset Scene:** Clear existing furniture (`FurniturePlacer.ClearAll()`) and clear the existing house mesh.
2. **Rebuild Base:** Call `MeshBuilder.Build()` using the saved `baseFloorData`.
3. **Apply Door/Window Mods:** Iterate through the saved windows/doors, find the corresponding `WindowMarker`/`DoorMarker` in the newly generated list (match by world coordinates or line index), and apply the saved heights/widths via `MeshBuilder.RebuildWindow()` and `MeshBuilder.RebuildDoor()`.
4. **Apply Textures:** Look up the saved material names from the `TextureUIManager`'s arrays and assign them to the `houseContainer`'s `MeshRenderer`.
5. **Spawn Furniture:** Iterate through `placedFurniture`, look up the prefab in the `FurniturePlacer` categories by `prefabLabel`, and spawn it using `FurniturePlacer.PlaceDirectly(entry, position, rotation)`. Re-apply the saved scale.
6. **Transition:** Switch the main UI panel to the 3D Model Panel (`SceneFlowManager.ShowMainPanel(modelPanel)`).

---

## 4. Edge Cases & Gotchas to watch out for
- **Material Matching:** `Material.name` often appends ` (Instance)` when accessed at runtime. Ensure you strip this suffix when saving so you can match it against the original material array in `TextureUIManager`.
- **Prefab References:** Unity doesn't serialize `GameObject` references directly. You must rely on string matching (`FurnitureEntry.label`) or create a unique ID system for your furniture catalogue.
- **Marker Matching:** Because `LineData` doesn't have unique IDs, finding the correct `WindowMarker` when loading might require matching the line's start/end coordinates or assigning unique IDs to `LineData` during the 2D generation phase.
