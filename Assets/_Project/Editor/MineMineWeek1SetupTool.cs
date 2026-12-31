using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// 1주차 플레이 가능한 Game.unity를 메뉴 한 번으로 구성하는 에디터 세팅 툴.
/// 여러 번 실행해도 기존 에셋·씬 오브젝트를 이름으로 찾아 재사용하므로 자산이 중복 생성되지 않는다.
/// </summary>
public static class MineMineWeek1SetupTool
{
    private const string RootFolder = "Assets/_Project";
    private const string TempSpriteFolder = RootFolder + "/Art/Sprites/Temp";
    private const string ConfigFolder = RootFolder + "/ScriptableObjects/Config";
    private const string OreFolder = RootFolder + "/ScriptableObjects/Ores";
    private const string ZoneFolder = RootFolder + "/ScriptableObjects/Zones";
    private const string OrePrefabFolder = RootFolder + "/Prefabs/Ores";
    private const string PickupPrefabFolder = RootFolder + "/Prefabs/Pickups";
    private const string SceneFolder = RootFolder + "/Scenes";

    private const string OreSquareSpritePath = TempSpriteFolder + "/TempOreSquare.png";
    private const string CursorRingSpritePath = TempSpriteFolder + "/TempCursorRing.png";

    private const string ConfigAssetPath = ConfigFolder + "/MineConfig.asset";
    private const string OreDataAssetPath = OreFolder + "/OreData_Test.asset";
    private const string ZoneAssetPath = ZoneFolder + "/MineZone_StoneMine.asset";
    private const string OrePrefabPath = OrePrefabFolder + "/Ore.prefab";
    private const string PickupPrefabPath = PickupPrefabFolder + "/Pickup.prefab";
    private const string GameScenePath = SceneFolder + "/Game.unity";

    // 두 스프라이트 모두 월드 지름이 정확히 1.0 유닛이 되도록 픽셀 크기와 PPU를 같게 맞춘다.
    // 커서는 이 1유닛 링을 지름 = 반경 * 2로 확대하므로 링의 시각 크기와 판정 반경이 일치한다.
    private const int OreSquareSize = 32;
    private const int OreSquarePixelsPerUnit = 32;
    private const int CursorRingSize = 64;
    private const int CursorRingPixelsPerUnit = 64;

    private const string SpriteDefaultShaderName = "Sprites/Default";
    private const string SpriteDefaultMaterialName = "Sprites-Default.mat";

    private const float CameraOrthographicSize = 5.4f;

    private static int s_CreatedAssetCount;
    private static int s_ReusedAssetCount;
    private static int s_MissingPropertyCount;

    [MenuItem("MineMine/Setup Week 1 Scene")]
    public static void SetupWeek1Scene()
    {
        // Play 중에는 씬·에셋 저장이 런타임 상태와 얽히므로 먼저 막는다.
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("MineMine Setup", "Play 모드를 끝낸 뒤 다시 실행하세요.", "OK");
            return;
        }

        s_CreatedAssetCount = 0;
        s_ReusedAssetCount = 0;
        s_MissingPropertyCount = 0;

