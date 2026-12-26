using System.Collections.Generic;
using UnityEngine;

/// Declares which surface a light fixture is designed for.
/// Set this per-prefab in the Inspector — the placer uses it to
/// know which direction to raycast without any runtime detection.
public enum LightPlacementType
{
    Floor,    // floor lamps, standing fixtures — raycast down
    Ceiling,  // pendant lights, ceiling fans — raycast up
    Wall,     // sconces, wall lights — raycast forward (camera direction)
}

[System.Serializable]
public class LightEntry
{
    public string             label;
    public GameObject         prefab;
    public Sprite             thumbnail;      // drag generated _thumb sprite here
    public LightPlacementType placementType; // Floor / Ceiling / Wall
}
// LightCategory is in its own file: LightCategory.cs