using UnityEngine;
using UnityEngine.UI;
using System.IO;
using System.Collections.Generic;
using System.Collections;
using System;

public class SaveManager : MonoBehaviour
{
    [Header("Core References")]
    public MeshBuilder meshBuilder;
    public FurniturePlacer furniturePlacer;
    public TextureUIManager textureUIManager;
    public SceneFlowManager sceneFlowManager;

    [Header("Furniture Sub-Menus (for load-time catalogue lookup)")]
    public DecorationMenuUI furnitureDecorationMenu;
    public FurnitureApplianceMenuUI furnitureApplianceMenuUI;
    public FurnitureLightMenuUI furnitureLightMenuUI;

    [Header("Thumbnail Camera")]
    public Camera thumbnailCamera;

    [Header("Save Popup UI")]
    public GameObject savePopupPanel;
    public TMPro.TextMeshProUGUI savePopupText;

    [Header("UI Buttons")]
    public Button saveButton;
    public Button exitButton;
    
    private string savesDir;

    void Awake()
    {
        savesDir = Path.Combine(Application.persistentDataPath, "Saves");
        if (!Directory.Exists(savesDir))
            Directory.CreateDirectory(savesDir);
            
        if (savePopupPanel) savePopupPanel.SetActive(false);
    }

    void Start()
    {
        if (saveButton != null) saveButton.onClick.AddListener(SaveCurrentProject);
        if (exitButton != null) exitButton.onClick.AddListener(ExitApplication);
    }

    // Parameterless version for Unity Button (uses default name)
    public void SaveCurrentProject()
    {
        StartCoroutine(SaveCoroutine("My Room Design"));
    }

    // Version with parameter if you want to use an input field
    public void SaveCurrentProject(string projectName)
    {
        StartCoroutine(SaveCoroutine(projectName));
    }

    // Call this from your Exit/Back button
    public void ExitApplication()
    {
        if (sceneFlowManager != null)
        {
            sceneFlowManager.GoToHome();
        }
    }