        // 씬을 갈아 끼우기 전에 사용자가 저장할 기회를 먼저 준다. 취소하면 아무것도 바꾸지 않는다.
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.Log("[MineMineSetup] 씬 저장 취소로 세팅을 중단했습니다.");
            return;
        }

        try
        {
            RunSetup();
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorUtility.DisplayDialog(
                "MineMine Setup Failed",
                "세팅 중 예외가 발생했습니다. Console의 오류 내용을 확인하세요.\n\n" + exception.Message,
                "OK");
        }
    }

    private static void RunSetup()
    {
        EnsureFolders();

        Sprite oreSquare = EnsureSprite(OreSquareSpritePath, OreSquareSize, OreSquarePixelsPerUnit, CreateOreSquarePixels(OreSquareSize));
        if (oreSquare == null)
        {
            ShowFailure("임시 광석 스프라이트를 만들지 못했습니다.");
            return;
        }

        Sprite cursorRing = EnsureSprite(CursorRingSpritePath, CursorRingSize, CursorRingPixelsPerUnit, CreateCursorRingPixels(CursorRingSize));
        if (cursorRing == null)
        {
            ShowFailure("임시 커서 링 스프라이트를 만들지 못했습니다.");
            return;
        }

        MineConfigSO config = EnsureMineConfig();
        OreDataSO oreData = EnsureOreData(oreSquare);
        MineZoneSO zone = EnsureZone(oreData);
        if (config == null || oreData == null || zone == null)
        {
            ShowFailure("ScriptableObject 에셋을 만들지 못했습니다. Console의 오류를 확인하세요.");
            return;
        }

        AssetDatabase.SaveAssets();

        Scene scene = OpenOrCreateGameScene();

        // 프리팹은 지금 연 Game.unity 안에 임시 오브젝트를 만들었다가 저장 직후 파괴한다.
        // 이 시점에는 다른 씬에 손대지 않으므로 사용자가 작업하던 씬이 더러워지지 않는다.
        OreView oreViewPrefab = EnsureOrePrefab(oreSquare);
        OrePickupView pickupViewPrefab = EnsurePickupPrefab(oreSquare);
        if (oreViewPrefab == null || pickupViewPrefab == null)
        {
            ShowFailure("광석 또는 픽업 프리팹을 만들지 못했습니다. Console의 오류를 확인하세요.");
            return;
        }

        ConfigureGameScene(scene, config, oreData, oreViewPrefab, pickupViewPrefab, oreSquare, cursorRing);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene, GameScenePath))
        {
            ShowFailure("Game.unity 씬을 저장하지 못했습니다.");
            return;
        }

        AssetDatabase.Refresh();
        SceneAsset sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(GameScenePath);
        if (sceneAsset != null)
        {
            EditorGUIUtility.PingObject(sceneAsset);
            Selection.activeObject = sceneAsset;
        }

        string message = "Week 1 세팅을 완료했습니다.\n\n"
            + "- 새로 만든 항목: " + s_CreatedAssetCount + "개\n"
            + "- 기존에서 재사용한 항목: " + s_ReusedAssetCount + "개\n"
            + "- 씬: " + GameScenePath + "\n\n"
            + "Game.unity를 열고 Play를 눌러 확인하세요.";
        if (s_MissingPropertyCount > 0)
        {
            message += "\n\n주의: 연결하지 못한 Inspector 필드가 " + s_MissingPropertyCount
                + "개 있습니다. Console의 [MineMineSetup] 경고를 확인하세요.";
        }

        EditorUtility.DisplayDialog("MineMine Setup Complete", message, "OK");
    }

    private static void ShowFailure(string message)
    {
        Debug.LogError("[MineMineSetup] " + message);
        EditorUtility.DisplayDialog("MineMine Setup Failed", message, "OK");
    }

    // ---------------------------------------------------------------------
    // 폴더
    // ---------------------------------------------------------------------

    private static void EnsureFolders()
    {
        EnsureFolder(TempSpriteFolder);
        EnsureFolder(ConfigFolder);
        EnsureFolder(OreFolder);
        EnsureFolder(ZoneFolder);
        EnsureFolder(OrePrefabFolder);
        EnsureFolder(PickupPrefabFolder);
        EnsureFolder(SceneFolder);
    }

    private static void EnsureFolder(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath))
        {
            return;
        }

        // 상위 폴더부터 한 단계씩 만들어야 AssetDatabase.CreateFolder가 실패하지 않는다.
        string[] parts = folderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }

            current = next;
        }
    }

    // ---------------------------------------------------------------------
    // 임시 픽셀 스프라이트
    // ---------------------------------------------------------------------

    private static Sprite EnsureSprite(string assetPath, int size, int pixelsPerUnit, Color32[] pixels)
    {
        string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
        if (!File.Exists(fullPath))
        {
            Texture2D generated = new Texture2D(size, size, TextureFormat.RGBA32, false);
            try
            {
                generated.SetPixels32(pixels);
                generated.Apply();
                byte[] png = generated.EncodeToPNG();
                if (png == null || png.Length == 0)
                {
                    throw new InvalidOperationException("PNG 인코딩 결과가 비어 있습니다: " + assetPath);
                }

                Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
                File.WriteAllBytes(fullPath, png);
            }
            finally
            {
                Object.DestroyImmediate(generated);
            }

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            s_CreatedAssetCount++;
            // 새로 가져온 텍스처는 프로젝트 기본 Import 값으로 들어오므로 픽셀 아트 설정을 명시한다.
            ConfigureTextureImporter(assetPath, pixelsPerUnit);
        }
        else
        {
            s_ReusedAssetCount++;
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath) == null)
            {
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            }

            // 파일은 있는데 Sprite 타입으로 읽히지 않을 때만 Import 설정을 고친다.
            if (AssetDatabase.LoadAssetAtPath<Sprite>(assetPath) == null)
            {
                ConfigureTextureImporter(assetPath, pixelsPerUnit);
            }
        }

        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        if (sprite == null)
        {
            Debug.LogError("[MineMineSetup] '" + assetPath + "'를 Sprite로 불러오지 못했습니다. Texture Import 설정을 확인하세요.");
        }

        return sprite;
    }

    private static void ConfigureTextureImporter(string assetPath, int pixelsPerUnit)
    {
        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning("[MineMineSetup] '" + assetPath + "'의 TextureImporter를 찾지 못해 Import 설정을 바꾸지 못했습니다.");
            return;
        }

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = pixelsPerUnit;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.SaveAndReimport();
    }

    private static Color32[] CreateOreSquarePixels(int size)
    {
        // 흰 사각형에 1px 어두운 테두리를 둬서 서로 붙은 광석도 경계가 보이게 한다.
        Color32 fill = new Color32(255, 255, 255, 255);
        Color32 border = new Color32(176, 186, 204, 255);
        Color32 corner = new Color32(132, 142, 160, 255);
        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool isEdgeX = x == 0 || x == size - 1;
                bool isEdgeY = y == 0 || y == size - 1;
                Color32 color = fill;
                if (isEdgeX && isEdgeY)
                {
                    color = corner;
                }
                else if (isEdgeX || isEdgeY)
                {
                    color = border;
                }

                pixels[y * size + x] = color;
            }
        }

        return pixels;
    }

    private static Color32[] CreateCursorRingPixels(int size)
    {
        // 안쪽은 투명하고 바깥 끝이 이미지 가장자리에 닿는 2~3px 두께의 링.
        // 스프라이트가 1.0 유닛 지름이므로 링 바깥 지름이 곧 판정 지름이 된다.
        Color32[] pixels = new Color32[size * size];
        Color32 transparent = new Color32(0, 0, 0, 0);
        float center = size * 0.5f;
        float outerEdge = size * 0.5f;
        float innerEdge = size * 0.5f - 3.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - center;
                float dy = y + 0.5f - center;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                // 안팎 가장자리 0.5px만 부드럽게 깎아 Point 필터에서도 계단이 덜 보이게 한다.
                float coverage = Mathf.Clamp01(outerEdge - distance) * Mathf.Clamp01(distance - innerEdge);
                if (coverage <= 0f)
                {
                    pixels[y * size + x] = transparent;
                    continue;
                }

                pixels[y * size + x] = new Color32(255, 240, 160, (byte)Mathf.RoundToInt(coverage * 255f));
            }
        }

        return pixels;
    }

    // ---------------------------------------------------------------------
    // ScriptableObject 에셋
    // ---------------------------------------------------------------------

    private static MineConfigSO EnsureMineConfig()
    {
        MineConfigSO config = AssetDatabase.LoadAssetAtPath<MineConfigSO>(ConfigAssetPath);
        if (config != null)
        {
            // 기존 설정 에셋은 밸런스 조정 값이 들어 있을 수 있으므로 그대로 쓴다.
            s_ReusedAssetCount++;
            return config;
        }

        config = ScriptableObject.CreateInstance<MineConfigSO>();
        AssetDatabase.CreateAsset(config, ConfigAssetPath);

        SerializedObject so = new SerializedObject(config);
        SetFloat(so, "_baseMiningRadius", 1.5f);
        SetFloat(so, "_minMiningRadius", 0.8f);
        SetFloat(so, "_tickInterval", 0.25f);
        SetInt(so, "_baseTickDamage", 1);
        SetFloat(so, "_touchOffsetY", 1.2f);
        SetInt(so, "_defaultOreCount", 100);
        SetFloat(so, "_runDurationSeconds", 10f);
        SetFloat(so, "_rareOreEventChancePerRun", 0.01f);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(config);

        s_CreatedAssetCount++;
        return config;
    }

    private static OreDataSO EnsureOreData(Sprite oreSprite)
    {
        OreDataSO oreData = AssetDatabase.LoadAssetAtPath<OreDataSO>(OreDataAssetPath);
        bool isNew = oreData == null;
        if (isNew)
        {
            oreData = ScriptableObject.CreateInstance<OreDataSO>();
            AssetDatabase.CreateAsset(oreData, OreDataAssetPath);
        }

        SerializedObject so = new SerializedObject(oreData);
        if (isNew)
        {
            SetString(so, "_id", "stone_test");
            SetString(so, "_displayName", "Stone");
            SetInt(so, "_maxHp", 3);
            SetInt(so, "_value", 1);
            SetFloat(so, "_spawnWeight", 1f);
        }

        // 기존 에셋은 밸런스 값을 덮어쓰지 않고, 비어 있는 스프라이트만 채운다.
        SerializedProperty spriteProperty = so.FindProperty("_sprite");
        if (spriteProperty == null)
        {
            WarnMissingProperty(so, "_sprite");
        }
        else if (spriteProperty.objectReferenceValue == null)
        {
            spriteProperty.objectReferenceValue = oreSprite;
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(oreData);
        CountAsset(isNew);
        return oreData;
    }

    private static MineZoneSO EnsureZone(OreDataSO oreData)
    {
        MineZoneSO zone = AssetDatabase.LoadAssetAtPath<MineZoneSO>(ZoneAssetPath);
        bool isNew = zone == null;
        if (isNew)
        {
            zone = ScriptableObject.CreateInstance<MineZoneSO>();
            AssetDatabase.CreateAsset(zone, ZoneAssetPath);
        }

        SerializedObject so = new SerializedObject(zone);
        if (isNew)
        {
            SetString(so, "_zoneId", "stone_mine");
            SetString(so, "_zoneName", "Stone Mine");
        }

        // 이미 다른 광석이 연결된 기존 에셋은 건드리지 않고, 비어 있을 때만 테스트 광석을 넣는다.
        SerializedProperty regularOres = so.FindProperty("_regularOres");
        if (regularOres == null || !regularOres.isArray)
        {
            WarnMissingProperty(so, "_regularOres");
        }
        else if (!HasAnyReference(regularOres))
        {
            regularOres.arraySize = 1;
            regularOres.GetArrayElementAtIndex(0).objectReferenceValue = oreData;
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(zone);
        CountAsset(isNew);
        return zone;
    }

    private static bool HasAnyReference(SerializedProperty arrayProperty)
    {
        for (int i = 0; i < arrayProperty.arraySize; i++)
        {
            if (arrayProperty.GetArrayElementAtIndex(i).objectReferenceValue != null)
            {
                return true;
            }
        }

        return false;
    }

    private static void CountAsset(bool isNew)
    {
        if (isNew)
        {
            s_CreatedAssetCount++;
        }
        else
        {
            s_ReusedAssetCount++;
        }
    }

    // ---------------------------------------------------------------------
    // 프리팹
    // ---------------------------------------------------------------------

    private static OreView EnsureOrePrefab(Sprite oreSprite)
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(OrePrefabPath);
        if (existing == null)
        {
            GameObject temp = new GameObject("Ore");
            try
            {
                ConfigureOrePrefabRoot(temp, oreSprite);
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, OrePrefabPath);
                if (saved == null)
                {
                    Debug.LogError("[MineMineSetup] Ore.prefab 저장에 실패했습니다.");
                    return null;
                }

                existing = saved;
                s_CreatedAssetCount++;
            }
            finally
            {
                Object.DestroyImmediate(temp);
            }
        }
        else
        {
            s_ReusedAssetCount++;
            if (NeedsOrePrefabRepair(existing))
            {
                existing = RepairOrePrefab(oreSprite);
            }
        }

        OreView view = existing != null ? existing.GetComponent<OreView>() : null;
        if (view == null)
        {
            Debug.LogError("[MineMineSetup] Ore.prefab에서 OreView 컴포넌트를 찾지 못했습니다.");
        }

        return view;
    }

    private static bool NeedsOrePrefabRepair(GameObject prefabRoot)
    {
        SpriteRenderer renderer = prefabRoot.GetComponent<SpriteRenderer>();
        OreView view = prefabRoot.GetComponent<OreView>();
        if (renderer == null || renderer.sprite == null || view == null)
        {
            return true;
        }

        SerializedObject so = new SerializedObject(view);
        SerializedProperty property = so.FindProperty("_spriteRenderer");
        return property == null || property.objectReferenceValue == null;
    }

    private static GameObject RepairOrePrefab(Sprite oreSprite)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(OrePrefabPath);
        try
        {
            ConfigureOrePrefabRoot(contents, oreSprite);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(contents, OrePrefabPath);
            Debug.Log("[MineMineSetup] 기존 Ore.prefab의 빠진 컴포넌트·참조를 보완했습니다.");
            return saved;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static void ConfigureOrePrefabRoot(GameObject root, Sprite oreSprite)
    {
        SpriteRenderer renderer = GetOrAddComponent<SpriteRenderer>(root);
        renderer.sprite = oreSprite;
        renderer.color = Color.white;
        renderer.sortingOrder = 0;

        OreView view = GetOrAddComponent<OreView>(root);
        SerializedObject so = new SerializedObject(view);
        SetObjectReference(so, "_spriteRenderer", renderer);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static OrePickupView EnsurePickupPrefab(Sprite oreSprite)
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PickupPrefabPath);
        if (existing == null)
        {
            GameObject temp = new GameObject("Pickup");
            try
            {
                ConfigurePickupPrefabRoot(temp, oreSprite);
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, PickupPrefabPath);
                if (saved == null)
                {
                    Debug.LogError("[MineMineSetup] Pickup.prefab 저장에 실패했습니다.");
                    return null;
                }

                existing = saved;
                s_CreatedAssetCount++;
            }
            finally
            {
                Object.DestroyImmediate(temp);
            }
        }
        else
        {
            s_ReusedAssetCount++;
            if (NeedsPickupPrefabRepair(existing))
            {
                existing = RepairPickupPrefab(oreSprite);
            }
        }

        OrePickupView view = existing != null ? existing.GetComponent<OrePickupView>() : null;
        if (view == null)
        {
            Debug.LogError("[MineMineSetup] Pickup.prefab에서 OrePickupView 컴포넌트를 찾지 못했습니다.");
        }

        return view;
    }

    private static bool NeedsPickupPrefabRepair(GameObject prefabRoot)
    {
        SpriteRenderer renderer = prefabRoot.GetComponent<SpriteRenderer>();
        OrePickupView view = prefabRoot.GetComponent<OrePickupView>();
        if (renderer == null || renderer.sprite == null || view == null)
        {
            return true;
        }

        SerializedObject so = new SerializedObject(view);
        SerializedProperty property = so.FindProperty("_spriteRenderer");
        return property == null || property.objectReferenceValue == null;
    }

    private static GameObject RepairPickupPrefab(Sprite oreSprite)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(PickupPrefabPath);
        try
        {
            ConfigurePickupPrefabRoot(contents, oreSprite);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(contents, PickupPrefabPath);
            Debug.Log("[MineMineSetup] 기존 Pickup.prefab의 빠진 컴포넌트·참조를 보완했습니다.");
            return saved;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static void ConfigurePickupPrefabRoot(GameObject root, Sprite oreSprite)
    {
        SpriteRenderer renderer = GetOrAddComponent<SpriteRenderer>(root);
        renderer.sprite = oreSprite;
        // 광석과 구분되도록 밝은 금색으로 물들이고 광석보다 작게 줄인다.
        renderer.color = new Color(1f, 0.84f, 0.25f, 1f);
        renderer.sortingOrder = 5;
        root.transform.localScale = Vector3.one * 0.35f;

        OrePickupView view = GetOrAddComponent<OrePickupView>(root);
        SerializedObject so = new SerializedObject(view);
        SetObjectReference(so, "_spriteRenderer", renderer);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------------------------------------------------------------------
    // Game.unity 씬
    // ---------------------------------------------------------------------

    private static Scene OpenOrCreateGameScene()
    {
        string fullPath = Path.Combine(Directory.GetCurrentDirectory(), GameScenePath);
        if (File.Exists(fullPath))
        {
            return EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        }

        return EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
    }

    private static void ConfigureGameScene(
        Scene scene,
        MineConfigSO config,
        OreDataSO oreData,
        OreView oreViewPrefab,
        OrePickupView pickupViewPrefab,
        Sprite oreSprite,
        Sprite cursorRing)
    {
        Camera camera = FindOrCreateMainCamera(scene);
        ConfigureMainCamera(camera);

        // --- Ores ---
        GameObject oresRoot = FindOrCreateRoot(scene, "Ores");
        oresRoot.transform.position = Vector3.zero;
        oresRoot.transform.rotation = Quaternion.identity;
        oresRoot.transform.localScale = Vector3.one;

        // --- BagTarget ---
        GameObject bagTarget = FindOrCreateRoot(scene, "BagTarget");
        bagTarget.transform.position = new Vector3(8.4f, 4.6f, 0f);
        bagTarget.transform.rotation = Quaternion.identity;
        bagTarget.transform.localScale = Vector3.one * 0.6f;
        // 픽업이 날아가는 목적지를 눈으로 확인할 수 있도록 흐린 표시만 둔다. 로직에는 쓰이지 않는다.
        SpriteRenderer bagRenderer = GetOrAddComponent<SpriteRenderer>(bagTarget);
        bagRenderer.sprite = oreSprite;
        bagRenderer.color = new Color(0.45f, 0.8f, 1f, 0.3f);
        bagRenderer.sortingOrder = 1;

        // --- Simulation ---
        GameObject simulationObject = FindOrCreateRoot(scene, "Simulation");
        simulationObject.transform.position = Vector3.zero;
        OreSimulationManager simulation = GetOrAddComponent<OreSimulationManager>(simulationObject);
        SerializedObject simulationSo = new SerializedObject(simulation);
        SetFloat(simulationSo, "_gridCellSize", 2f);
        simulationSo.ApplyModifiedPropertiesWithoutUndo();

        // --- Pickups ---
        GameObject pickupsObject = FindOrCreateRoot(scene, "Pickups");
        pickupsObject.transform.position = Vector3.zero;
        OrePickupService pickupService = GetOrAddComponent<OrePickupService>(pickupsObject);
        SerializedObject pickupSo = new SerializedObject(pickupService);
        SetObjectReference(pickupSo, "_pickupPrefab", pickupViewPrefab);
        SetObjectReference(pickupSo, "_pickupRoot", pickupsObject.transform);
        SetObjectReference(pickupSo, "_bagTarget", bagTarget.transform);
        pickupSo.ApplyModifiedPropertiesWithoutUndo();

        // --- Cursor ---
        GameObject cursorObject = FindOrCreateRoot(scene, "Cursor");
        cursorObject.transform.position = Vector3.zero;
        MiningCursorController cursor = GetOrAddComponent<MiningCursorController>(cursorObject);

        Transform cursorVisual = FindOrCreateChild(cursorObject.transform, "CursorVisual");
        cursorVisual.localPosition = Vector3.zero;
        cursorVisual.localRotation = Quaternion.identity;
        cursorVisual.localScale = Vector3.one;
        SpriteRenderer cursorRenderer = GetOrAddComponent<SpriteRenderer>(cursorVisual.gameObject);
        cursorRenderer.sprite = cursorRing;
        cursorRenderer.color = new Color(1f, 0.93f, 0.55f, 0.75f);
        cursorRenderer.sortingOrder = 10;

        Transform offsetLineTransform = FindOrCreateChild(cursorObject.transform, "OffsetLine");
        offsetLineTransform.localPosition = Vector3.zero;
        offsetLineTransform.localRotation = Quaternion.identity;
        LineRenderer offsetLine = GetOrAddComponent<LineRenderer>(offsetLineTransform.gameObject);
        Material lineMaterial = GetSpriteDefaultMaterial();
        if (lineMaterial != null)
        {
            offsetLine.sharedMaterial = lineMaterial;
        }

        offsetLine.positionCount = 2;
        offsetLine.SetPosition(0, Vector3.zero);
        offsetLine.SetPosition(1, Vector3.zero);
        offsetLine.useWorldSpace = true;
        offsetLine.startWidth = 0.03f;
        offsetLine.endWidth = 0.03f;
        offsetLine.startColor = new Color(1f, 0.93f, 0.55f, 0.8f);
        offsetLine.endColor = new Color(1f, 0.93f, 0.55f, 0.8f);
        offsetLine.alignment = LineAlignment.View;
        offsetLine.textureMode = LineTextureMode.Stretch;
        offsetLine.numCapVertices = 2;
        offsetLine.sortingOrder = 11;
        // 가이드 선은 터치 오프셋이 켜져 있을 때 컨트롤러가 직접 켠다.
        offsetLine.enabled = false;

        SerializedObject cursorSo = new SerializedObject(cursor);
        SetObjectReference(cursorSo, "_camera", camera);
        SetObjectReference(cursorSo, "_cursorVisual", cursorVisual);
        SetObjectReference(cursorSo, "_offsetLine", offsetLine);
        SetBool(cursorSo, "_showOffsetLine", true);
        cursorSo.ApplyModifiedPropertiesWithoutUndo();

        // --- Bootstrap ---
        GameObject bootstrapObject = FindOrCreateRoot(scene, "Bootstrap");
        bootstrapObject.transform.position = Vector3.zero;
        GameBootstrap bootstrap = GetOrAddComponent<GameBootstrap>(bootstrapObject);
        SerializedObject bootstrapSo = new SerializedObject(bootstrap);
        SetObjectReference(bootstrapSo, "_config", config);
        SetFirstArrayReferenceIfEmpty(bootstrapSo, "_oreTable", oreData);
        SetRect(bootstrapSo, "_spawnArea", new Rect(-8.5f, -4.5f, 17f, 9f));
        SetObjectReference(bootstrapSo, "_orePrefab", oreViewPrefab);
        SetObjectReference(bootstrapSo, "_oreRoot", oresRoot.transform);
        SetObjectReference(bootstrapSo, "_simulation", simulation);
        SetObjectReference(bootstrapSo, "_cursor", cursor);
        SetObjectReference(bootstrapSo, "_pickupService", pickupService);
        SetObjectReference(bootstrapSo, "_bagTarget", bagTarget.transform);
        bootstrapSo.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Camera FindOrCreateMainCamera(Scene scene)
    {
        Camera fallback = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Camera camera = root.GetComponent<Camera>();
            if (camera == null)
            {
                continue;
            }

            if (camera.CompareTag("MainCamera"))
            {
                return camera;
            }

            fallback ??= camera;
        }

        if (fallback != null)
        {
            fallback.gameObject.tag = "MainCamera";
            return fallback;
        }

        GameObject cameraObject = new GameObject("Main Camera");
        MoveToSceneIfNeeded(cameraObject, scene);
        cameraObject.tag = "MainCamera";
        cameraObject.AddComponent<AudioListener>();
        return cameraObject.AddComponent<Camera>();
    }

    private static void ConfigureMainCamera(Camera camera)
    {
        camera.orthographic = true;
        camera.orthographicSize = CameraOrthographicSize;
        camera.transform.position = new Vector3(0f, 0f, -10f);
        camera.transform.rotation = Quaternion.identity;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.10f, 0.11f, 0.15f, 1f);
        if (!camera.CompareTag("MainCamera"))
        {
            camera.gameObject.tag = "MainCamera";
        }
    }

    private static GameObject FindOrCreateRoot(Scene scene, string objectName)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == objectName)
            {
                return root;
            }
        }

        GameObject created = new GameObject(objectName);
        MoveToSceneIfNeeded(created, scene);
        return created;
    }

    private static void MoveToSceneIfNeeded(GameObject target, Scene scene)
    {
        // 새로 만든 오브젝트는 활성 씬에 생기므로, 다른 씬이 활성 상태였다면 대상 씬으로 옮긴다.
        if (target.scene != scene)
        {
            SceneManager.MoveGameObjectToScene(target, scene);
        }
    }

    private static Transform FindOrCreateChild(Transform parent, string childName)
    {
        Transform existing = parent.Find(childName);
        if (existing != null)
        {
            return existing;
        }

        GameObject created = new GameObject(childName);
        created.transform.SetParent(parent, false);
        return created.transform;
    }

    private static T GetOrAddComponent<T>(GameObject target) where T : Component
    {
        T component = target.GetComponent<T>();
        return component != null ? component : target.AddComponent<T>();
    }

    private static Material GetSpriteDefaultMaterial()
    {
        Material material = AssetDatabase.GetBuiltinExtraResource<Material>(SpriteDefaultMaterialName);
        if (material != null)
        {
            return material;
        }

        // 내장 리소스를 찾지 못한 환경에서는 같은 셰이더로 머티리얼을 대신 만든다.
        Shader shader = Shader.Find(SpriteDefaultShaderName);
        if (shader == null)
        {
            Debug.LogWarning("[MineMineSetup] 'Sprites/Default' 셰이더를 찾지 못해 OffsetLine 머티리얼을 설정하지 못했습니다.");
            return null;
        }

        return new Material(shader) { name = "Sprites-Default" };
    }

    // ---------------------------------------------------------------------
    // SerializedObject 연결 (필드 이름이 어긋나면 조용히 실패하지 않고 경고를 남긴다)
    // ---------------------------------------------------------------------

    private static bool SetObjectReference(SerializedObject so, string propertyName, Object value)
    {
        SerializedProperty property = so.FindProperty(propertyName);
        if (property == null)
        {
            WarnMissingProperty(so, propertyName);
            return false;
        }

        property.objectReferenceValue = value;
        return true;
    }

    private static bool SetFirstArrayReferenceIfEmpty(SerializedObject so, string propertyName, Object value)
    {
        SerializedProperty property = so.FindProperty(propertyName);
        if (property == null || !property.isArray)
        {
            WarnMissingProperty(so, propertyName);
            return false;
        }

        // 사용자가 추가한 광석 목록은 유지하고, 비어 있을 때만 테스트 광석을 넣는다.
        if (HasAnyReference(property))
        {
            return true;
        }

        property.arraySize = 1;
        property.GetArrayElementAtIndex(0).objectReferenceValue = value;
        return true;
    }

    private static bool SetFloat(SerializedObject so, string propertyName, float value)
    {
        SerializedProperty property = so.FindProperty(propertyName);
        if (property == null)
        {
            WarnMissingProperty(so, propertyName);
            return false;
        }

        property.floatValue = value;
        return true;
    }

    private static bool SetInt(SerializedObject so, string propertyName, int value)
    {
        SerializedProperty property = so.FindProperty(propertyName);
        if (property == null)
        {
            WarnMissingProperty(so, propertyName);
            return false;
        }

        property.intValue = value;
        return true;
    }

    private static bool SetBool(SerializedObject so, string propertyName, bool value)
    {
        SerializedProperty property = so.FindProperty(propertyName);
        if (property == null)
        {
            WarnMissingProperty(so, propertyName);
            return false;
        }

        property.boolValue = value;
        return true;
    }

    private static bool SetString(SerializedObject so, string propertyName, string value)
    {
        SerializedProperty property = so.FindProperty(propertyName);
        if (property == null)
        {
            WarnMissingProperty(so, propertyName);
            return false;
        }

        property.stringValue = value;
        return true;
    }

    private static bool SetRect(SerializedObject so, string propertyName, Rect value)
    {
        SerializedProperty property = so.FindProperty(propertyName);
        if (property == null)
        {
            WarnMissingProperty(so, propertyName);
            return false;
        }

        property.rectValue = value;
        return true;
    }

    private static void WarnMissingProperty(SerializedObject so, string propertyName)
    {
        s_MissingPropertyCount++;
        Object target = so.targetObject;
        string typeName = target != null ? target.GetType().Name : "알 수 없는 대상";
        Debug.LogWarning(
            "[MineMineSetup] " + typeName + "에서 직렬화 필드 '" + propertyName
            + "'를 찾지 못했습니다. 스크립트의 필드 이름이 바뀌었는지 확인하세요.",
            target);
    }
}
