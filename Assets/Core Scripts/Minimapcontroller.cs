using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Top-down minimap shown in the top-right corner during 3D view.
///
/// Setup in Unity:
/// 1. Create a Camera child of GameManager. Set Projection=Orthographic, Culling Mask
///    to whatever layers you want, Depth > main camera.
///    Create a RenderTexture (e.g. 256x256), assign it to this camera's Target Texture.
/// 2. Create a UI RawImage in the Canvas (top-right corner). Assign the same RenderTexture.
/// 3. Attach this script to GameManager.
/// 4. Wire up all Inspector fields.
///
/// The sonar cone is drawn as a UI mesh fan on top of the minimap RawImage.
/// </summary>
public class MinimapController : MonoBehaviour
{
    [Header("Minimap Camera")]
    public Camera minimapCamera;          // orthographic, looking down
    public float  minimapHeight = 40f;    // how high above ground to place cam
    public float  minimapSize   = 30f;    // orthographic size (world metres visible)

    [Header("Player Reference")]
    public Transform playerTransform;
    public Transform playerCameraBody;    // the camera child (for look direction)

    [Header("Minimap UI")]
    public RawImage  minimapDisplay;      // the UI RawImage showing the minimap
    public RectTransform minimapRect;     // same object or parent rect

    [Header("Player Dot")]
    public RectTransform playerDot;       // small circle UI element
    [Range(4f,20f)]
    public float         dotSize = 8f;

    [Header("Sonar / FOV Cone")]
    public RectTransform sonarCone;       // a UI Image that we'll stretch+rotate
    [Range(30f,120f)]
    public float         fovAngle = 60f;  // player's FOV in degrees
    [Range(20f,100f)]
    public float         coneLength = 45f; // pixels on minimap
    public Color         coneColor = new Color(0.3f,1f,0.5f,0.35f);

    // runtime
    private SonarConeMesh coneMesh;

    // ─────────────────────────────────────────────────────────────────
    void Start()
    {
        if (minimapCamera)
        {
            minimapCamera.orthographic     = true;
            minimapCamera.orthographicSize = minimapSize;
            minimapCamera.transform.localEulerAngles = new Vector3(90,0,0);
        }

        if (playerDot)
        {
            playerDot.sizeDelta = new Vector2(dotSize, dotSize);
            var img = playerDot.GetComponent<Image>();
            if (img) img.color = new Color(1f, 0.2f, 0.2f, 1f);
        }

        if (sonarCone)
        {
            coneMesh = sonarCone.gameObject.AddComponent<SonarConeMesh>();
            coneMesh.Init(fovAngle, coneLength, coneColor);
        }
    }

    // ─────────────────────────────────────────────────────────────────
    void LateUpdate()
    {
        if (playerTransform == null || minimapCamera == null) return;

        // ── Move minimap camera above player ──────────────────────────
        Vector3 p = playerTransform.position;
        minimapCamera.transform.position = new Vector3(p.x, p.y + minimapHeight, p.z);

        // ── Place player dot at centre of minimap display ─────────────
        // Player is always at centre since camera follows player
        if (playerDot && minimapRect)
        {
            playerDot.anchoredPosition = Vector2.zero;

            // Rotate dot arrow to match player Y rotation
            float yaw = playerTransform.eulerAngles.y;
            playerDot.localEulerAngles = new Vector3(0,0,-yaw);
        }

        // ── Update sonar cone rotation ─────────────────────────────────
        if (sonarCone && playerTransform)
        {
            float yaw = playerTransform.eulerAngles.y;
            sonarCone.anchoredPosition = Vector2.zero;
            sonarCone.localEulerAngles = new Vector3(0,0,-yaw);
        }
    }
}

// ── Procedural cone mesh drawn in UI ─────────────────────────────────────────
[RequireComponent(typeof(CanvasRenderer))]
public class SonarConeMesh : Graphic
{
    float fov, length;

    public void Init(float fovDeg, float lengthPx, Color col)
    {
        fov    = fovDeg;
        length = lengthPx;
        color  = col;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (fov <= 0 || length <= 0) return;

        int   segments = 20;
        float halfFov  = fov * 0.5f * Mathf.Deg2Rad;
        // Cone points upward in local space (minimap north = screen up)
        UIVertex vert = UIVertex.simpleVert;
        vert.color = color;

        // Origin vertex
        vert.position = Vector3.zero;
        vh.AddVert(vert);

        for (int i = 0; i <= segments; i++)
        {
            float t     = (float)i / segments;
            float angle = Mathf.Lerp(-halfFov, halfFov, t) - Mathf.PI * 0.5f;
            vert.position = new Vector3(
                Mathf.Cos(angle) * length,
                Mathf.Sin(angle) * length, 0);
            vh.AddVert(vert);
        }

        for (int i = 0; i < segments; i++)
            vh.AddTriangle(0, i+1, i+2);
    }
}