    private IEnumerator SaveCoroutine(string projectName)
    {
        if (savePopupPanel)
        {
            savePopupPanel.SetActive(true);
            if (savePopupText) savePopupText.text = "Saving project...";
        }

        string projectId = Guid.NewGuid().ToString();
        string thumbnailPath = Path.Combine(savesDir, projectId + "_thumb.png");
        string jsonPath = Path.Combine(savesDir, projectId + ".json");
        
        bool thumbnailFailed = false;
        try 
        {
            // 1. Capture Thumbnail
            if (thumbnailCamera != null)
            {
                RenderTexture rt = new RenderTexture(512, 512, 24);
                thumbnailCamera.targetTexture = rt;
                Texture2D screenShot = new Texture2D(512, 512, TextureFormat.RGB24, false);
                thumbnailCamera.Render();
                RenderTexture.active = rt;
                screenShot.ReadPixels(new Rect(0, 0, 512, 512), 0, 0);
                screenShot.Apply();
                thumbnailCamera.targetTexture = null;
                RenderTexture.active = null; 
                Destroy(rt);
                byte[] bytes = screenShot.EncodeToPNG();
                File.WriteAllBytes(thumbnailPath, bytes);
            }
        }
        catch (Exception e)
        {
            Debug.LogError("Failed to save thumbnail: " + e.Message);
            if (savePopupText) savePopupText.text = "Failed to save thumbnail!";
            thumbnailFailed = true;
        }

        if (thumbnailFailed)
        {
            yield return new WaitForSeconds(2f);
            if (savePopupPanel) savePopupPanel.SetActive(false);
            yield break;
        }

        yield return null;

        try 
        {
            // 2. Build Data
            RoomSaveData data = new RoomSaveData();
            data.projectId = projectId;
            data.projectName = string.IsNullOrEmpty(projectName) ? "My Project" : projectName;
            data.timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            data.thumbnailPath = thumbnailPath;

            // Base FloorData
            if (sceneFlowManager != null)
                data.baseFloorData = sceneFlowManager.loadedData;

            // Markers (Windows & Doors)
            if (meshBuilder != null)
            {
                foreach (var wm in meshBuilder.spawnedMarkers)
                {
                    if (wm == null) continue;
                    data.modifiedWindows.Add(new SavedWindowData {
                        worldStartX = wm.worldA.x, worldStartZ = wm.worldA.z,
                        worldEndX = wm.worldB.x, worldEndZ = wm.worldB.z,
                        currentSill = wm.currentSill, currentTop = wm.currentTop,
                        savedWinWidth = wm.savedWinWidth, isPlaced = wm.isPlaced
                    });
                }
                foreach (var dm in meshBuilder.spawnedDoorMarkers)
                {
                    if (dm == null) continue;
                    data.modifiedDoors.Add(new SavedDoorData {
                        worldStartX = dm.worldA.x, worldStartZ = dm.worldA.z,
                        worldEndX = dm.worldB.x, worldEndZ = dm.worldB.z,
                        doorHeight = dm.doorHeight, savedDoorWidth = dm.savedDoorWidth,
                        isPlaced = dm.isPlaced
                    });
                }
            }

            // Textures
            if (meshBuilder != null && meshBuilder.houseContainer != null)
            {
                var r = meshBuilder.houseContainer.GetComponent<Renderer>();
                if (r != null && r.materials.Length >= 3)
                {
                    data.wallMaterialName = r.materials[0].name.Replace(" (Instance)", "");
                    data.floorMaterialName = r.materials[1].name.Replace(" (Instance)", "");
                    data.ceilingMaterialName = r.materials[2].name.Replace(" (Instance)", "");
                }
            }

            // Furniture
            if (furniturePlacer != null)
            {
                foreach (var go in furniturePlacer._placed)
                {
                    if (go == null) continue;
                    var fi = go.GetComponent<FurnitureItem>();
                    if (fi != null && fi.sourceEntry != null && fi.sourceEntry.prefab != null)
                    {
                        data.placedFurniture.Add(new SavedFurnitureData {
                            instanceId   = fi.instanceId,
                            prefabAssetName = fi.sourceEntry.prefab.name,
                            position     = go.transform.position,
                            rotation     = go.transform.rotation,
                            scale        = go.transform.localScale
                        });
                    }
                }
            }

            // Appliances
            var ap = FindObjectOfType<AppliancePlacer>();
            foreach (var ai in FindObjectsOfType<ApplianceItem>())
            {
                if (ai == null || ai.sourceEntry == null || ai.sourceEntry.prefab == null) continue;
                bool hasParent = false;
                string parentId = "";
                if (ai.attachedToFurniture)
                {
                    var parentFi = ai.GetComponentInParent<FurnitureItem>();
                    if (parentFi != null) { parentId = parentFi.instanceId; hasParent = true; }
                }
                data.placedAppliances.Add(new SavedApplianceData {
                    instanceId       = ai.instanceId,
                    parentInstanceId = parentId,
                    prefabAssetName  = ai.sourceEntry.prefab.name,
                    useLocalTransform = hasParent,
                    position         = ai.transform.position,
                    localPosition    = hasParent ? ai.transform.localPosition : Vector3.zero,
                    rotation         = ai.transform.rotation,
                    localRotation    = hasParent ? ai.transform.localRotation : Quaternion.identity,
                    scale            = ai.transform.localScale
                });
            }

            // Decorations
            var dp = FindObjectOfType<RoomDecorationPlacer>();
            foreach (var di in FindObjectsOfType<RoomDecorItem>())
            {
                if (di == null || di.sourceEntry == null || di.sourceEntry.prefab == null) continue;
                bool hasParent = false;
                string parentId = "";
                if (di.attachedToFurniture)
                {
                    var parentFi = di.GetComponentInParent<FurnitureItem>();
                    if (parentFi != null) { parentId = parentFi.instanceId; hasParent = true; }
                }
                data.placedDecorations.Add(new SavedDecorationData {
                    instanceId       = di.instanceId,
                    parentInstanceId = parentId,
                    prefabAssetName  = di.sourceEntry.prefab.name,
                    useLocalTransform = hasParent,
                    position         = di.transform.position,
                    localPosition    = hasParent ? di.transform.localPosition : Vector3.zero,
                    rotation         = di.transform.rotation,
                    localRotation    = hasParent ? di.transform.localRotation : Quaternion.identity,
                    scale            = di.transform.localScale
                });
            }

            // Lights (via LightPlacer — sourceEntry is set)
            var lp = FindObjectOfType<LightPlacer>();
            foreach (var li in FindObjectsOfType<LightItem>())
            {
                if (li == null || li.instanceId == null) continue;

                // Furniture Light path (placed via FurnitureLightMenuUI — has furnitureLightEntry)
                if (li.furnitureLightEntry != null)
                {
                    var parentFi = li.GetComponentInParent<FurnitureItem>();
                    string parentId = parentFi != null ? parentFi.instanceId : "";
                    data.placedFurnitureLights.Add(new SavedFurnitureLightData {
                        instanceId       = li.instanceId,
                        parentInstanceId = parentId,
                        prefabAssetName  = li.furnitureLightEntry.prefab != null ? li.furnitureLightEntry.prefab.name : "",
                        localPosition    = li.transform.localPosition,
                        localRotation    = li.transform.localRotation,
                        scale            = li.transform.localScale
                    });
                    continue;
                }

                // Standard Light path (placed via LightPlacer — sourceEntry is set)
                if (li.sourceEntry == null || li.sourceEntry.prefab == null) continue;
                bool hasParent = false;
                string lightParentId = "";
                if (li.attachedToFurniture)
                {
                    var parentFi = li.GetComponentInParent<FurnitureItem>();
                    if (parentFi != null) { lightParentId = parentFi.instanceId; hasParent = true; }
                }
                data.placedLights.Add(new SavedLightData {
                    instanceId       = li.instanceId,
                    parentInstanceId = lightParentId,
                    prefabAssetName  = li.sourceEntry.prefab.name,
                    useLocalTransform = hasParent,
                    position         = li.transform.position,
                    localPosition    = hasParent ? li.transform.localPosition : Vector3.zero,
                    rotation         = li.transform.rotation,
                    localRotation    = hasParent ? li.transform.localRotation : Quaternion.identity,
                    scale            = li.transform.localScale
                });
            }

            // 3. Serialize and save
            string json = JsonUtility.ToJson(data, true);
            File.WriteAllText(jsonPath, json);

            Debug.Log($"[SaveManager] Saved project '{projectName}' to {jsonPath}");
            
            if (savePopupText) savePopupText.text = "Save Completed!";
        }
        catch (Exception e)
        {
            Debug.LogError("Failed to save project data: " + e.Message);
            if (savePopupText) savePopupText.text = "Save Failed!";
        }

        // Hide popup after 2 seconds
        yield return new WaitForSeconds(2f);
        if (savePopupPanel) savePopupPanel.SetActive(false);
    }

