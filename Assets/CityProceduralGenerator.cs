using UnityEngine;
using DeskCity.Core;

#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

public class CityProceduralGenerator : MonoBehaviour
{
    public enum GeneratorState
    {
        Scanning,
        Printing,
        Finished
    }

    [Header("디오라마 배치 설정")]
    public GameObject[] buildingPrefabs; 
    public int gridX = 4;                
    public int gridZ = 4;                
    public float spacing = 0.065f; // Miniature scale (6.5cm spacing, total 19.5cm grid)

    [Header("실시간 동적 제어 (0.0 ~ 1.0)")]
    [Range(0f, 1f)] public float deskClutter = 0f; 
    
    private GeneratorState currentState = GeneratorState.Scanning;
    private GameObject[,] spawnedBuildings;
    private Vector3[,] originalLocalPositions;
    private Vector3[,] originalScales;
    
    private float printingProgress = 0f;
    private float printSpeed = 0.5f; // 2 seconds to full build

    // ── WebXR JS Imports (WebGL only) ─────────────────────────────────────
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void WebXR_SetStatus(string message);
#else
    private static void WebXR_SetStatus(string message)
    {
        Debug.Log("[WebXR AR Placer] SetStatus: " + message);
    }
#endif

    void Start()
    {
        // 1. Programmatically lock spacing for miniature scale
        spacing = 0.065f;

        // 2. Set Diorama_Base scale to absolute miniature size of 26cm
        Transform dioramaBase = transform.Find("Diorama_Base");
        if (dioramaBase != null)
        {
            dioramaBase.localScale = new Vector3(0.26f, 0.01f, 0.26f);
            dioramaBase.localPosition = new Vector3(0f, -0.005f, 0f); // Top surface at local y=0
        }

        deskClutter = 0f;
        GenerateDiorama();
        Update3DPrintingEffect();
        WebXR_SetStatus("SCANNING ENVIRONMENT...");
    }

    void Update()
    {
        // 1. 상태 업데이트
        if (Application.isPlaying)
        {
            // DeskAnalyzer가 평면을 인식하여 Clutter 값이 변경되면 (바닥 감지 완료 상태)
            if (currentState == GeneratorState.Scanning && DeskAnalyzer.Instance != null && DeskAnalyzer.Instance.Clutter > 0f)
            {
                // 화면 터치 또는 마우스 클릭 시 프린팅 시작
                if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began)
                {
                    StartPrinting();
                }
                else if (Input.GetMouseButtonDown(0))
                {
                    StartPrinting();
                }
            }
        }

        // 2. 상태별 비주얼 업데이트
        switch (currentState)
        {
            case GeneratorState.Scanning:
                Update3DPrintingEffect();
                break;
                
            case GeneratorState.Printing:
                printingProgress += printSpeed * Time.deltaTime;
                if (printingProgress >= 1f)
                {
                    printingProgress = 1f;
                    currentState = GeneratorState.Finished;
                    WebXR_SetStatus("Build Completed!");
                }
                deskClutter = printingProgress;
                Update3DPrintingEffect();
                break;
                
            case GeneratorState.Finished:
                // 완료 상태에서는 실시간 DeskAnalyzer Clutter 데이터 연동 가능
                if (Application.isPlaying && DeskAnalyzer.Instance != null)
                {
                    deskClutter = DeskAnalyzer.Instance.Clutter;
                }
                Update3DPrintingEffect();
                break;
        }
    }

    public void StartPrinting()
    {
        if (currentState == GeneratorState.Scanning)
        {
            currentState = GeneratorState.Printing;
            printingProgress = 0f;
            WebXR_SetStatus("PRINTING DIORAMA...");
        }
    }

    public void GenerateDiorama()
    {
        // 기존 생성된 건물 오브젝트들 정리 (Diorama_Base 제외)
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform child = transform.GetChild(i);
            if (child.name != "Diorama_Base")
            {
                if (Application.isPlaying)
                    Destroy(child.gameObject);
                else
                    DestroyImmediate(child.gameObject);
            }
        }

        spawnedBuildings = new GameObject[gridX, gridZ];
        originalLocalPositions = new Vector3[gridX, gridZ];
        originalScales = new Vector3[gridX, gridZ];

        if (buildingPrefabs == null || buildingPrefabs.Length == 0) return;

        Vector3 centerOffset = new Vector3((gridX - 1) * spacing * 0.5f, 0, (gridZ - 1) * spacing * 0.5f);

        for (int x = 0; x < gridX; x++)
        {
            for (int z = 0; z < gridZ; z++)
            {
                GameObject randomPrefab = buildingPrefabs[Random.Range(0, buildingPrefabs.Length)];
                if (randomPrefab == null) continue;

                Vector3 localPos = new Vector3(x * spacing, 0, z * spacing) - centerOffset;
                
                GameObject newBuilding = Instantiate(randomPrefab, transform);
                newBuilding.transform.localPosition = localPos;
                newBuilding.transform.localRotation = Quaternion.identity;
                
                spawnedBuildings[x, z] = newBuilding;
                originalLocalPositions[x, z] = localPos;
                originalScales[x, z] = randomPrefab.transform.localScale;

                // 시작할 때는 deskClutter의 상태(최소 0.01f 이상)에 맞춰 3D 형태로 서 있도록 설정
                float initialHeightProgress = Mathf.Max(0.01f, deskClutter);
                newBuilding.transform.localScale = new Vector3(originalScales[x, z].x, originalScales[x, z].y * initialHeightProgress, originalScales[x, z].z);
                float yOffset = (originalScales[x, z].y * initialHeightProgress) * 0.5f;
                newBuilding.transform.localPosition = new Vector3(localPos.x, localPos.y + yOffset, localPos.z);
            }
        }
    }

    void Update3DPrintingEffect()
    {
        if (spawnedBuildings == null) return;

        for (int x = 0; x < gridX; x++)
        {
            for (int z = 0; z < gridZ; z++)
            {
                if (spawnedBuildings[x, z] == null) continue;

                Vector3 origScale = originalScales[x, z];
                Vector3 origLocalPos = originalLocalPositions[x, z];

                // 3D printing wave effect based on grid positions (sequential delay from corner to corner)
                float delay = (float)(x + z) / (float)(gridX + gridZ - 2) * 0.4f; // Delay offset between 0.0 and 0.4
                float buildingClutter = Mathf.Clamp01((deskClutter - delay) / 0.6f); // Rest scale finishes in 0.6 progress
                float currentHeightProgress = Mathf.Max(0.01f, buildingClutter); 
                
                // Scale Y-axis
                spawnedBuildings[x, z].transform.localScale = new Vector3(origScale.x, origScale.y * currentHeightProgress, origScale.z);
                
                // Adjust position relative to pivot (bottom face snaps to local ground plane y=0)
                float yOffset = (origScale.y * currentHeightProgress) * 0.5f;
                spawnedBuildings[x, z].transform.localPosition = new Vector3(origLocalPos.x, origLocalPos.y + yOffset, origLocalPos.z);
            }
        }
    }
}