using System.Collections.Generic;
using UnityEngine;

// Declared per-prefab in Inspector — placer uses this instead of detecting at runtime
public enum RoomDecorationPlacementType
{
    Floor,    // rugs, vases, floor objects — placed upright on floor
    Wall,     // paintings, frames, sconces — placed against wall (prefab rotation kept)
    Ceiling,  // ceiling hangings — tilted to lay flat on ceiling
}

[System.Serializable]
public class RoomDecorationEntry
{
    public string                      label;
    public GameObject                  prefab;
    public Sprite                      thumbnail;
    public RoomDecorationPlacementType placementType; // set per-prefab in Inspector
}

[System.Serializable]
public class RoomDecorationCategory
{
    public string                    categoryName;
    public List<RoomDecorationEntry> entries = new List<RoomDecorationEntry>();
}