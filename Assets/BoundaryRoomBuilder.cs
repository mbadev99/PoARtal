using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

public class BoundaryRoomBuilder : MonoBehaviour
{
    [Header("Room Dimensions")]
    [SerializeField] private float wallHeight = 2.7f;
    [SerializeField] private float wallThickness = 0.1f;

    [Tooltip("افزایش ابعاد اتاق از هر طرف (متر) برای نزدیک شدن مستطیل Play Area به مرز بیرونی باندری")]
    [SerializeField] private float extraExpansion = 0.35f;

    [Header("Fallback Size (اگر باندری ثابت باشد یا خوانده نشود)")]
    [SerializeField] private float fallbackWidth = 3.5f;
    [SerializeField] private float fallbackDepth = 3.5f;

    [Header("Parts & Appearance")]
    [SerializeField] private bool createFloor = true;
    [SerializeField] private bool createCeiling = true;
    [SerializeField] private bool addInteriorLight = true;
    [SerializeField] private Material wallMaterial;
    [SerializeField] private Material floorMaterial;
    [SerializeField] private Material ceilingMaterial;

    private readonly List<XRInputSubsystem> inputSubsystems = new List<XRInputSubsystem>();
    private readonly List<Vector3> boundaryPoints = new List<Vector3>();
    private XRInputSubsystem activeSubsystem;
    private GameObject roomRoot;

    private IEnumerator Start()
    {
        float timeout = 3f;
        bool gotBoundary = false;

        while (timeout > 0f && !gotBoundary)
        {
            gotBoundary = TryReadBoundaryPoints();
            if (!gotBoundary)
            {
                timeout -= Time.deltaTime;
                yield return null;
            }
        }

        if (gotBoundary)
            BuildRoomFromPoints(boundaryPoints);
        else
            BuildFallbackRoom();
    }

    private void OnDestroy()
    {
        if (activeSubsystem != null)
            activeSubsystem.boundaryChanged -= OnBoundaryChanged;
    }

    private void OnBoundaryChanged(XRInputSubsystem subsystem)
    {
        boundaryPoints.Clear();
        if (subsystem.TryGetBoundaryPoints(boundaryPoints) && boundaryPoints.Count >= 3)
        {
            BuildRoomFromPoints(boundaryPoints);
        }
    }

    private bool TryReadBoundaryPoints()
    {
        inputSubsystems.Clear();
        SubsystemManager.GetSubsystems(inputSubsystems);

        foreach (var subsystem in inputSubsystems)
        {
            if (subsystem != null && subsystem.running)
            {
                if (activeSubsystem != subsystem)
                {
                    if (activeSubsystem != null)
                        activeSubsystem.boundaryChanged -= OnBoundaryChanged;
                    activeSubsystem = subsystem;
                    activeSubsystem.boundaryChanged += OnBoundaryChanged;
                }

                boundaryPoints.Clear();
                if (subsystem.TryGetBoundaryPoints(boundaryPoints) && boundaryPoints.Count >= 3)
                {
                    return true;
                }
            }
        }
        return false;
    }

    private void BuildRoomFromPoints(List<Vector3> points)
    {
        float minX = float.MaxValue, maxX = float.MinValue;
        float minZ = float.MaxValue, maxZ = float.MinValue;

        foreach (var p in points)
        {
            if (p.x < minX) minX = p.x;
            if (p.x > maxX) maxX = p.x;
            if (p.z < minZ) minZ = p.z;
            if (p.z > maxZ) maxZ = p.z;
        }

        float width = Mathf.Max(1.2f, (maxX - minX) + extraExpansion * 2f);
        float depth = Mathf.Max(1.2f, (maxZ - minZ) + extraExpansion * 2f);
        Vector3 center = new Vector3((minX + maxX) * 0.5f, 0f, (minZ + maxZ) * 0.5f);

        CreateFourWallRoom(center, width, depth);
    }

    private void BuildFallbackRoom()
    {
        CreateFourWallRoom(Vector3.zero, fallbackWidth, fallbackDepth);
    }

    private void CreateFourWallRoom(Vector3 center, float width, float depth)
    {
        if (roomRoot != null)
            Destroy(roomRoot);

        roomRoot = new GameObject("VirtualRoom");
        roomRoot.transform.SetParent(transform, false);
        roomRoot.transform.localPosition = center;
        roomRoot.transform.localRotation = Quaternion.identity;

        float halfW = width * 0.5f;
        float halfD = depth * 0.5f;
        float halfH = wallHeight * 0.5f;
        float halfT = wallThickness * 0.5f;

        CreatePanel("Wall_Front", new Vector3(0f, halfH, halfD + halfT), new Vector3(width + wallThickness * 2f, wallHeight, wallThickness), wallMaterial);
        CreatePanel("Wall_Back", new Vector3(0f, halfH, -(halfD + halfT)), new Vector3(width + wallThickness * 2f, wallHeight, wallThickness), wallMaterial);
        CreatePanel("Wall_Right", new Vector3(halfW + halfT, halfH, 0f), new Vector3(wallThickness, wallHeight, depth), wallMaterial);
        CreatePanel("Wall_Left", new Vector3(-(halfW + halfT), halfH, 0f), new Vector3(wallThickness, wallHeight, depth), wallMaterial);

        if (createFloor)
            CreatePanel("Floor", new Vector3(0f, -halfT, 0f), new Vector3(width, wallThickness, depth), floorMaterial != null ? floorMaterial : wallMaterial);

        if (createCeiling)
            CreatePanel("Ceiling", new Vector3(0f, wallHeight + halfT, 0f), new Vector3(width, wallThickness, depth), ceilingMaterial != null ? ceilingMaterial : wallMaterial);

        if (addInteriorLight)
        {
            GameObject lightObj = new GameObject("RoomLight");
            lightObj.transform.SetParent(roomRoot.transform, false);
            lightObj.transform.localPosition = new Vector3(0f, wallHeight - 0.3f, 0f);
            Light pointLight = lightObj.AddComponent<Light>();
            pointLight.type = LightType.Point;
            pointLight.range = Mathf.Max(width, depth, wallHeight) * 2.5f;
            pointLight.intensity = 1.6f;
            pointLight.shadows = LightShadows.None;
        }
    }

    private void CreatePanel(string panelName, Vector3 localPos, Vector3 scale, Material mat)
    {
        GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        panel.name = panelName;
        panel.transform.SetParent(roomRoot.transform, false);
        panel.transform.localPosition = localPos;
        panel.transform.localRotation = Quaternion.identity;
        panel.transform.localScale = scale;

        if (mat != null)
            panel.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }
}