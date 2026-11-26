using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(LineRenderer))]
public class PortalDrawer : MonoBehaviour
{
    [Header("Portal Materials")]
    [Tooltip("متریال UnderlayHole پیکو را اینجا بیندازید")]
    [SerializeField] private Material underlayHoleMaterial;
    [Tooltip("اختیاری: اگر خالی بماند، خودکار یک رنگ آبی نیمه‌شفاف برای حالت کشیدن ساخته می‌شود")]
    [SerializeField] private Material previewMaterial;

    [Header("Drawing Settings")]
    [SerializeField] private LayerMask wallLayer = ~0;
    [SerializeField] private float maxRayDistance = 12f;
    [SerializeField] private float surfaceOffset = 0.008f;
    [SerializeField] private float minPortalSize = 0.08f;

    [Header("Laser & Cursor")]
    [SerializeField] private float laserWidth = 0.006f;
    [SerializeField] private float cursorSize = 0.035f;
    [SerializeField] private Color idleColor = new Color(0.2f, 0.85f, 1f, 0.9f);
    [SerializeField] private Color drawingColor = new Color(0.2f, 1f, 0.5f, 1f);

    [Header("Controller Input")]
    [Tooltip("XRI RightHand Interaction / Activate را انتخاب کنید")]
    [SerializeField] private InputActionReference triggerAction;

    private LineRenderer laserLine;
    private GameObject cursorDot;
    private Material runtimePreviewMat;
    private Material runtimeCursorMat;
    private Material runtimeLaserMat;

    private bool isDrawing;
    private bool wasTriggerPressed;
    private int portalCount;

    private GameObject currentPortal;
    private MeshRenderer currentPortalRenderer;
    private Collider targetWallCollider;
    private Plane wallPlane;
    private Vector3 startPoint;
    private Vector3 wallNormal;
    private Vector3 wallRight;
    private Vector3 wallUp;

    private void Awake()
    {
        SetupLaser();
        SetupCursor();

        if (previewMaterial == null)
        {
            runtimePreviewMat = CreateSafeMaterial(new Color(0f, 0.8f, 1f, 0.45f));
            previewMaterial = runtimePreviewMat;
        }
    }

    private void OnEnable()
    {
        if (triggerAction != null && triggerAction.action != null)
            triggerAction.action.Enable();
    }

    private void OnDestroy()
    {
        if (cursorDot != null) Destroy(cursorDot);
        if (runtimePreviewMat != null) Destroy(runtimePreviewMat);
        if (runtimeCursorMat != null) Destroy(runtimeCursorMat);
        if (runtimeLaserMat != null) Destroy(runtimeLaserMat);
    }

    private void SetupLaser()
    {
        laserLine = GetComponent<LineRenderer>();
        laserLine.positionCount = 2;
        laserLine.useWorldSpace = true;
        laserLine.startWidth = laserWidth;
        laserLine.endWidth = laserWidth * 0.7f;

        if (laserLine.sharedMaterial == null || laserLine.sharedMaterial.name.Contains("Default-Material"))
        {
            runtimeLaserMat = CreateSafeMaterial(idleColor);
            laserLine.sharedMaterial = runtimeLaserMat;
        }
        SetLaserColor(idleColor);
    }

    private void SetupCursor()
    {
        cursorDot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        cursorDot.name = "LaserCursor";
        Destroy(cursorDot.GetComponent<Collider>());
        cursorDot.transform.localScale = Vector3.one * cursorSize;

        runtimeCursorMat = CreateSafeMaterial(Color.white);
        cursorDot.GetComponent<MeshRenderer>().sharedMaterial = runtimeCursorMat;
        cursorDot.SetActive(false);
    }

