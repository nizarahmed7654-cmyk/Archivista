using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class TextureUIManager : MonoBehaviour
{
    [Header("Main Menu UI")]
    public Button openMenuButton;
    public GameObject textureMenuPanel;

    [Header("Category Headers & Containers")]
    public Button floorHeaderBtn;
    public GameObject floorContainer;
    public Button wallHeaderBtn;
    public GameObject wallContainer;
    public Button ceilingHeaderBtn;
    public GameObject ceilingContainer;

    [Header("Prefab & Target")]
    public GameObject textureItemPrefab;
    public GameObject houseContainer;

    [Header("Player Controller (To Pause)")]
    public MonoBehaviour playerMovementScript; // <--- Drag your Player Script here

    [Header("Materials Lists")]
    public Material[] floorMaterials;
    public Material[] wallMaterials;
    public Material[] ceilingMaterials;

    [Header("Rooms Section")]
    public TMP_Dropdown    roomDropdown;         // dropdown for Global vs Rooms
    public GameObject      noRoomsPlaceholder;   // "No rooms defined yet" panel
    public MeshBuilder     meshBuilder;          // to call SetRoomMaterial()
    public SceneFlowManager sceneFlowManager;    // to read loadedData.rooms[]

    void Start()
    {
        textureMenuPanel.SetActive(false);
        openMenuButton.onClick.AddListener(() =>
        {
            bool open = !textureMenuPanel.activeSelf;
            textureMenuPanel.SetActive(open);
            if (open) PopulateDropdown(); // always rebuild when menu opens
        });
        
        floorHeaderBtn.onClick.AddListener(() => floorContainer.SetActive(!floorContainer.activeSelf));
        wallHeaderBtn.onClick.AddListener(() => wallContainer.SetActive(!wallContainer.activeSelf));
        ceilingHeaderBtn.onClick.AddListener(() => ceilingContainer.SetActive(!ceilingContainer.activeSelf));

        // Fixed Indices: 0 = Wall, 1 = Floor, 2 = Ceiling
        Populate(wallMaterials, wallContainer, 0);
        Populate(floorMaterials, floorContainer, 1);
        Populate(ceilingMaterials, ceilingContainer, 2); 
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            bool isLocked = (Cursor.lockState == CursorLockMode.Locked);
            
            Cursor.lockState = isLocked ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = isLocked;

            // Freezes the player camera when the menu is open
            if (playerMovementScript != null)
            {
                playerMovementScript.enabled = !isLocked; 
            }
        }
    }

    void Populate(Material[] mats, GameObject container, int index)
    {
        foreach (Material mat in mats)
        {
            GameObject item = Instantiate(textureItemPrefab, container.transform);
            
            TextMeshProUGUI nameLabel = item.GetComponentInChildren<TextMeshProUGUI>();
            if (nameLabel != null) nameLabel.text = mat.name;

            RawImage img = item.GetComponentInChildren<RawImage>();
            if (img != null) 
            {
                if (mat.mainTexture != null) img.texture = mat.mainTexture;
            }

            Button btn = item.GetComponent<Button>();
            if (btn != null)
            {
                btn.onClick.AddListener(() => 
                {
                    bool isGlobal = true;
                    string roomName = "";
                    if (roomDropdown != null && roomDropdown.gameObject.activeSelf)
                    {
                        if (roomDropdown.value > 0)
                        {
                            isGlobal = false;
                            roomName = roomDropdown.options[roomDropdown.value].text;
                        }
                    }

                    if (isGlobal)
                    {
                        if (houseContainer != null)
                        {
                            Renderer r = houseContainer.GetComponent<Renderer>();
                            if (r != null && r.materials.Length > index)
                            {
                                Material[] m = r.materials;
                                m[index] = mat;
                                r.materials = m;
                            }
                        }
                    }
                    else
                    {
                        if (meshBuilder != null)
                            meshBuilder.SetRoomMaterial(roomName, index, mat);
                        
                        // Save the material name in RoomData
                        if (sceneFlowManager != null && sceneFlowManager.loadedData != null && sceneFlowManager.loadedData.rooms != null)
                        {
                            foreach (var room in sceneFlowManager.loadedData.rooms)
                            {
                                if (room != null && room.roomName == roomName)
                                {
                                    if (index == 0) room.wallMatName = mat.name;
                                    else if (index == 1) room.floorMatName = mat.name;
                                    else if (index == 2) room.ceilingMatName = mat.name;
                                    break;
                                }
                            }
                        }
                    }
                });
            }
        }
    }

    // ── Rooms Dropdown ───────────────────────────────────────────────────────

    public void PopulateDropdown()
    {
        var rooms = sceneFlowManager?.loadedData?.rooms;
        bool hasRooms = false;
        
        if (rooms != null)
        {
            foreach (var r in rooms) if (r != null) { hasRooms = true; break; }
        }

        if (noRoomsPlaceholder) noRoomsPlaceholder.SetActive(!hasRooms);
        if (roomDropdown)
        {
            roomDropdown.gameObject.SetActive(hasRooms);
            if (!hasRooms) return;

            roomDropdown.ClearOptions();
            var options = new System.Collections.Generic.List<string>();
            options.Add("Global House"); // Index 0
            
            foreach (var room in rooms)
            {
                if (room == null) continue;
                options.Add(room.roomName);
            }
            roomDropdown.AddOptions(options);
            roomDropdown.value = 0; // Default to Global
            roomDropdown.RefreshShownValue();
        }
    }
}