    public void LoadProject(string jsonPath)
    {
        if (!File.Exists(jsonPath))
        {
            Debug.LogError($"[SaveManager] Save file not found: {jsonPath}");
            return;
        }

        string json = File.ReadAllText(jsonPath);
        RoomSaveData data = JsonUtility.FromJson<RoomSaveData>(json);

        // 1. Reset Scene
        if (furniturePlacer != null) furniturePlacer.ClearAll();
        var ap = FindObjectOfType<AppliancePlacer>(); if (ap != null) ap.ClearAll();
        var dp = FindObjectOfType<RoomDecorationPlacer>(); if (dp != null) dp.ClearAll();
        var lp = FindObjectOfType<LightPlacer>(); if (lp != null) lp.ClearAll();

        // 2. Rebuild Base
        if (meshBuilder != null && data.baseFloorData != null)
        {
            meshBuilder.Build(data.baseFloorData);
            if (sceneFlowManager != null)
                sceneFlowManager.loadedData = data.baseFloorData;
            
            // 3. Apply Door/Window Mods
            StartCoroutine(ApplyMarkersAfterBuild(data));
        }

        // 4. Apply Textures
        if (textureUIManager != null && meshBuilder != null && meshBuilder.houseContainer != null)
        {
            var r = meshBuilder.houseContainer.GetComponent<Renderer>();
            if (r != null && r.materials.Length >= 3)
            {
                Material[] mats = r.materials;
                mats[0] = FindMaterial(textureUIManager.wallMaterials, data.wallMaterialName) ?? mats[0];
                mats[1] = FindMaterial(textureUIManager.floorMaterials, data.floorMaterialName) ?? mats[1];
                mats[2] = FindMaterial(textureUIManager.ceilingMaterials, data.ceilingMaterialName) ?? mats[2];
                r.materials = mats;
            }
        }

        // 5. Spawn Furniture
        Dictionary<string, Transform> spawnedFurniture = new Dictionary<string, Transform>();
        if (furniturePlacer != null && furniturePlacer.categories != null)
        {
            foreach (var fData in data.placedFurniture)
            {
                FurnitureEntry entry = FindFurnitureByPrefabName(fData.prefabAssetName);
                if (entry != null)
                {
                    furniturePlacer.PlaceDirectly(entry, fData.position, fData.rotation);
                    if (furniturePlacer._placed.Count > 0)
                    {
                        var go = furniturePlacer._placed[furniturePlacer._placed.Count - 1];
                        go.transform.localScale = fData.scale;
                        var fi = go.GetComponent<FurnitureItem>();
                        if (fi != null)
                        {
                            fi.instanceId = fData.instanceId;
                            if (!string.IsNullOrEmpty(fi.instanceId))
                                spawnedFurniture[fi.instanceId] = fi.transform;
                        }
                    }
                } else Debug.LogWarning($"[SaveManager] Furniture prefab not found: {fData.prefabAssetName}");
            }
        }

        // 6. Spawn Appliances
        if (ap != null && ap.categories != null)
        {
            foreach (var aData in data.placedAppliances)
            {
                ApplianceEntry entry = FindApplianceByPrefabName(ap, aData.prefabAssetName);
                if (entry == null) { Debug.LogWarning($"[SaveManager] Appliance prefab not found: {aData.prefabAssetName}"); continue; }
                Transform parent = (!string.IsNullOrEmpty(aData.parentInstanceId) && spawnedFurniture.ContainsKey(aData.parentInstanceId))
                    ? spawnedFurniture[aData.parentInstanceId] : null;
                GameObject go = Instantiate(entry.prefab, aData.position, aData.rotation);
                go.name = entry.label;
                if (parent != null) { go.transform.SetParent(parent, false); go.transform.localPosition = aData.localPosition; go.transform.localRotation = aData.localRotation; }
                else if (ap.applianceContainer != null) go.transform.SetParent(ap.applianceContainer, true);
                go.transform.localScale = aData.scale;
                AddColliderAndItem(go, out Bounds _);
                ApplianceItem item = go.AddComponent<ApplianceItem>();
                item.sourceEntry = entry; item.originalScale = go.transform.localScale;
                item.instanceId = aData.instanceId; item.attachedToFurniture = parent != null;
            }
        }

        // 7. Spawn Decorations
        if (dp != null && dp.categories != null)
        {
            foreach (var dData in data.placedDecorations)
            {
                RoomDecorationEntry entry = FindDecorationByPrefabName(dp, dData.prefabAssetName);
                if (entry == null) { Debug.LogWarning($"[SaveManager] Decoration prefab not found: {dData.prefabAssetName}"); continue; }
                Transform parent = (!string.IsNullOrEmpty(dData.parentInstanceId) && spawnedFurniture.ContainsKey(dData.parentInstanceId))
                    ? spawnedFurniture[dData.parentInstanceId] : null;
                GameObject go = Instantiate(entry.prefab, dData.position, dData.rotation);
                go.name = entry.label;
                if (parent != null) { go.transform.SetParent(parent, false); go.transform.localPosition = dData.localPosition; go.transform.localRotation = dData.localRotation; }
                else if (dp.roomDecorContainer != null) go.transform.SetParent(dp.roomDecorContainer, true);
                go.transform.localScale = dData.scale;
                AddColliderAndItem(go, out Bounds _);
                RoomDecorItem item = go.AddComponent<RoomDecorItem>();
                item.sourceEntry = entry; item.originalScale = go.transform.localScale;
                item.instanceId = dData.instanceId; item.attachedToFurniture = parent != null;
            }
        }

        // 8. Spawn Standard Lights (LightPlacer)
        if (lp != null && lp.categories != null)
        {
            foreach (var lData in data.placedLights)
            {
                LightEntry entry = FindLightByPrefabName(lp, lData.prefabAssetName);
                if (entry == null) { Debug.LogWarning($"[SaveManager] Light prefab not found: {lData.prefabAssetName}"); continue; }
                Transform parent = (!string.IsNullOrEmpty(lData.parentInstanceId) && spawnedFurniture.ContainsKey(lData.parentInstanceId))
                    ? spawnedFurniture[lData.parentInstanceId] : null;
                GameObject go = Instantiate(entry.prefab, lData.position, lData.rotation);
                go.name = entry.label;
                if (parent != null) { go.transform.SetParent(parent, false); go.transform.localPosition = lData.localPosition; go.transform.localRotation = lData.localRotation; }
                else if (lp.lightContainer != null) go.transform.SetParent(lp.lightContainer, true);
                go.transform.localScale = lData.scale;
                AddColliderAndItem(go, out Bounds _);
                LightItem item = go.AddComponent<LightItem>();
                item.sourceEntry = entry; item.originalScale = go.transform.localScale;
                item.instanceId = lData.instanceId; item.attachedToFurniture = parent != null;
            }
        }

        // 9. Spawn Furniture Lights (FurnitureLightMenuUI)
        if (furnitureLightMenuUI != null && furnitureLightMenuUI.categories != null)
        {
            foreach (var flData in data.placedFurnitureLights)
            {
                FurnitureLightEntry entry = FindFurnitureLightByPrefabName(flData.prefabAssetName);
                if (entry == null) { Debug.LogWarning($"[SaveManager] FurnitureLight prefab not found: {flData.prefabAssetName}"); continue; }
                Transform parent = (!string.IsNullOrEmpty(flData.parentInstanceId) && spawnedFurniture.ContainsKey(flData.parentInstanceId))
                    ? spawnedFurniture[flData.parentInstanceId] : null;
                GameObject go = Instantiate(entry.prefab);
                go.name = entry.label;
                if (parent != null)
                {
                    go.transform.SetParent(parent, false);
                    go.transform.localPosition = flData.localPosition;
                    go.transform.localRotation = flData.localRotation;
                }
                go.transform.localScale = flData.scale;
                AddColliderAndItem(go, out Bounds _);
                LightItem item = go.AddComponent<LightItem>();
                item.furnitureLightEntry = entry;
                item.originalScale       = go.transform.localScale;
                item.instanceId          = flData.instanceId;
                item.attachedToFurniture = parent != null;
                item.surface             = LightItem.SurfaceType.Furniture;
            }
        }

        // Transition UI
        if (sceneFlowManager != null)
            sceneFlowManager.ShowHomeSubPanel("editor"); // or model panel
    }