    private Material CreateSafeMaterial(Color color)
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        Material mat = new Material(shader);
        mat.color = color;
        return mat;
    }

    private void SetLaserColor(Color c)
    {
        laserLine.startColor = c;
        laserLine.endColor = c;
    }

    private void Update()
    {
        bool isPressed = triggerAction != null && triggerAction.action != null && triggerAction.action.IsPressed();
        Ray ray = new Ray(transform.position, transform.forward);

        laserLine.SetPosition(0, ray.origin);

        if (!isDrawing)
        {
            if (Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, wallLayer))
            {
                laserLine.SetPosition(1, hit.point);
                cursorDot.SetActive(true);
                cursorDot.transform.position = hit.point + hit.normal * 0.005f;

                if (isPressed && !wasTriggerPressed)
                {
                    StartDrawing(hit);
                }
            }
            else
            {
                laserLine.SetPosition(1, ray.origin + ray.direction * maxRayDistance);
                cursorDot.SetActive(false);
            }
        }
        else
        {
            if (isPressed)
            {
                UpdateDrawing(ray);
            }
            else
            {
                FinishDrawing();
            }
        }

        wasTriggerPressed = isPressed;
    }

    private void StartDrawing(RaycastHit hit)
    {
        isDrawing = true;
        targetWallCollider = hit.collider;
        startPoint = hit.point;
        wallNormal = hit.normal.normalized;
        wallPlane = new Plane(wallNormal, startPoint);

        // ساخت محورهای افقی و عمودی منطبق بر صفحه همان دیوار
        if (Mathf.Abs(Vector3.Dot(wallNormal, Vector3.up)) < 0.95f)
        {
            wallUp = Vector3.up;
        }
        else
        {
            wallUp = Vector3.ProjectOnPlane(transform.forward, wallNormal).normalized;
            if (wallUp.sqrMagnitude < 0.001f) wallUp = Vector3.forward;
        }
        wallRight = Vector3.Cross(wallUp, wallNormal).normalized;

        // ساخت چهارضلعی پیش‌نمایش
        currentPortal = GameObject.CreatePrimitive(PrimitiveType.Quad);
        currentPortal.name = $"Portal_{portalCount + 1}";
        Destroy(currentPortal.GetComponent<Collider>());

        currentPortalRenderer = currentPortal.GetComponent<MeshRenderer>();
        currentPortalRenderer.sharedMaterial = previewMaterial;

        currentPortal.transform.rotation = Quaternion.LookRotation(-wallNormal, wallUp);
        currentPortal.transform.position = startPoint + wallNormal * GetNextOffset();
        currentPortal.transform.localScale = new Vector3(0.01f, 0.01f, 1f);

        SetLaserColor(drawingColor);
    }

    private void UpdateDrawing(Ray ray)
    {
        Vector3 currentPoint = startPoint;
        bool hasPoint = false;

        // اول بررسی برخورد مستقیم با همان دیوار
        if (Physics.Raycast(ray, out RaycastHit hit, maxRayDistance, wallLayer) && hit.collider == targetWallCollider)
        {
            currentPoint = hit.point;
            hasPoint = true;
        }
        // اگر لیزر کمی از لبه دیوار رد شد، روی صفحه دیوار تصویر و به محدوده دیوار محدود می‌شود
        else if (wallPlane.Raycast(ray, out float enter) && enter > 0f && enter <= maxRayDistance)
        {
            Vector3 planePoint = ray.GetPoint(enter);
            currentPoint = targetWallCollider != null ? targetWallCollider.ClosestPoint(planePoint) : planePoint;
            hasPoint = true;
        }

        if (!hasPoint) return;

        laserLine.SetPosition(1, currentPoint);
        cursorDot.SetActive(true);
        cursorDot.transform.position = currentPoint + wallNormal * 0.005f;

        Vector3 delta = currentPoint - startPoint;
        float width = Mathf.Abs(Vector3.Dot(delta, wallRight));
        float height = Mathf.Abs(Vector3.Dot(delta, wallUp));

        Vector3 center = (startPoint + currentPoint) * 0.5f + wallNormal * GetNextOffset();

        currentPortal.transform.position = center;
        currentPortal.transform.localScale = new Vector3(Mathf.Max(width, 0.01f), Mathf.Max(height, 0.01f), 1f);
    }

    private void FinishDrawing()
    {
        isDrawing = false;
        SetLaserColor(idleColor);

        if (currentPortal == null) return;

        Vector3 scale = currentPortal.transform.localScale;
        if (scale.x < minPortalSize || scale.y < minPortalSize)
        {
            // اگر کاربر فقط یک کلیک لحظه‌ای کرده و مستطیلی نکشیده، حذف شود
            Destroy(currentPortal);
        }
        else
        {
            if (underlayHoleMaterial != null)
                currentPortalRenderer.sharedMaterial = underlayHoleMaterial;

            portalCount++;
        }

        currentPortal = null;
        currentPortalRenderer = null;
        targetWallCollider = null;
    }

    private float GetNextOffset()
    {
        return surfaceOffset + (portalCount % 50) * 0.0005f;
    }
}