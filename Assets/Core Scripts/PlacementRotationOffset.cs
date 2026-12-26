using UnityEngine;

/// <summary>
/// Attach to any furniture or light prefab root to correct its rotation at placement time.
/// The placer reads this component after instantiating and applies the offset.
///
/// HOW TO USE:
///   1. Find the prefab in the Project panel
///   2. Add this script to its root GameObject
///   3. Set Euler Offset — e.g. (0, 90, 0) to rotate 90° on Y axis
///   4. You do NOT need to modify FurniturePlacer or LightPlacer
///
/// To find which model needs fixing:
///   - Category Index 0 = first category in the placer's list
///   - Entry Index 0 = first entry in that category
///   Run the game, note which model looks wrong, find its prefab, add this script.
/// </summary>
public class PlacementRotationOffset : MonoBehaviour
{
    [Tooltip("Euler angles added to the model's rotation at placement. " +
             "Y is the most common axis to fix — try 90, 180, or 270.")]
    public Vector3 eulerOffset = Vector3.zero;
}