    private IEnumerator ApplyMarkersAfterBuild(RoomSaveData data)
    {
        yield return null; // wait a frame for meshbuilder to finish spawning markers

        foreach (var sw in data.modifiedWindows)
        {
            foreach (var wm in meshBuilder.spawnedMarkers)
            {
                if (Vector3.Distance(new Vector3(sw.worldStartX, 0, sw.worldStartZ), wm.worldA) < 0.1f &&
                    Vector3.Distance(new Vector3(sw.worldEndX, 0, sw.worldEndZ), wm.worldB) < 0.1f)
                {
                    wm.isPlaced      = sw.isPlaced;
                    wm.savedWinWidth = sw.savedWinWidth;
                    meshBuilder.RebuildWindow(wm, sw.currentSill, sw.currentTop, sw.savedWinWidth);
                    // Hide marker quad so it doesn't show as green/blue after load
                    if (sw.isPlaced)
                        foreach (var r in wm.GetComponentsInChildren<Renderer>()) r.enabled = false;
                    break;
                }
            }
        }

        foreach (var sd in data.modifiedDoors)
        {
            foreach (var dm in meshBuilder.spawnedDoorMarkers)
            {
                if (Vector3.Distance(new Vector3(sd.worldStartX, 0, sd.worldStartZ), dm.worldA) < 0.1f &&
                    Vector3.Distance(new Vector3(sd.worldEndX, 0, sd.worldEndZ), dm.worldB) < 0.1f)
                {
                    dm.isPlaced       = sd.isPlaced;
                    dm.savedDoorWidth = sd.savedDoorWidth;
                    meshBuilder.RebuildDoor(dm, sd.doorHeight, sd.savedDoorWidth);
                    // Hide marker quad so it doesn't show as green/blue after load
                    if (sd.isPlaced)
                        foreach (var r in dm.GetComponentsInChildren<Renderer>()) r.enabled = false;
                    break;
                }
            }
        }
    }

