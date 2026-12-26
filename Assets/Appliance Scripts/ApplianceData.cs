using System.Collections.Generic;
using UnityEngine;

// Declared per-prefab in Inspector — placer uses this instead of detecting at runtime
public enum AppliancePlacementType
{
    Floor,    // cabinets, fridges, washing machines — placed upright on floor
    Wall,     // wall-mounted cabinets, shelves, panels — placed against wall
    Ceiling,  // range hoods, ceiling fixtures — tilted to hang from ceiling
    Any,      // can go on any surface; orientation driven by hit normal at runtime
}

[System.Serializable]
public class ApplianceEntry
{
    public string                 label;
    public GameObject             prefab;
    public Sprite                 thumbnail;
    public AppliancePlacementType placementType; // set per-prefab in Inspector
}

[System.Serializable]
public class ApplianceCategory
{
    public string               categoryName;
    public List<ApplianceEntry> entries = new List<ApplianceEntry>();
}