    private Material FindMaterial(Material[] array, string matName)
    {
        if (string.IsNullOrEmpty(matName)) return null;
        foreach (var m in array)
        {
            if (m.name.Replace(" (Instance)", "") == matName)
                return m;
        }
        return null;
    }

    // ── Find by prefab asset name ──
    private FurnitureEntry FindFurnitureByPrefabName(string prefabName)
    {
        if (furniturePlacer == null) return null;
        foreach (var cat in furniturePlacer.categories)
            foreach (var e in cat.entries)
                if (e.prefab != null && e.prefab.name == prefabName) return e;
        return null;
    }
    private ApplianceEntry FindApplianceByPrefabName(AppliancePlacer ap, string prefabName)
    {
        if (ap == null) return null;
        // Search main AppliancePlacer catalogue first
        foreach (var cat in ap.categories)
            foreach (var e in cat.entries)
                if (e.prefab != null && e.prefab.name == prefabName) return e;
        // Also search FurnitureApplianceMenuUI catalogue (separate inspector list)
        if (furnitureApplianceMenuUI != null)
            foreach (var cat in furnitureApplianceMenuUI.categories)
                foreach (var e in cat.entries)
                    if (e.prefab != null && e.prefab.name == prefabName) return e;
        return null;
    }
    private RoomDecorationEntry FindDecorationByPrefabName(RoomDecorationPlacer dp, string prefabName)
    {
        if (dp == null) return null;
        // Search main RoomDecorationPlacer catalogue first
        foreach (var cat in dp.categories)
            foreach (var e in cat.entries)
                if (e.prefab != null && e.prefab.name == prefabName) return e;
        // Also search FurnitureDecorationMenu catalogue (separate inspector list)
        if (furnitureDecorationMenu != null)
            foreach (var cat in furnitureDecorationMenu.categories)
                foreach (var e in cat.entries)
                    if (e.prefab != null && e.prefab.name == prefabName) return e;
        return null;
    }
    private LightEntry FindLightByPrefabName(LightPlacer lp, string prefabName)
    {
        if (lp == null) return null;
        foreach (var cat in lp.categories)
            foreach (var e in cat.entries)
                if (e.prefab != null && e.prefab.name == prefabName) return e;
        return null;
    }
    private FurnitureLightEntry FindFurnitureLightByPrefabName(string prefabName)
    {
        if (furnitureLightMenuUI == null) return null;
        foreach (var cat in furnitureLightMenuUI.categories)
            foreach (var e in cat.entries)
                if (e.prefab != null && e.prefab.name == prefabName) return e;
        return null;
    }

    // ── Shared helper: add selection BoxCollider ──
    private static void AddColliderAndItem(GameObject go, out Bounds b)
    {
        var existing = go.GetComponent<Collider>(); if (existing != null) Destroy(existing);
        b = new Bounds(); bool has = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        { if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds); }
        if (has)
        {
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.center = go.transform.InverseTransformPoint(b.center);
            box.size = new Vector3(b.size.x / go.transform.lossyScale.x,
                                   b.size.y / go.transform.lossyScale.y,
                                   b.size.z / go.transform.lossyScale.z);
        }
    }

    // Helper for your Gallery UI
    public List<RoomSaveData> GetSavedProjects()
    {
        List<RoomSaveData> list = new List<RoomSaveData>();
        if (!Directory.Exists(savesDir)) return list;

        string[] files = Directory.GetFiles(savesDir, "*.json");
        foreach (var file in files)
        {
            try {
                string json = File.ReadAllText(file);
                RoomSaveData data = JsonUtility.FromJson<RoomSaveData>(json);
                list.Add(data);
            } catch { }
        }
        
        // Sort newest first
        list.Sort((a, b) => b.timestamp.CompareTo(a.timestamp));
        return list;
    }
}