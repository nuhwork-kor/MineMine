using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// MineMine v4 전체 구성을 메뉴 한 번(MineMine → Setup v4 (All-in-One))으로 끝내는 통합 에디터 툴.
/// 기존 1~9번 툴(Week1/Week2/Week3/ArtVfx/Content/UiV2/UiV3/UiV3Polish/V4Core)의 기능을 모두 대체한다.
/// 하는 일:
///  1) 확정 아트 144장(광석 72 · 바닥 6 · 입구 6 · 허브 6 · 곡괭이 30 · UI 24)의 임포트 설정과 9-slice(rect·border) 적용
///  2) Game.unity 월드 구성: 카메라 · 광석/시뮬레이션/픽업/커서 · 오디오/타격감/드론/폭탄/희귀 이벤트 서비스 · 프리팹
///  3) ScriptableObject: MineConfig · 스킬 21 · 시설 12(드론 8 + 일반 4) · PickaxeData · 광석 36 · 광산 6(v4 아트·비용 매핑)
///  4) v4 UI 전체를 GameCanvas 아래에 새로 구성(허브 캐러셀·곡괭이 창·스킬 트리·연구소 좌/우+고정 상세·도감 6×6·HUD·일시정지 팝업·결과·희귀 이벤트·환경설정)
///  5) 모든 직렬화 참조 배선 + 굵은 도트 스킨 12종과 아이콘 8종 연결
/// 여러 번 실행해도 같은 경로의 에셋과 같은 이름의 씬 오브젝트를 갱신할 뿐 중복 생성하지 않는다.
/// .meta 파일은 직접 만들거나 고치지 않는다(Unity 에디터가 생성·관리). downloads/ 등 레포 밖 폴더는 건드리지 않는다.
/// </summary>
public static class MineMineV4AllInOneSetupTool
{
    private const string Title = "MineMine Setup v4 (All-in-One)";
    private const string RootFolder = "Assets/_Project";
    private const string ArtSpritesFolder = RootFolder + "/Art/Sprites";
    private const string OresSpriteFolder = ArtSpritesFolder + "/Ores";
    private const string FloorsSpriteFolder = ArtSpritesFolder + "/Floors";
    private const string EntrancesSpriteFolder = ArtSpritesFolder + "/Entrances";
    private const string PickaxesSpriteFolder = ArtSpritesFolder + "/Pickaxes";
    private const string UiSpriteFolder = ArtSpritesFolder + "/UI";
    private const string BoldFolder = UiSpriteFolder + "/Bold";
    private const string HubBackgroundFolder = ArtSpritesFolder + "/HubBackgrounds";
    private const string TempSpriteFolder = ArtSpritesFolder + "/Temp";
    private const string OresPlaceholderFolder = RootFolder + "/Art/Placeholder/Ores";
    private const string FxFolder = RootFolder + "/Art/Placeholder/FX";
    private const string RarePlaceholderFolder = RootFolder + "/Art/Placeholder/Rare";
    private const string DataFolder = RootFolder + "/ScriptableObjects";
    private const string ConfigFolder = DataFolder + "/Config";
    private const string OresDataFolder = DataFolder + "/Ores";
    private const string ZonesFolder = DataFolder + "/Zones";
    private const string SkillsFolder = DataFolder + "/Skills";
    private const string FacilitiesFolder = DataFolder + "/Facilities";
    private const string OrePrefabFolder = RootFolder + "/Prefabs/Ores";
    private const string PickupPrefabFolder = RootFolder + "/Prefabs/Pickups";
    private const string FxPrefabFolder = RootFolder + "/Prefabs/FX";
    private const string SceneFolder = RootFolder + "/Scenes";
    private const string FontFolder = RootFolder + "/Fonts";
    private const string AudioFolder = RootFolder + "/Audio/Placeholder/";
    private const string OrePrefabPath = OrePrefabFolder + "/Ore.prefab";
    private const string PickupPrefabPath = PickupPrefabFolder + "/Pickup.prefab";
    private const string AuraPrefabPath = FxPrefabFolder + "/AuraPlaceholder.prefab";
    private const string GameScenePath = SceneFolder + "/Game.unity";
    private const string ConfigAssetPath = ConfigFolder + "/MineConfig.asset";
    private const string PickaxeAssetPath = ConfigFolder + "/PickaxeData.asset";
    private const string TempOreSquarePath = TempSpriteFolder + "/TempOreSquare.png";
    private const string TempCursorRingPath = TempSpriteFolder + "/TempCursorRing.png";

    private const int OreSquareSize = 32;
    private const int OreSquarePixelsPerUnit = 32;
    private const int CursorRingSize = 64;
    private const int CursorRingPixelsPerUnit = 64;
    private const float CameraOrthographicSize = 5.4f;
    private const float SkillTopPadding = 82f;

    private static readonly Vector2 Center = new(0.5f, 0.5f);
    private static readonly Vector2 Top = new(0.5f, 1f);
    private static readonly Vector2 Bottom = new(0.5f, 0f);
    private static readonly Vector2 TopLeft = new(0f, 1f);
    private static readonly Vector2 TopRight = new(1f, 1f);
    private static readonly Vector2 LeftMiddle = new(0f, 0.5f);
    private static readonly Vector2 RightMiddle = new(1f, 0.5f);
    private static readonly Vector2 BottomLeft = new(0f, 0f);
    private static readonly Vector2 BottomRight = new(1f, 0f);

    private static readonly Color BackgroundColor = new Color32(14, 21, 34, 255);
    private static readonly Color SurfaceColor = new Color32(27, 41, 59, 255);
    private static readonly Color CardColor = new Color32(33, 50, 72, 255);
    private static readonly Color TrackColor = new Color32(10, 16, 26, 255);
    private static readonly Color ButtonColor = new Color32(45, 81, 112, 255);
    private static readonly Color AccentColor = new Color32(15, 117, 105, 255);
    private static readonly Color XpFillColor = new Color32(47, 205, 150, 255);
    private static readonly Color MutedTextColor = new Color32(168, 184, 204, 255);
    private static readonly Color BadgeTextColor = new Color32(47, 205, 150, 255);
    private static readonly Color ClearColor = new Color(0f, 0f, 0f, 0f);
    private static readonly Color DimColor = new Color(0f, 0f, 0f, 0.72f);
    private static readonly Color DimStrongColor = new Color(0f, 0f, 0f, 0.78f);
    private static readonly Color CategoryFallbackColor = new Color32(120, 140, 165, 255);

    private static readonly string[] FontNameHints = { "Pretendard", "NotoSansKR", "NotoSansCJKkr", "Noto Sans KR" };

    private enum SkinKind { Panel, Primary, Secondary, Evolve, Danger }

    private static Font s_KoreanFont;
    private static Sprite s_PanelFrame;
    private static Sprite s_WoodPanel;
    private static Sprite s_CreamPanel;
    private static Sprite s_ButtonDanger;
    private static Sprite s_NodeActive;
    private static Sprite s_NodeLocked;
    private static Sprite s_Track;
    private static Sprite s_GreenFill;
    private static Sprite s_GoldFill;
    private static readonly Color Ink = new Color32(63, 35, 24, 255);
    private static Sprite s_ButtonPrimary;
    private static Sprite s_ButtonSecondary;
    private static Sprite s_ButtonEvolve;
    private static Sprite s_IconBag;
    private static Sprite s_IconPause;
    private static Sprite s_IconSettings;
    private static Sprite s_IconPickaxe;
    private static Sprite s_IconSkill;
    private static Sprite s_IconLab;
    private static Sprite s_IconEncyclopedia;
    private static Sprite s_IconLock;

    private static int s_Created;
    private static int s_Updated;
    private static int s_Kept;
    private static int s_Warnings;
    private static int s_ArtCount;
    private static int s_TempSpawned;

    [MenuItem("MineMine/Setup v4 (All-in-One)")]
    public static void SetupV4AllInOne()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog(Title, "Play 모드를 끝낸 뒤 다시 실행하세요.", "OK");
            return;
        }

        // 다른 씬을 편집 중이면 먼저 저장할 기회를 준 뒤 Game.unity로 전환한다(취소하면 아무것도 바꾸지 않음).
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            Debug.Log("[MineMineV4AllInOne] 씬 저장 취소로 세팅을 중단했습니다.");
            return;
        }

        s_Created = s_Updated = s_Kept = s_Warnings = s_ArtCount = s_TempSpawned = 0;
        try
        {
            RunSetup();
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorUtility.DisplayDialog(Title, "구성을 중단했습니다. Console을 확인하세요.\n" + exception.Message, "OK");
        }
    }

    private static void RunSetup()
    {
        EnsureFolders();
        Scene scene = OpenOrCreateGameScene();

        ConfigureArtImports();

        Sprite oreSquare = EnsureTempSprite(TempOreSquarePath, OreSquareSize, OreSquarePixelsPerUnit, CreateOreSquarePixels(OreSquareSize));
        Sprite cursorRing = EnsureTempSprite(TempCursorRingPath, CursorRingSize, CursorRingPixelsPerUnit, CreateCursorRingPixels(CursorRingSize));
        if (oreSquare == null || cursorRing == null)
        {
            Warn("임시 스프라이트(TempOreSquare/TempCursorRing)를 준비하지 못했습니다.");
        }

        // 1) 월드(카메라·광석·시뮬레이션·서비스·프리팹)
        WorldRefs world = BuildWorld(scene, oreSquare, cursorRing, out OreView orePrefab, out OrePickupView pickupPrefab);

        // 2) 데이터 에셋
        MineConfigSO config = EnsureMineConfig();
        SkillNodeSO[] skills = EnsureSkills();
        FacilityUpgradeSO[] facilities = EnsureFacilities();
        PickaxeDataSO pickaxe = EnsurePickaxeData();
        EnsureContent(out MineZoneSO[] zones, out OreDataSO[] ores);

        // 3) FX(플레이스홀더 시트 임포트 + 아우라 프리팹)와 월드 서비스 참조
        ConfigureFxImports();
        WireAura(world.RareEventController);
        WireWorldServices(world);

        // 4) GameBootstrap 참조
        WireBootstrap(world.Bootstrap, config, skills, facilities, pickaxe, zones, ores, world, orePrefab, pickupPrefab);

        // 5) v4 UI 전체 재구성 + 참조 배선
        BuildAllUi(scene, world.Bootstrap, skills);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene, GameScenePath);
        if (!saved)
        {
            Warn("에셋은 갱신했지만 Game.unity 씬을 저장하지 못했습니다. 씬을 직접 저장하세요.");
        }

        string message = "v4 All-in-One 세팅을 완료했습니다.\n\n"
            + $"- 아트 스프라이트 임포트 설정: {s_ArtCount}장 확인\n"
            + $"- 에셋 생성 {s_Created} / 갱신 {s_Updated} / 유지 {s_Kept}\n"
            + "- 월드: 카메라 · 광석 · 시뮬레이션 · 픽업 · 커서 · 서비스 · 프리팹\n"
            + "- 데이터: MineConfig · 스킬 21 · 시설 12(드론 8 + 일반 4) · PickaxeData · 광석 36 · 광산 6\n"
            + "- UI: v4 허브(캐러셀·곡괭이·스킬·연구소·도감) · HUD · 일시정지 팝업 · 결과 · 희귀 이벤트 · 환경설정\n"
            + $"- 폰트: {(s_KoreanFont != null ? s_KoreanFont.name : "LegacyRuntime.ttf(한글 □ 가능)")}\n"
            + (s_Warnings > 0 ? $"\n경고 {s_Warnings}건 — Console의 [MineMineV4AllInOne] 로그를 확인하세요." : "\n경고 없음");
        if (s_TempSpawned > 0)
        {
            message += $"\n임시 스프라이트 {s_TempSpawned}장을 새로 만들었습니다.";
        }

        EditorUtility.DisplayDialog(Title, message, "OK");
    }

    // ---------------------------------------------------------------------
    // 폴더 · 씬 · 공통 유틸
    // ---------------------------------------------------------------------

    private static void EnsureFolders()
    {
        foreach (string folder in new[]
                 {
                     ArtSpritesFolder, OresSpriteFolder, FloorsSpriteFolder, EntrancesSpriteFolder, PickaxesSpriteFolder,
                     UiSpriteFolder, TempSpriteFolder, ConfigFolder, OresDataFolder, ZonesFolder, SkillsFolder,
                     FacilitiesFolder, OrePrefabFolder, PickupPrefabFolder, FxPrefabFolder, SceneFolder
                 })
        {
            EnsureFolder(folder);
        }
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
        {
            return;
        }

        int separator = path.LastIndexOf('/');
        if (separator <= 0)
        {
            return;
        }

        string parent = path.Substring(0, separator);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(separator + 1));
    }

    private static Scene OpenOrCreateGameScene()
    {
        string fullPath = Path.Combine(Directory.GetCurrentDirectory(), GameScenePath);
        if (File.Exists(fullPath))
        {
            return EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        }

        return EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
    }

    private static T FindInScene<T>(Scene scene) where T : Component
    {
        if (!scene.isLoaded)
        {
            return null;
        }

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T component = root.GetComponentInChildren<T>(true);
            if (component != null)
            {
                return component;
            }
        }

        return null;
    }

    private static T FindLoadedSceneComponent<T>() where T : Component
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            T component = FindInScene<T>(scene);
            if (component != null)
            {
                return component;
            }
        }

        return null;
    }

    private static GameObject FindRootObject(Scene scene, string objectName)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == objectName)
            {
                return root;
            }
        }

        return null;
    }

    private static GameObject FindOrCreateRoot(Scene scene, string objectName)
    {
        GameObject existing = FindRootObject(scene, objectName);
        if (existing != null)
        {
            return existing;
        }

        GameObject created = new GameObject(objectName);
        if (created.scene != scene)
        {
            SceneManager.MoveGameObjectToScene(created, scene);
        }

        s_Created++;
        return created;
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
        s_Created++;
        return created.transform;
    }

    private static T GetOrAddComponent<T>(GameObject target) where T : Component
    {
        T component = target.GetComponent<T>();
        return component != null ? component : target.AddComponent<T>();
    }

    private static Sprite LoadFirstSprite(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            if (asset is Sprite sprite)
            {
                return sprite;
            }
        }

        return null;
    }

    private static void CountAsset(bool created, bool changed)
    {
        if (created)
        {
            s_Created++;
        }
        else if (changed)
        {
            s_Updated++;
        }
        else
        {
            s_Kept++;
        }
    }

    private static void Warn(string message)
    {
        s_Warnings++;
        Debug.LogWarning("[MineMineV4AllInOne] " + message);
    }

    // ---------------------------------------------------------------------
    // 1) 확정 아트 144장 임포트 설정
    // ---------------------------------------------------------------------

    private static readonly NineSliceDraft[] NineSliceDrafts =
    {
        // content_rect_xyxy(좌상단 원점) → Unity rect(좌하단 원점, y = 1024 - y2). border는 Unity 순서(L,B,R,T).
        new NineSliceDraft("ui_panel_frame.png", new Rect(40f, 180f, 944f, 665f), new Vector4(230f, 220f, 230f, 220f), new Vector4(270f, 400f, 270f, 399f)),
        new NineSliceDraft("ui_button_primary.png", new Rect(40f, 306f, 944f, 412f), new Vector4(112f, 118f, 113f, 118f), new Vector4(152f, 424f, 153f, 424f)),
        new NineSliceDraft("ui_button_secondary.png", new Rect(40f, 306f, 944f, 412f), new Vector4(112f, 118f, 113f, 118f), new Vector4(152f, 424f, 153f, 424f)),
        new NineSliceDraft("ui_button_evolve.png", new Rect(40f, 306f, 944f, 412f), new Vector4(112f, 118f, 113f, 118f), new Vector4(152f, 424f, 153f, 424f)),
    };

    private static void ConfigureArtImports()
    {
        // 광석·곡괭이: 512×512 픽셀 아트 → PPU 512(스프라이트 1장 = 월드 1유닛, 기존 OreWorldScale 계산과 호환)
        s_ArtCount += ConfigureSpriteFolder(OresSpriteFolder, 512f, FilterMode.Point, true);
        s_ArtCount += ConfigureSpriteFolder(PickaxesSpriteFolder, 512f, FilterMode.Point, true);
        // 바닥·입구: 큰 일러스트(1344×756 / 1024×1024) — 캐러셀 UI에서 축소 표시하므로 Bilinear
        s_ArtCount += ConfigureSpriteFolder(FloorsSpriteFolder, 100f, FilterMode.Bilinear, false);
        s_ArtCount += ConfigureSpriteFolder(EntrancesSpriteFolder, 100f, FilterMode.Bilinear, true);
        s_ArtCount += ConfigureSpriteFolder(HubBackgroundFolder, 100f, FilterMode.Point, false);

        // UI 폴더: 아이콘 8종 + 기존 프레임 4종 + 굵은 도트 12종
        string[] uiPaths = FindPngPaths(UiSpriteFolder);
        foreach (string path in uiPaths)
        {
            string fileName = Path.GetFileName(path);
            // struct는 null을 담을 수 없으므로 못 찾은 경우를 Nullable로 구분한다.
            NineSliceDraft? draft = FindNineSliceDraft(fileName);
            if (path.StartsWith(BoldFolder + "/", StringComparison.Ordinal))
            {
                Vector4 border = fileName.StartsWith("ui_bold_bar_", StringComparison.Ordinal)
                    ? new Vector4(10f, 8f, 10f, 8f)
                    : Vector4.one * (fileName.StartsWith("ui_bold_btn_", StringComparison.Ordinal) ? 16f : 24f);
                ConfigureSprite(path, 100f, FilterMode.Point, true, border);
            }
            else if (draft.HasValue)
            {
                ConfigureNineSlice(path, draft.Value);
            }
            else
            {
                ConfigureSprite(path, 100f, FilterMode.Point, true);
            }

            s_ArtCount++;
        }

        if (s_ArtCount != 144)
        {
            Warn($"확정 아트 144장과 실제 확인한 {s_ArtCount}장의 수가 다릅니다(광석 72 · 바닥 6 · 입구 6 · 허브 6 · 곡괭이 30 · UI 24).");
        }
    }

    private static int ConfigureSpriteFolder(string folder, float pixelsPerUnit, FilterMode filterMode, bool alphaIsTransparency)
    {
        string[] paths = FindPngPaths(folder);
        foreach (string path in paths)
        {
            ConfigureSprite(path, pixelsPerUnit, filterMode, alphaIsTransparency);
        }

        return paths.Length;
    }

    private static string[] FindPngPaths(string folder)
    {
        if (!AssetDatabase.IsValidFolder(folder))
        {
            return Array.Empty<string>();
        }

        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
        var paths = new List<string>(guids.Length);
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                paths.Add(path);
            }
        }

        paths.Sort(StringComparer.Ordinal);
        return paths.ToArray();
    }

    // 단일 스프라이트를 중앙 피벗·무압축·밉맵 없음으로 설정한다.
    private static bool ConfigureSprite(string path, float pixelsPerUnit, FilterMode filterMode,
        bool alphaIsTransparency, Vector4? border = null)
    {
        if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
        {
            Warn($"TextureImporter를 찾지 못해 임포트 설정을 건너뜁니다. {path}");
            return false;
        }

        bool changed = false;
        if (importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            changed = true;
        }

        if (importer.spriteImportMode != SpriteImportMode.Single)
        {
            importer.spriteImportMode = SpriteImportMode.Single;
            changed = true;
        }

        if (!Mathf.Approximately(importer.spritePixelsPerUnit, pixelsPerUnit))
        {
            importer.spritePixelsPerUnit = pixelsPerUnit;
            changed = true;
        }

        if (importer.filterMode != filterMode)
        {
            importer.filterMode = filterMode;
            changed = true;
        }

        if (importer.textureCompression != TextureImporterCompression.Uncompressed)
        {
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            changed = true;
        }

        if (importer.mipmapEnabled)
        {
            importer.mipmapEnabled = false;
            changed = true;
        }

        if (importer.alphaIsTransparency != alphaIsTransparency)
        {
            importer.alphaIsTransparency = alphaIsTransparency;
            changed = true;
        }

        if (importer.wrapMode != TextureWrapMode.Clamp)
        {
            importer.wrapMode = TextureWrapMode.Clamp;
            changed = true;
        }

        if (importer.npotScale != TextureImporterNPOTScale.None)
        {
            importer.npotScale = TextureImporterNPOTScale.None;
            changed = true;
        }

        if (importer.maxTextureSize < 1024)
        {
            importer.maxTextureSize = 2048;
            changed = true;
        }

        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        if (border.HasValue && (settings.spriteMeshType != SpriteMeshType.FullRect || settings.spriteBorder != border.Value))
        {
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteBorder = border.Value;
            importer.SetTextureSettings(settings);
            changed = true;
        }

        if (settings.spriteAlignment != (int)SpriteAlignment.Center ||
            (settings.spritePivot - Center).sqrMagnitude > 0.0001f)
        {
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spritePivot = Center;
            importer.SetTextureSettings(settings);
            changed = true;
        }

        if (changed)
        {
            importer.SaveAndReimport();
        }

        return changed;
    }

    private static NineSliceDraft? FindNineSliceDraft(string fileName)
    {
        for (int i = 0; i < NineSliceDrafts.Length; i++)
        {
            if (string.Equals(NineSliceDrafts[i].FileName, fileName, StringComparison.OrdinalIgnoreCase))
            {
                return NineSliceDrafts[i];
            }
        }

        return null;
    }

    // 9-slice: Sprite rect를 content_rect로 자르고 content 기준 border를 넣는다(ui_9slice.json 권장 방식).
    // 프로바이더를 쓸 수 없는 환경이면 전체 캔버스 rect에 full-canvas border로 폴백한다.
    private static void ConfigureNineSlice(string path, NineSliceDraft draft)
    {
        ConfigureSprite(path, 100f, FilterMode.Point, true);
        if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
        {
            return;
        }

        try
        {
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            if (provider != null)
            {
                provider.InitSpriteEditorDataProvider();
                SpriteRect[] rects = provider.GetSpriteRects();
                string spriteName = Path.GetFileNameWithoutExtension(path);
                if (rects != null && rects.Length == 1 && IsDesiredNineSlice(rects[0], spriteName, draft))
                {
                    return;
                }

                GUID spriteId = rects != null && rects.Length > 0 ? rects[0].spriteID : GUID.Generate();
                var rect = new SpriteRect
                {
                    name = spriteName,
                    spriteID = spriteId,
                    rect = draft.ContentRect,
                    border = draft.ContentBorder,
                    alignment = SpriteAlignment.Center,
                    pivot = Center,
                };
                provider.SetSpriteRects(new[] { rect });
                ISpriteNameFileIdDataProvider nameIds = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
                if (nameIds != null)
                {
                    nameIds.SetNameFileIdPairs(new List<SpriteNameFileIdPair> { new SpriteNameFileIdPair(spriteName, spriteId) });
                }

                provider.Apply();
                importer.SaveAndReimport();
                return;
            }
        }
        catch (Exception exception)
        {
            Warn($"9-slice Sprite 편집에 실패해 전체 캔버스 border로 폴백합니다. {path}: {exception.Message}");
        }

        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        if ((settings.spriteBorder - draft.FullCanvasBorder).sqrMagnitude > 0.01f)
        {
            settings.spriteBorder = draft.FullCanvasBorder;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }
    }

    private static bool IsDesiredNineSlice(SpriteRect rect, string spriteName, NineSliceDraft draft)
    {
        if (rect == null || rect.name != spriteName || rect.alignment != SpriteAlignment.Center)
        {
            return false;
        }

        return Mathf.Abs(rect.rect.x - draft.ContentRect.x) < 0.01f &&
               Mathf.Abs(rect.rect.y - draft.ContentRect.y) < 0.01f &&
               Mathf.Abs(rect.rect.width - draft.ContentRect.width) < 0.01f &&
               Mathf.Abs(rect.rect.height - draft.ContentRect.height) < 0.01f &&
               (rect.border - draft.ContentBorder).sqrMagnitude < 0.01f;
    }

    // ---------------------------------------------------------------------
    // 임시 스프라이트(TempOreSquare/TempCursorRing) — 없을 때만 생성
    // ---------------------------------------------------------------------

    private static Sprite EnsureTempSprite(string assetPath, int size, int pixelsPerUnit, Color32[] pixels)
    {
        string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
        if (!File.Exists(fullPath))
        {
            var generated = new Texture2D(size, size, TextureFormat.RGBA32, false);
            try
            {
                generated.SetPixels32(pixels);
                generated.Apply();
                byte[] png = generated.EncodeToPNG();
                Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
                File.WriteAllBytes(fullPath, png);
            }
            finally
            {
                Object.DestroyImmediate(generated);
            }

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            s_TempSpawned++;
            ConfigureSprite(assetPath, pixelsPerUnit, FilterMode.Point, true);
        }
        else if (AssetDatabase.LoadAssetAtPath<Sprite>(assetPath) == null)
        {
            ConfigureSprite(assetPath, pixelsPerUnit, FilterMode.Point, true);
        }

        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        if (sprite == null)
        {
            Warn($"'{assetPath}'를 Sprite로 불러오지 못했습니다.");
        }

        return sprite;
    }

    private static Color32[] CreateOreSquarePixels(int size)
    {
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
    // 프리팹(Ore / Pickup) — 없으면 만들고, 컴포넌트·참조가 비면 보완
    // ---------------------------------------------------------------------

    private static OreView EnsureOrePrefab(Sprite oreSprite)
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(OrePrefabPath);
        bool created = existing == null;
        if (created)
        {
            var temp = new GameObject("Ore");
            try
            {
                ConfigureOrePrefabRoot(temp, oreSprite);
                existing = PrefabUtility.SaveAsPrefabAsset(temp, OrePrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(temp);
            }
        }
        else if (NeedsPrefabRepair(existing))
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(OrePrefabPath);
            try
            {
                ConfigureOrePrefabRoot(contents, oreSprite);
                existing = PrefabUtility.SaveAsPrefabAsset(contents, OrePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        CountAsset(created, false);
        return existing != null ? existing.GetComponent<OreView>() : null;
    }

    private static OrePickupView EnsurePickupPrefab(Sprite oreSprite)
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PickupPrefabPath);
        bool created = existing == null;
        if (created)
        {
            var temp = new GameObject("Pickup");
            try
            {
                ConfigurePickupPrefabRoot(temp, oreSprite);
                existing = PrefabUtility.SaveAsPrefabAsset(temp, PickupPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(temp);
            }
        }
        else if (NeedsPrefabRepair(existing))
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(PickupPrefabPath);
            try
            {
                ConfigurePickupPrefabRoot(contents, oreSprite);
                existing = PrefabUtility.SaveAsPrefabAsset(contents, PickupPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        CountAsset(created, false);
        return existing != null ? existing.GetComponent<OrePickupView>() : null;
    }

    private static bool NeedsPrefabRepair(GameObject prefabRoot)
    {
        SpriteRenderer renderer = prefabRoot.GetComponent<SpriteRenderer>();
        return renderer == null || renderer.sprite == null;
    }

    private static void ConfigureOrePrefabRoot(GameObject root, Sprite oreSprite)
    {
        SpriteRenderer renderer = GetOrAddComponent<SpriteRenderer>(root);
        if (oreSprite != null)
        {
            renderer.sprite = oreSprite;
        }

        renderer.color = Color.white;
        renderer.sortingOrder = 0;

        OreView view = GetOrAddComponent<OreView>(root);
        var so = new SerializedObject(view);
        SetRef(so, "_spriteRenderer", renderer);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void ConfigurePickupPrefabRoot(GameObject root, Sprite oreSprite)
    {
        SpriteRenderer renderer = GetOrAddComponent<SpriteRenderer>(root);
        if (oreSprite != null)
        {
            renderer.sprite = oreSprite;
        }

        // 광석과 구분되도록 밝은 금색으로 물들이고 광석보다 작게 줄인다.
        renderer.color = new Color(1f, 0.84f, 0.25f, 1f);
        renderer.sortingOrder = 5;
        root.transform.localScale = Vector3.one * 0.35f;

        OrePickupView view = GetOrAddComponent<OrePickupView>(root);
        var so = new SerializedObject(view);
        SetRef(so, "_spriteRenderer", renderer);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------------------------------------------------------------------
    // 2) 월드 구성 — 카메라 · 광석/시뮬레이션/픽업/커서 · 서비스(오디오·타격감·드론·폭탄·희귀 이벤트)
    // ---------------------------------------------------------------------

    private sealed class WorldRefs
    {
        public Camera Camera;
        public Transform OreRoot;
        public Transform BagTarget;
        public OreSimulationManager Simulation;
        public OrePickupService PickupService;
        public MiningCursorController Cursor;
        public GameBootstrap Bootstrap;
        public GameFlowController Flow;
        public AudioService Audio;
        public GameFeelService Feel;
        public DroneController Drone;
        public BombService Bomb;
        public RareEventController RareEventController;
    }

    private static WorldRefs BuildWorld(Scene scene, Sprite oreSquare, Sprite cursorRing, out OreView orePrefab,
                                        out OrePickupView pickupPrefab)
    {
        var refs = new WorldRefs();

        // Main Camera
        Camera camera = FindOrCreateMainCamera(scene);
        ConfigureMainCamera(camera);
        refs.Camera = camera;

        // Ores
        GameObject oresRoot = FindOrCreateRoot(scene, "Ores");
        oresRoot.transform.position = Vector3.zero;
        oresRoot.transform.rotation = Quaternion.identity;
        oresRoot.transform.localScale = Vector3.one;
        refs.OreRoot = oresRoot.transform;

        // v4.1: 월드 안 가방 오브젝트는 더 이상 그리지 않는다. 픽업은 HUD 좌하단 UI 가방 아이콘(RectTransform)으로 날아간다.
        // 월드 BagTarget은 예전 씬 호환용 참조로만 남겨 두고 렌더러·오브젝트를 숨긴다.
        GameObject bagTarget = FindOrCreateRoot(scene, "BagTarget");
        bagTarget.transform.position = new Vector3(-8.0f, -4.0f, 0f);
        bagTarget.transform.rotation = Quaternion.identity;
        bagTarget.transform.localScale = Vector3.one * 0.6f;
        SpriteRenderer bagRenderer = GetOrAddComponent<SpriteRenderer>(bagTarget);
        bagRenderer.sprite = null;
        bagRenderer.enabled = false;
        bagTarget.SetActive(false);
        refs.BagTarget = bagTarget.transform;

        // Simulation
        GameObject simulationObject = FindOrCreateRoot(scene, "Simulation");
        simulationObject.transform.position = Vector3.zero;
        OreSimulationManager simulation = GetOrAddComponent<OreSimulationManager>(simulationObject);
        var simulationSo = new SerializedObject(simulation);
        SetFloat(simulationSo, "_gridCellSize", 2f);
        simulationSo.ApplyModifiedPropertiesWithoutUndo();
        refs.Simulation = simulation;

        // Prefabs
        orePrefab = EnsureOrePrefab(oreSquare);
        pickupPrefab = EnsurePickupPrefab(oreSquare);
        if (orePrefab == null || pickupPrefab == null)
        {
            Warn("Ore 또는 Pickup 프리팹을 준비하지 못했습니다. Console 오류를 확인하세요.");
        }

        // Pickups
        GameObject pickupsObject = FindOrCreateRoot(scene, "Pickups");
        pickupsObject.transform.position = Vector3.zero;
        OrePickupService pickupService = GetOrAddComponent<OrePickupService>(pickupsObject);
        var pickupSo = new SerializedObject(pickupService);
        SetRef(pickupSo, "_pickupPrefab", pickupPrefab);
        SetRef(pickupSo, "_pickupRoot", pickupsObject.transform);
        SetRef(pickupSo, "_bagTarget", bagTarget.transform);
        pickupSo.ApplyModifiedPropertiesWithoutUndo();
        refs.PickupService = pickupService;

        // Cursor (반경 링 + 터치 오프셋 가이드 라인). 곡괭이 커서는 MiningCursorController가 런타임에 만든다.
        GameObject cursorObject = FindOrCreateRoot(scene, "Cursor");
        cursorObject.transform.position = Vector3.zero;
        MiningCursorController cursor = GetOrAddComponent<MiningCursorController>(cursorObject);

        Transform cursorVisual = FindOrCreateChild(cursorObject.transform, "CursorVisual");
        cursorVisual.localPosition = Vector3.zero;
        cursorVisual.localRotation = Quaternion.identity;
        cursorVisual.localScale = Vector3.one;
        SpriteRenderer cursorRenderer = GetOrAddComponent<SpriteRenderer>(cursorVisual.gameObject);
        if (cursorRenderer.sprite == null && cursorRing != null)
        {
            cursorRenderer.sprite = cursorRing;
        }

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
        offsetLine.enabled = false;

        var cursorSo = new SerializedObject(cursor);
        SetRef(cursorSo, "_camera", camera);
        SetRef(cursorSo, "_cursorVisual", cursorVisual);
        SetRef(cursorSo, "_offsetLine", offsetLine);
        SetBool(cursorSo, "_showOffsetLine", true);
        cursorSo.ApplyModifiedPropertiesWithoutUndo();
        refs.Cursor = cursor;

        // Bootstrap (+ Flow는 기존처럼 Bootstrap 오브젝트에 붙인다)
        GameObject bootstrapObject = FindOrCreateRoot(scene, "Bootstrap");
        bootstrapObject.transform.position = Vector3.zero;
        refs.Bootstrap = GetOrAddComponent<GameBootstrap>(bootstrapObject);
        refs.Flow = GetOrAddComponent<GameFlowController>(bootstrapObject);
        refs.Audio = EnsureService<AudioService>(refs.Bootstrap, "_audioService");
        ConfigureAudio(refs.Audio);
        refs.Feel = EnsureService<GameFeelService>(refs.Bootstrap, "_gameFeelService");
        refs.Drone = EnsureService<DroneController>(refs.Bootstrap, "_droneController");
        refs.Bomb = EnsureService<BombService>(refs.Bootstrap, "_bombService");
        refs.RareEventController = EnsureService<RareEventController>(refs.Bootstrap, "_rareEventController");
        return refs;
    }

    private static void WireWorldServices(WorldRefs refs)
    {
        if (refs.Feel != null && refs.Camera != null)
        {
            var so = new SerializedObject(refs.Feel);
            SetRef(so, "_camera", refs.Camera);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(refs.Feel);
        }

        if (refs.Flow != null && refs.Camera != null)
        {
            // 카메라와 함께 흔들려도 바닥 가장자리가 노출되지 않게 한다.
            Transform floor = FindOrCreateChild(refs.Camera.transform, "MineFloor");
            floor.localPosition = Vector3.forward * -refs.Camera.transform.position.z;
            floor.localRotation = Quaternion.identity;
            floor.localScale = Vector3.one;
            SpriteRenderer renderer = GetOrAddComponent<SpriteRenderer>(floor.gameObject);
            renderer.sortingOrder = -100;
            renderer.drawMode = SpriteDrawMode.Simple;
            renderer.color = Color.white;
            Material floorMaterial = GetSpriteDefaultMaterial();
            if (floorMaterial != null)
            {
                renderer.sharedMaterial = floorMaterial;
            }

            var so = new SerializedObject(refs.Flow);
            SetRef(so, "_miningCamera", refs.Camera);
            SetRef(so, "_mineFloor", renderer);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(refs.Flow);
        }

        // 드론 폴백 스프라이트(흰 사각형 대신 커서 링) — 비어 있을 때만 채운다.
        if (refs.Drone != null)
        {
            var so = new SerializedObject(refs.Drone);
            SerializedProperty spriteProperty = so.FindProperty("_fallbackSprite");
            if (spriteProperty != null && spriteProperty.objectReferenceValue == null)
            {
                Sprite ring = LoadFirstSprite(TempCursorRingPath);
                if (ring != null)
                {
                    spriteProperty.objectReferenceValue = ring;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(refs.Drone);
                }
            }
        }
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

        var cameraObject = new GameObject("Main Camera");
        if (cameraObject.scene != scene)
        {
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
        }

        cameraObject.tag = "MainCamera";
        cameraObject.AddComponent<AudioListener>();
        s_Created++;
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

    private static T EnsureService<T>(GameBootstrap bootstrap, string field) where T : Component
    {
        var setup = new SerializedObject(bootstrap);
        SerializedProperty property = setup.FindProperty(field);
        T service = property != null ? property.objectReferenceValue as T : null;
        if (service == null)
        {
            service = FindInScene<T>(bootstrap.gameObject.scene);
        }

        if (service == null)
        {
            Transform child = FindOrCreateChild(bootstrap.transform, typeof(T).Name);
            service = GetOrAddComponent<T>(child.gameObject);
        }

        if (property != null)
        {
            property.objectReferenceValue = service;
            setup.ApplyModifiedPropertiesWithoutUndo();
        }
        else
        {
            Warn($"GameBootstrap에 {field} 필드가 없습니다.");
        }

        return service;
    }

    private static void ConfigureAudio(AudioService audio)
    {
        if (audio == null)
        {
            return;
        }

        var so = new SerializedObject(audio);
        SerializedProperty oneShot = so.FindProperty("_oneShotSource");
        if (oneShot == null)
        {
            Warn("AudioService에서 _oneShotSource 필드를 찾지 못했습니다.");
            return;
        }

        Object bgm = so.FindProperty("_bgmSource")?.objectReferenceValue;
        // 구 씬의 희귀 루프 소스만 해제한다. 재저장으로 로컬 ID가 달라진 경우에는 옛 클립도 확인한다.
        foreach (AudioSource source in audio.GetComponents<AudioSource>())
        {
            if (source == oneShot.objectReferenceValue || source == bgm)
            {
                continue;
            }

            bool oldLoop = source.clip != null &&
                AssetDatabase.GetAssetPath(source.clip) == AudioFolder + "sfx_rare_loop_placeholder.mp3";
            if (GlobalObjectId.GetGlobalObjectIdSlow(source).targetObjectId != 1979934624UL && !oldLoop)
            {
                continue;
            }

            if (!source.enabled && !source.loop && !source.playOnAwake && source.clip == null)
            {
                continue;
            }

            source.playOnAwake = false;
            source.loop = false;
            source.clip = null;
            source.enabled = false;
            EditorUtility.SetDirty(source);
        }

        if (oneShot.objectReferenceValue == null)
        {
            oneShot.objectReferenceValue = EnsureOneShotSource(audio, bgm);
        }

        // 폭탄 폭발음으로도 쓰는 클립은 유지한다.
        SetAudioClip(so, "_impactClip", "sfx_rare_impact.ogg");
        SetAudioClip(so, "_hitClip", "sfx_mine_hit_01.ogg");
        SetAudioClip(so, "_breakClip", "sfx_rock_break_01.ogg");
        SetAudioClip(so, "_jackpotClip", "sfx_coins_burst.ogg");
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(audio);
    }

    private static AudioSource EnsureOneShotSource(AudioService audio, Object bgmSource)
    {
        foreach (AudioSource existing in audio.GetComponents<AudioSource>())
        {
            if (existing != bgmSource && existing.enabled && !existing.loop && !existing.playOnAwake)
            {
                return existing;
            }
        }

        var source = audio.gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
        return source;
    }

    private static void SetAudioClip(SerializedObject so, string field, string file)
    {
        SerializedProperty slot = so.FindProperty(field);
        if (slot == null)
        {
            Warn($"AudioService에 {field} 필드가 없습니다.");
            return;
        }

        if (slot.objectReferenceValue != null)
        {
            return;
        }

        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioFolder + file);
        if (clip == null)
        {
            Warn($"오디오 클립을 찾지 못해 {field} 슬롯을 비워 둡니다. {AudioFolder}{file}");
            return;
        }

        slot.objectReferenceValue = clip;
    }

    private static Material GetSpriteDefaultMaterial()
    {
        Material material = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
        if (material != null)
        {
            return material;
        }

        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null)
        {
            Warn("'Sprites/Default' 셰이더를 찾지 못해 기본 머티리얼을 유지합니다.");
            return null;
        }

        return new Material(shader) { name = "Sprites-Default" };
    }

    // ---------------------------------------------------------------------
    // 3) FX — 플레이스홀더 FX 시트(100×100 그리드) 임포트 + 아우라 프리팹 연결
    // ---------------------------------------------------------------------

    private const int FxCellSize = 100;
    private const float FxPixelsPerUnit = 100f;
    private const string AuraSheetPath = FxFolder + "/fx_aura_twirl_sheet.png";
    private const string AuraFrameName = "fx_aura_twirl_sheet_0";
    private const int AuraSortingOrder = 2;

    private static void ConfigureFxImports()
    {
        string[] paths = FindPngPaths(FxFolder);
        if (paths.Length == 0)
        {
            Warn($"{FxFolder} 폴더에서 FX 시트 PNG를 찾지 못했습니다.");
            return;
        }

        foreach (string path in paths)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
            {
                Warn($"TextureImporter를 찾지 못해 FX 임포트를 건너뜁니다. {path}");
                continue;
            }

            bool changed = false;
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                changed = true;
            }

            if (importer.spriteImportMode != SpriteImportMode.Multiple)
            {
                importer.spriteImportMode = SpriteImportMode.Multiple;
                changed = true;
            }

            if (!Mathf.Approximately(importer.spritePixelsPerUnit, FxPixelsPerUnit))
            {
                importer.spritePixelsPerUnit = FxPixelsPerUnit;
                changed = true;
            }

            if (importer.filterMode != FilterMode.Point)
            {
                importer.filterMode = FilterMode.Point;
                changed = true;
            }

            if (importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                changed = true;
            }

            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                changed = true;
            }

            if (!importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = true;
                changed = true;
            }

            if (changed)
            {
                importer.SaveAndReimport();
                importer = AssetImporter.GetAtPath(path) as TextureImporter;
            }

            if (importer != null && ResliceFxSheet(importer, path))
            {
                s_Updated++;
            }
        }
    }

    private static bool ResliceFxSheet(TextureImporter importer, string path)
    {
        if (!(AssetDatabase.LoadAssetAtPath<Texture2D>(path) is Texture2D texture))
        {
            return false;
        }

        int width = texture.width;
        int height = texture.height;
        if (width == 0 || height == 0 || width % FxCellSize != 0 || height % FxCellSize != 0)
        {
            Warn($"FX 시트 크기({width}×{height})가 {FxCellSize}px 그리드와 맞지 않아 슬라이스를 건너뜁니다. {path}");
            return false;
        }

        int cols = width / FxCellSize;
        int rows = height / FxCellSize;
        string baseName = Path.GetFileNameWithoutExtension(path);

        var factory = new SpriteDataProviderFactories();
        factory.Init();
        ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
        if (provider == null)
        {
            return false;
        }

        provider.InitSpriteEditorDataProvider();
        SpriteRect[] current = provider.GetSpriteRects();
        if (IsDesiredFxGrid(current, baseName, cols, rows, height))
        {
            return false;
        }

        // 이름이 같은 기존 프레임은 GUID를 재사용해 이 시트를 참조하던 연결이 끊기지 않게 한다.
        var existingIds = new Dictionary<string, GUID>();
        if (current != null)
        {
            foreach (SpriteRect rect in current)
            {
                if (!string.IsNullOrEmpty(rect.name))
                {
                    existingIds[rect.name] = rect.spriteID;
                }
            }
        }

        int total = cols * rows;
        var rects = new SpriteRect[total];
        var pairs = new List<SpriteNameFileIdPair>(total);
        for (int i = 0; i < total; i++)
        {
            int column = i % cols;
            int row = i / cols;
            string frameName = $"{baseName}_{i}";
            GUID spriteId = existingIds.TryGetValue(frameName, out GUID existing) ? existing : GUID.Generate();
            rects[i] = new SpriteRect
            {
                name = frameName,
                spriteID = spriteId,
                // SpriteRect는 텍스처 좌하단이 원점이므로 행을 왼쪽 위(0번)부터 뒤집어 계산한다.
                rect = new Rect(column * FxCellSize, height - (row + 1) * FxCellSize, FxCellSize, FxCellSize),
                alignment = SpriteAlignment.Center,
                pivot = Center,
            };
            pairs.Add(new SpriteNameFileIdPair(frameName, spriteId));
        }

        provider.SetSpriteRects(rects);
        ISpriteNameFileIdDataProvider nameIds = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
        if (nameIds != null)
        {
            nameIds.SetNameFileIdPairs(pairs);
        }

        provider.Apply();
        importer.SaveAndReimport();
        return true;
    }

    private static bool IsDesiredFxGrid(SpriteRect[] rects, string baseName, int cols, int rows, int textureHeight)
    {
        if (rects == null || rects.Length != cols * rows)
        {
            return false;
        }

        for (int i = 0; i < rects.Length; i++)
        {
            SpriteRect rect = rects[i];
            int column = i % cols;
            int row = i / cols;
            float expectedX = column * FxCellSize;
            float expectedY = textureHeight - (row + 1) * FxCellSize;
            if (rect.name != $"{baseName}_{i}" ||
                rect.alignment != SpriteAlignment.Center ||
                Mathf.Abs(rect.rect.x - expectedX) > 0.01f ||
                Mathf.Abs(rect.rect.y - expectedY) > 0.01f ||
                Mathf.Abs(rect.rect.width - FxCellSize) > 0.01f ||
                Mathf.Abs(rect.rect.height - FxCellSize) > 0.01f)
            {
                return false;
            }
        }

        return true;
    }

    private static Sprite LoadFxFrame(string path, string frameName)
    {
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            if (asset is Sprite sprite && sprite.name == frameName)
            {
                return sprite;
            }
        }

        return null;
    }

    private static void WireAura(RareEventController controller)
    {
        if (controller == null)
        {
            Warn("RareEventController를 찾지 못해 아우라 프리팹 연결을 건너뜁니다.");
            return;
        }

        var so = new SerializedObject(controller);
        // 기존 장식 프리팹이 연결된 씬도 조명에 영향을 받지 않는 후광 머티리얼을 적용한다.
        Material haloMaterial = GetSpriteDefaultMaterial();
        if (haloMaterial != null && SetRef(so, "_haloMaterial", haloMaterial))
        {
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);
        }

        SerializedProperty slot = so.FindProperty("_auraPrefab");
        if (slot == null)
        {
            Warn("RareEventController에 _auraPrefab 필드가 없어 건너뜁니다.");
            return;
        }

        if (slot.objectReferenceValue != null)
        {
            s_Kept++;
            return;
        }

        Sprite auraFrame = LoadFxFrame(AuraSheetPath, AuraFrameName);
        if (auraFrame == null)
        {
            Warn($"{AuraFrameName} 스프라이트를 찾지 못해 아우라 프리팹 연결을 건너뜁니다.");
            return;
        }

        SpriteRenderer auraRenderer = EnsureAuraPrefab(auraFrame);
        if (auraRenderer == null)
        {
            return;
        }

        slot.objectReferenceValue = auraRenderer;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(controller);
        s_Updated++;
    }

    private static SpriteRenderer EnsureAuraPrefab(Sprite auraFrame)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AuraPrefabPath);
        if (prefab == null)
        {
            EnsureFolder(FxPrefabFolder);
            var temp = new GameObject("AuraPlaceholder", typeof(SpriteRenderer));
            var renderer = temp.GetComponent<SpriteRenderer>();
            renderer.sprite = auraFrame;
            renderer.sortingOrder = AuraSortingOrder;
            prefab = PrefabUtility.SaveAsPrefabAsset(temp, AuraPrefabPath);
            Object.DestroyImmediate(temp);
            if (prefab == null)
            {
                Warn($"아우라 프리팹을 저장하지 못했습니다. {AuraPrefabPath}");
                return null;
            }

            s_Created++;
        }
        else
        {
            s_Kept++;
        }

        SpriteRenderer auraRenderer = prefab.GetComponent<SpriteRenderer>();
        if (auraRenderer == null)
        {
            Warn($"아우라 프리팹에 SpriteRenderer가 없습니다. {AuraPrefabPath}");
        }

        return auraRenderer;
    }

    // ---------------------------------------------------------------------
    // 4) 데이터 에셋 — MineConfig · 스킬 21 · 시설 12(드론 8 + 일반 4) · PickaxeData · 광석 36 · 광산 6
    // ---------------------------------------------------------------------

    private static MineConfigSO EnsureMineConfig()
    {
        MineConfigSO config = AssetDatabase.LoadAssetAtPath<MineConfigSO>(ConfigAssetPath);
        if (config != null)
        {
            // 기존 설정 에셋의 밸런스 값은 그대로 둔다(1주차 기본값 100만 4로 이관).
            if (config.DefaultOreCount == 100)
            {
                var so = new SerializedObject(config);
                SerializedProperty property = so.FindProperty("_defaultOreCount");
                if (property != null)
                {
                    property.intValue = 4;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(config);
                    s_Updated++;
                    return config;
                }
            }

            s_Kept++;
            return config;
        }

        config = ScriptableObject.CreateInstance<MineConfigSO>();
        AssetDatabase.CreateAsset(config, ConfigAssetPath);
        var newSo = new SerializedObject(config);
        SetInt(newSo, "_defaultOreCount", 4, ConfigAssetPath);
        newSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(config);
        s_Created++;
        return config;
    }

    private static readonly SkillDraft[] SkillDrafts =
    {
        new SkillDraft("mining_basics", "채굴 기초", 3, MasteryStatType.ValueMultiplier, 0.05f, 0f, 0f),

        // 타격·치명타
        new SkillDraft("strong_arm", "강한 팔", 3, MasteryStatType.TickDamage, 1f, -558f, -178f, "mining_basics"),
        new SkillDraft("heavy_swing", "강타", 3, MasteryStatType.CritChance, 0.04f, -558f, -332f, "strong_arm"),
        new SkillDraft("sharp_edge", "예리한 날", 3, MasteryStatType.CritChance, 0.05f, -558f, -486f, "heavy_swing"),
        new SkillDraft("precise_blow", "정밀 타격", 3, MasteryStatType.CritDamagePercent, 0.1f, -558f, -640f, "sharp_edge"),
        new SkillDraft("master_strike", "결정타", 2, MasteryStatType.FinalDamagePercent, 0.05f, -558f, -794f, "precise_blow"),

        // 속도·범위
        new SkillDraft("quick_hands", "빠른 손", 3, MasteryStatType.AttackSpeed, 0.04f, -186f, -178f, "mining_basics"),
        new SkillDraft("rapid_strikes", "연타", 3, MasteryStatType.AttackSpeed, 0.04f, -186f, -332f, "quick_hands"),
        new SkillDraft("wide_swing", "넓은 스윙", 3, MasteryStatType.MiningRadius, 0.05f, -186f, -486f, "rapid_strikes"),
        new SkillDraft("long_reach", "긴 자루", 3, MasteryStatType.RangePercent, 0.06f, -186f, -640f, "wide_swing"),
        new SkillDraft("fast_mining", "쾌속 채굴", 2, MasteryStatType.AttackSpeed, 0.05f, -186f, -794f, "long_reach"),

        // 폭탄·드론
        new SkillDraft("drone_motor", "드론 가속", 3, MasteryStatType.DroneAttackSpeedPercent, 0.06f, 186f, -178f, "mining_basics"),
        new SkillDraft("bomb_node", "폭탄 해금", 1, MasteryStatType.Bomb, 0f, 186f, -332f, "drone_motor"),
        new SkillDraft("earthbreaker", "대지 분쇄", 1, MasteryStatType.Bomb, 0f, 186f, -486f, "bomb_node"),
        new SkillDraft("drone_amp", "드론 증폭", 3, MasteryStatType.DroneDamagePercent, 0.1f, 186f, -640f, "earthbreaker"),
        new SkillDraft("drone_sight", "드론 조준", 2, MasteryStatType.DroneCritPercent, 0.05f, 186f, -794f, "drone_amp"),

        // 획득·성장
        new SkillDraft("greed", "탐욕", 3, MasteryStatType.ValueMultiplier, 0.08f, 558f, -178f, "mining_basics"),
        new SkillDraft("deep_pockets", "깊은 주머니", 3, MasteryStatType.ValueMultiplier, 0.08f, 558f, -332f, "greed"),
        new SkillDraft("lucky_eye", "행운의 눈", 2, MasteryStatType.Luck, 0.015f, 558f, -486f, "deep_pockets"),
        new SkillDraft("gem_sorting", "원석 선별", 3, MasteryStatType.ValueMultiplier, 0.1f, 558f, -640f, "lucky_eye"),
        new SkillDraft("field_study", "현장 학습", 3, MasteryStatType.ClearBonusPercent, 0.1f, 558f, -794f, "gem_sorting"),
    };

    // 기존 저장 ID와 조정된 능력치·비용은 보존하고 선행 관계와 화면 배치는 다시 맞춘다.
    private static SkillNodeSO[] EnsureSkills()
    {
        var result = new SkillNodeSO[SkillDrafts.Length];
        for (int i = 0; i < SkillDrafts.Length; i++)
        {
            SkillDraft draft = SkillDrafts[i];
            string path = $"{SkillsFolder}/SkillNode_{draft.Id}.asset";
            SkillNodeSO asset = AssetDatabase.LoadAssetAtPath<SkillNodeSO>(path);
            bool created = asset == null;
            if (created)
            {
                asset = ScriptableObject.CreateInstance<SkillNodeSO>();
                AssetDatabase.CreateAsset(asset, path);
            }

            var so = new SerializedObject(asset);
            bool changed = false;
            if (created)
            {
                changed |= SetString(so, "_id", draft.Id, path);
                changed |= SetInt(so, "_maxLevel", draft.MaxLevel, path);
                changed |= SetInt(so, "_skillPointCost", 1, path);
                changed |= SetInt(so, "_statType", (int)draft.StatType, path);
                changed |= SetFloat(so, "_valuePerLevel", draft.ValuePerLevel, path);
            }

            if (created || asset.Id == draft.Id)
            {
                changed |= SetString(so, "_displayName", draft.DisplayName, path);
                changed |= SetVector2(so, "_uiPosition", new Vector2(draft.UiX, draft.UiY), path);
                changed |= SetStringArray(so, "_prerequisiteIds", draft.Prerequisites ?? Array.Empty<string>(), path);
            }

            if (changed)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
            }

            CountAsset(created, changed);
            result[i] = asset;
        }

        return result;
    }

    private static PickaxeDataSO EnsurePickaxeData()
    {
        PickaxeDataSO pickaxe = AssetDatabase.LoadAssetAtPath<PickaxeDataSO>(PickaxeAssetPath);
        bool created = pickaxe == null;
        if (created)
        {
            pickaxe = ScriptableObject.CreateInstance<PickaxeDataSO>();
            AssetDatabase.CreateAsset(pickaxe, PickaxeAssetPath);
        }

        var so = new SerializedObject(pickaxe);
        bool changed = false;
        changed |= SetStringArray(so, "_tierZoneIds", TierZoneIds, PickaxeAssetPath);
        changed |= SetStringArray(so, "_tierNames", TierNames, PickaxeAssetPath);
        changed |= SetIntArray(so, "_maxSubLevelByStage", PickaxeMaxSubLevels, PickaxeAssetPath);
        changed |= SetIntArray(so, "_damageByStep", PickaxeDamageByStep, PickaxeAssetPath);
        changed |= SetFloatArray(so, "_attacksPerSecondByStep", PickaxeAttacksPerSecondByStep, PickaxeAssetPath);
        changed |= SetFloatArray(so, "_rangeByStep", PickaxeRangeByStep, PickaxeAssetPath);
        changed |= SetIntArray(so, "_costPattern", PickaxeCostPattern, PickaxeAssetPath);
        changed |= SetFloatArray(so, "_tierCostMultipliers", PickaxeTierCostMultipliers, PickaxeAssetPath);

        Sprite[] sprites = LoadPickaxeSprites();
        if (sprites != null)
        {
            changed |= SetObjectArray(so, "_stageSprites", sprites, PickaxeAssetPath);
        }

        if (changed)
        {
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pickaxe);
        }

        CountAsset(created, changed);
        return pickaxe;
    }

    private static readonly string[] TierZoneIds =
    {
        "stone_mine", "coal_mine", "iron_silver_mine", "crystal_mine", "magma_depths", "ancient_ruins"
    };

    private static readonly string[] TierNames =
    {
        "나무·돌", "석탄", "철·은", "수정", "마그마", "고대 유적"
    };

    // v4.1: 곡괭이 30단계(1~4단계 3, 5~8단계 4, ..., 28~30단계 10 → 총 189 서브레벨).
    private static readonly int[] PickaxeMaxSubLevels =
    {
        3, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 6, 6, 6, 6, 7, 7, 7, 7, 8, 8, 8, 8, 9, 9, 9, 10, 10, 10
    };

    // 서브레벨 순서로 평탄화한 189칸 표(index 0 = 1단계 Lv 1 ... 188 = 30단계 Lv 10).
    private static readonly int[] PickaxeDamageByStep =
    {
        1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 10, 11, 12, 13, 13,
        14, 16, 17, 17, 18, 20, 21, 21, 22, 24, 25, 25, 26, 28, 28,
        29, 30, 30, 33, 34, 34, 34, 35, 38, 38, 39, 40, 40, 43, 44,
        44, 44, 45, 49, 50, 50, 51, 51, 52, 56, 57, 57, 58, 58, 59,
        64, 65, 65, 66, 66, 67, 73, 74, 74, 75, 75, 76, 82, 82, 83,
        84, 84, 84, 85, 92, 92, 93, 94, 94, 94, 95, 103, 104, 104, 104,
        105, 106, 106, 114, 114, 115, 116, 116, 116, 117, 126, 127, 127, 128, 128,
        129, 129, 130, 140, 141, 141, 142, 142, 143, 143, 144, 155, 156, 156, 157,
        157, 158, 158, 159, 171, 172, 172, 173, 173, 174, 174, 175, 189, 190, 190,
        190, 191, 192, 192, 192, 193, 208, 208, 209, 210, 210, 210, 211, 212, 212,
        228, 228, 229, 230, 230, 230, 231, 232, 232, 250, 251, 251, 252, 252, 253,
        253, 254, 254, 255, 275, 276, 276, 277, 277, 278, 278, 279, 279, 280, 301,
        302, 302, 303, 303, 304, 304, 305, 305, 306
    };

    private static readonly float[] PickaxeAttacksPerSecondByStep =
    {
        2.0f, 2.02f, 2.03f, 2.06f, 2.08f, 2.09f, 2.12f, 2.14f, 2.15f, 2.19f, 2.2f, 2.22f, 2.25f, 2.27f, 2.29f,
        2.3f, 2.34f, 2.36f, 2.37f, 2.39f, 2.43f, 2.45f, 2.46f, 2.48f, 2.52f, 2.54f, 2.56f, 2.58f, 2.62f, 2.64f,
        2.66f, 2.68f, 2.7f, 2.74f, 2.76f, 2.78f, 2.8f, 2.82f, 2.86f, 2.88f, 2.9f, 2.93f, 2.95f, 2.99f, 3.01f,
        3.04f, 3.06f, 3.08f, 3.13f, 3.15f, 3.18f, 3.2f, 3.22f, 3.25f, 3.3f, 3.32f, 3.35f, 3.37f, 3.4f, 3.42f,
        3.47f, 3.5f, 3.53f, 3.55f, 3.58f, 3.61f, 3.66f, 3.69f, 3.72f, 3.74f, 3.77f, 3.8f, 3.86f, 3.89f, 3.91f,
        3.94f, 3.97f, 4.0f, 4.03f, 4.09f, 4.12f, 4.16f, 4.19f, 4.22f, 4.25f, 4.28f, 4.35f, 4.38f, 4.41f, 4.44f,
        4.48f, 4.51f, 4.55f, 4.61f, 4.65f, 4.68f, 4.72f, 4.75f, 4.79f, 4.82f, 4.9f, 4.93f, 4.97f, 5.01f, 5.05f,
        5.08f, 5.12f, 5.16f, 5.24f, 5.28f, 5.32f, 5.36f, 5.4f, 5.44f, 5.48f, 5.52f, 5.6f, 5.64f, 5.69f, 5.73f,
        5.77f, 5.81f, 5.86f, 5.9f, 5.99f, 6.04f, 6.08f, 6.13f, 6.17f, 6.22f, 6.27f, 6.31f, 6.41f, 6.46f, 6.5f,
        6.55f, 6.6f, 6.65f, 6.7f, 6.75f, 6.8f, 6.9f, 6.96f, 7.01f, 7.06f, 7.11f, 7.17f, 7.22f, 7.27f, 7.33f,
        7.44f, 7.5f, 7.55f, 7.61f, 7.67f, 7.72f, 7.78f, 7.84f, 7.9f, 8.02f, 8.08f, 8.14f, 8.2f, 8.26f, 8.32f,
        8.38f, 8.45f, 8.51f, 8.57f, 8.7f, 8.77f, 8.83f, 8.9f, 8.97f, 9.03f, 9.1f, 9.17f, 9.24f, 9.31f, 9.45f,
        9.52f, 9.59f, 9.66f, 9.73f, 9.81f, 9.88f, 9.95f, 10.03f, 10.1f
    };

    private static readonly float[] PickaxeRangeByStep =
    {
        1.15f, 1.16f, 1.16f, 1.19f, 1.19f, 1.2f, 1.22f, 1.23f, 1.23f, 1.26f, 1.27f, 1.27f, 1.3f, 1.31f, 1.31f,
        1.32f, 1.35f, 1.35f, 1.36f, 1.37f, 1.4f, 1.4f, 1.41f, 1.41f, 1.45f, 1.45f, 1.46f, 1.47f, 1.5f, 1.5f,
        1.51f, 1.52f, 1.52f, 1.56f, 1.56f, 1.57f, 1.58f, 1.59f, 1.62f, 1.63f, 1.64f, 1.64f, 1.65f, 1.69f, 1.69f,
        1.7f, 1.71f, 1.72f, 1.76f, 1.76f, 1.77f, 1.78f, 1.79f, 1.79f, 1.83f, 1.84f, 1.85f, 1.86f, 1.87f, 1.88f,
        1.92f, 1.93f, 1.93f, 1.94f, 1.95f, 1.96f, 2.0f, 2.01f, 2.02f, 2.03f, 2.04f, 2.05f, 2.09f, 2.1f, 2.11f,
        2.12f, 2.13f, 2.14f, 2.15f, 2.2f, 2.21f, 2.22f, 2.23f, 2.24f, 2.25f, 2.26f, 2.31f, 2.32f, 2.33f, 2.34f,
        2.35f, 2.36f, 2.37f, 2.42f, 2.44f, 2.45f, 2.46f, 2.47f, 2.48f, 2.49f, 2.55f, 2.56f, 2.57f, 2.58f, 2.59f,
        2.6f, 2.61f, 2.63f, 2.68f, 2.7f, 2.71f, 2.72f, 2.73f, 2.75f, 2.76f, 2.77f, 2.83f, 2.84f, 2.86f, 2.87f,
        2.88f, 2.9f, 2.91f, 2.92f, 2.99f, 3.0f, 3.01f, 3.03f, 3.04f, 3.05f, 3.07f, 3.08f, 3.15f, 3.16f, 3.18f,
        3.19f, 3.21f, 3.22f, 3.23f, 3.25f, 3.26f, 3.34f, 3.35f, 3.37f, 3.38f, 3.4f, 3.41f, 3.43f, 3.44f, 3.46f,
        3.53f, 3.55f, 3.57f, 3.58f, 3.6f, 3.61f, 3.63f, 3.65f, 3.66f, 3.74f, 3.76f, 3.78f, 3.79f, 3.81f, 3.83f,
        3.85f, 3.86f, 3.88f, 3.9f, 3.98f, 4.0f, 4.02f, 4.04f, 4.06f, 4.07f, 4.09f, 4.11f, 4.13f, 4.15f, 4.24f,
        4.26f, 4.28f, 4.3f, 4.32f, 4.34f, 4.35f, 4.37f, 4.39f, 4.41f
    };

    // 단계 안 행동 순서(step 0..9: 서브레벨 레벨업 → 마지막 행은 진화) × 원석 슬롯 0..4.
    private static readonly int[] PickaxeCostPattern =
    {
        1, 0, 0, 0, 0,
        2, 1, 0, 0, 0,
        2, 1, 1, 0, 0,
        3, 2, 1, 0, 0,
        3, 2, 1, 1, 0,
        4, 2, 2, 1, 0,
        4, 3, 2, 1, 1,
        5, 3, 2, 1, 1,
        5, 4, 3, 2, 1,
        6, 4, 3, 2, 1
    };

    private static readonly float[] PickaxeTierCostMultipliers = { 1f, 1.12f, 1.26f, 1.42f, 1.6f, 1.8f };

    // Pickaxes 폴더의 pickaxe_01..30을 파일명 순으로 30단계 칸에 연결한다(단계당 1장, 진화할 때만 스프라이트 변경).
    private static Sprite[] LoadPickaxeSprites()
    {
        if (!AssetDatabase.IsValidFolder(PickaxesSpriteFolder))
        {
            Warn($"곡괭이 스프라이트 폴더({PickaxesSpriteFolder})가 없어 단계별 외형은 비워 둡니다.");
            return null;
        }

        string[] paths = FindPngPaths(PickaxesSpriteFolder);
        var sprites = new List<(string Name, Sprite Sprite)>();
        foreach (string path in paths)
        {
            string fileName = Path.GetFileNameWithoutExtension(path);
            if (!fileName.StartsWith("pickaxe_", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            Sprite sprite = LoadFirstSprite(path);
            if (sprite != null)
            {
                sprites.Add((fileName, sprite));
            }
        }

        if (sprites.Count == 0)
        {
            Warn($"곡괭이 스프라이트(pickaxe_*)를 찾지 못했습니다. ({PickaxesSpriteFolder})");
            return null;
        }

        sprites.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
        var result = new Sprite[PickaxeDataSO.StageCount];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = i < sprites.Count ? sprites[i].Sprite : null;
        }

        if (sprites.Count < PickaxeDataSO.StageCount)
        {
            Warn($"곡괭이 스프라이트가 {sprites.Count}장뿐입니다(30장 필요). 찾은 순서대로 채웠습니다.");
        }

        return result;
    }

    private static readonly GeneralFacilityDraft[] GeneralFacilityDrafts =
    {
        new GeneralFacilityDraft("Facility_luck", "luck", "행운 증폭", FacilityEffectType.Luck, FacilityLabCategory.LuckRare,
            5, 15, 1.4f, 0.01f, 0, 0f, "stone_mine",
            new[] { new CostDraft("stone_pebble", 3), new CostDraft("stone_copper", 1) }),
        new GeneralFacilityDraft("Facility_value_multiplier", "value_multiplier", "원석 추가 획득", FacilityEffectType.ValueMultiplier, FacilityLabCategory.Mining,
            5, 20, 1.4f, 0.1f, 0, 0f, "coal_mine",
            new[] { new CostDraft("coal_scorched", 4), new CostDraft("coal_lignite", 2) }),
        new GeneralFacilityDraft("Facility_run_duration", "run_duration", "채굴 시간 연장", FacilityEffectType.RunDuration, FacilityLabCategory.ZoneTime,
            5, 12, 1.45f, 2f, 0, 0f, "stone_mine",
            new[] { new CostDraft("stone_pebble", 4), new CostDraft("stone_granite", 2) }),
        new GeneralFacilityDraft("Facility_spawn_expansion", "spawn_expansion", "광석 수 확장", FacilityEffectType.SpawnExpansion, FacilityLabCategory.ZoneTime,
            15, 15, 1.38f, 0f, 100, 1.5f, "coal_mine",
            new[] { new CostDraft("coal_scorched", 3), new CostDraft("coal_lignite", 2), new CostDraft("coal_bituminous", 1) }),
    };

    private static readonly DroneFacilityDraft[] DroneFacilityDrafts =
    {
        new DroneFacilityDraft("Facility_drone", "drone_damage", "드론 공격력", FacilityEffectType.DroneDamage, 20, 1.25f,
            1f, 0f, 1, 1.5f, 0.8f, "stone_mine",
            new[] { new CostDraft("stone_gravel", 4), new CostDraft("stone_pebble", 2) }),
        new DroneFacilityDraft("Facility_drone_attack_speed", "drone_attack_speed", "드론 공격 속도", FacilityEffectType.DroneAttackSpeed, 10, 1.28f,
            0.08f, 0f, 1, 1.5f, 0.8f, "stone_mine",
            new[] { new CostDraft("stone_gravel", 4), new CostDraft("stone_pebble", 3) }),
        new DroneFacilityDraft("Facility_drone_move_speed", "drone_move_speed", "드론 이동 속도", FacilityEffectType.DroneMoveSpeed, 10, 1.25f,
            0.2f, 0f, 1, 1.5f, 0.8f, "stone_mine",
            new[] { new CostDraft("stone_gravel", 4), new CostDraft("stone_granite", 1) }),
        new DroneFacilityDraft("Facility_drone_count", "drone_count", "드론 개수", FacilityEffectType.DroneCount, 5, 1.5f,
            0f, 0f, 1, 1.5f, 0.8f, "stone_mine",
            new[] { new CostDraft("stone_gravel", 6), new CostDraft("stone_pebble", 4), new CostDraft("stone_granite", 2) }),
        new DroneFacilityDraft("Facility_drone_radius", "drone_radius", "드론 타격 범위", FacilityEffectType.DroneRadius, 10, 1.25f,
            0.08f, 0f, 1, 1.5f, 0.8f, "coal_mine",
            new[] { new CostDraft("coal_scorched", 4), new CostDraft("coal_lignite", 2) }),
        new DroneFacilityDraft("Facility_drone_luck_crit", "drone_luck_crit", "드론 행운·치명타", FacilityEffectType.DroneLuckCrit, 5, 1.45f,
            0.05f, 0.04f, 1, 1.5f, 0.8f, "iron_silver_mine",
            new[] { new CostDraft("iron_dolomite", 4), new CostDraft("iron_ore", 3) }),
        new DroneFacilityDraft("Facility_drone_smart_target", "drone_smart_target", "목표 자동 선택", FacilityEffectType.DroneSmartTarget, 1, 1f,
            0f, 0f, 1, 1.5f, 0.8f, "iron_silver_mine",
            new[] { new CostDraft("iron_dolomite", 6), new CostDraft("iron_ore", 4), new CostDraft("iron_nickel", 2) }),
        new DroneFacilityDraft("Facility_drone_overclock", "drone_overclock", "연속 채굴 가속", FacilityEffectType.DroneOverclock, 5, 1.5f,
            0.03f, 0f, 1, 1.5f, 0.8f, "crystal_mine",
            new[] { new CostDraft("crystal_clear_quartz", 4), new CostDraft("crystal_amethyst", 2) }),
    };

    // 반환 순서: 드론 8종(인덱스 0 = Facility_drone = 드론 공격력) → 일반 연구 4종. HubPresenter가 IsDroneUpgrade로 나눈다.
    private static FacilityUpgradeSO[] EnsureFacilities()
    {
        var result = new List<FacilityUpgradeSO>(DroneFacilityDrafts.Length + GeneralFacilityDrafts.Length);
        foreach (DroneFacilityDraft draft in DroneFacilityDrafts)
        {
            FacilityUpgradeSO asset = EnsureDroneFacility(draft);
            if (asset != null)
            {
                result.Add(asset);
            }
        }

        foreach (GeneralFacilityDraft draft in GeneralFacilityDrafts)
        {
            FacilityUpgradeSO asset = EnsureGeneralFacility(draft);
            if (asset != null)
            {
                result.Add(asset);
            }
        }

        return result.ToArray();
    }

    private static FacilityUpgradeSO EnsureDroneFacility(DroneFacilityDraft draft)
    {
        string path = $"{FacilitiesFolder}/{draft.AssetName}.asset";
        FacilityUpgradeSO asset = AssetDatabase.LoadAssetAtPath<FacilityUpgradeSO>(path);
        bool created = asset == null;
        if (created)
        {
            if (AssetDatabase.LoadMainAssetAtPath(path) != null)
            {
                Warn($"다른 형식의 에셋이 있어 건너뜁니다: {path}");
                return null;
            }

            asset = ScriptableObject.CreateInstance<FacilityUpgradeSO>();
            AssetDatabase.CreateAsset(asset, path);
        }

        var so = new SerializedObject(asset);
        bool changed = false;
        changed |= SetString(so, "_id", draft.Id, path);
        changed |= SetString(so, "_displayName", draft.DisplayName, path);
        changed |= SetInt(so, "_category", 0, path);
        changed |= SetInt(so, "_labCategory", (int)FacilityLabCategory.Drone, path);
        changed |= SetInt(so, "_effectType", (int)draft.EffectType, path);
        changed |= SetInt(so, "_maxLevel", draft.MaxLevel, path);
        changed |= SetFloat(so, "_costGrowth", draft.CostGrowth, path);
        changed |= SetString(so, "_oreCostZoneId", draft.ZoneId, path);
        changed |= SetOreCostArray(so, "_baseOreCost", draft.BaseOreCost, path);
        changed |= SetFloat(so, "_valuePerLevel", draft.ValuePerLevel, path);
        changed |= SetInt(so, "_spawnCountPerLevel", 0, path);
        changed |= SetFloat(so, "_mapWidthPerLevel", 0f, path);
        changed |= SetInt(so, "_droneBaseDamage", draft.DroneBaseDamage, path);
        changed |= SetInt(so, "_droneDamagePerLevel", draft.DroneBaseDamage, path);
        changed |= SetFloat(so, "_droneBaseSpeed", draft.DroneBaseSpeed, path);
        changed |= SetFloat(so, "_droneSpeedPerLevel", draft.ValuePerLevel, path);
        changed |= SetFloat(so, "_droneBaseRadius", draft.DroneBaseRadius, path);
        changed |= SetFloat(so, "_droneRadiusPerLevel", draft.ValuePerLevel, path);
        changed |= SetFloat(so, "_bonusDropChancePerLevel", draft.BonusDropChancePerLevel, path);
        if (changed)
        {
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
        }

        CountAsset(created, changed);
        return asset;
    }

    private static FacilityUpgradeSO EnsureGeneralFacility(GeneralFacilityDraft draft)
    {
        string path = $"{FacilitiesFolder}/{draft.AssetName}.asset";
        FacilityUpgradeSO asset = AssetDatabase.LoadAssetAtPath<FacilityUpgradeSO>(path);
        bool created = asset == null;
        if (created)
        {
            if (AssetDatabase.LoadMainAssetAtPath(path) != null)
            {
                Warn($"다른 형식의 에셋이 있어 건너뜁니다: {path}");
                return null;
            }

            asset = ScriptableObject.CreateInstance<FacilityUpgradeSO>();
            AssetDatabase.CreateAsset(asset, path);
        }

        var so = new SerializedObject(asset);
        bool changed = false;
        if (created)
        {
            changed |= SetString(so, "_id", draft.Id, path);
            changed |= SetString(so, "_displayName", draft.DisplayName, path);
            changed |= SetInt(so, "_category", (int)FacilityCategory.Lab, path);
            changed |= SetInt(so, "_effectType", (int)draft.EffectType, path);
            changed |= SetInt(so, "_maxLevel", draft.MaxLevel, path);
            changed |= SetInt(so, "_baseCost", draft.BaseCost, path);
            changed |= SetFloat(so, "_valuePerLevel", draft.ValuePerLevel, path);
            changed |= SetInt(so, "_spawnCountPerLevel", draft.SpawnCountPerLevel, path);
            changed |= SetFloat(so, "_mapWidthPerLevel", draft.MapWidthPerLevel, path);
        }
        else if (asset.Id == draft.Id)
        {
            changed |= SetString(so, "_displayName", draft.DisplayName, path);
        }

        if (asset.Id == draft.Id)
        {
            changed |= SetInt(so, "_labCategory", (int)draft.LabCategory, path);
            changed |= SetFloat(so, "_costGrowth", draft.CostGrowth, path);
            changed |= SetString(so, "_oreCostZoneId", draft.ZoneId, path);
            changed |= SetOreCostArray(so, "_baseOreCost", draft.BaseOreCost, path);
        }

        if (changed)
        {
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
        }

        CountAsset(created, changed);
        return asset;
    }

    // ---- 광산 6곳 = 36종(일반 5 + 희귀 1) — v4 아트는 각 광산 폴더의 *_rock.png / *_gem.png —
    private static readonly ZoneDraft[] ZoneDrafts =
    {
        new ZoneDraft("MineZone_StoneMine", "stone_mine", "돌 광산", 0, 0x1C212E, "01-stone", "entrance_stone.png", "floor_stone.png",
            new CostDraft[0],
            new[]
            {
                new OreSeed("OreData_Stone_Gravel", "stone_gravel", "자갈", "stone_01_gravel", 3, 1, 45f, MasteryStatType.DamagePercent, 0.003f),
                new OreSeed("OreData_Stone_Pebble", "stone_pebble", "조약돌", "stone_02_pebble", 4, 2, 25f, MasteryStatType.AttackSpeed, 0.002f),
                new OreSeed("OreData_Stone_Granite", "stone_granite", "화강암", "stone_03_granite", 5, 4, 16f, MasteryStatType.RangePercent, 0.002f),
                new OreSeed("OreData_Stone_CopperShard", "stone_copper", "구리 조각", "stone_04_copper", 7, 8, 9f, MasteryStatType.ValueMultiplier, 0.003f),
                new OreSeed("OreData_Stone_IronOre", "stone_iron", "철 원석", "stone_05_iron", 10, 15, 5f, MasteryStatType.DroneDamagePercent, 0.004f),
            },
            new OreSeed("OreData_Stone_QuartzCore", "stone_quartz_core", "거대 석영 핵", "stone_06_rare_quartz", 10, 25, 0f, MasteryStatType.FinalDamagePercent, 0.008f)),
        new ZoneDraft("MineZone_CoalMine", "coal_mine", "석탄 탄광", 500, 0x1E1B18, "02-coal", "entrance_coal.png", "floor_coal.png",
            new[] { new CostDraft("stone_gravel", 12), new CostDraft("stone_pebble", 8), new CostDraft("stone_granite", 5), new CostDraft("stone_copper", 3), new CostDraft("stone_iron", 1) },
            new[]
            {
                new OreSeed("OreData_Coal_ScorchedStone", "coal_scorched", "그을린 돌", "coal_01_charred_stone", 8, 3, 45f, MasteryStatType.DamagePercent, 0.005f),
                new OreSeed("OreData_Coal_Lignite", "coal_lignite", "갈탄", "coal_02_lignite", 10, 5, 25f, MasteryStatType.AttackSpeed, 0.004f),
                new OreSeed("OreData_Coal_Bituminous", "coal_bituminous", "석탄", "coal_03_coal", 13, 10, 16f, MasteryStatType.CritChance, 0.001f),
                new OreSeed("OreData_Coal_Graphite", "coal_graphite", "흑연", "coal_04_graphite", 18, 20, 9f, MasteryStatType.ValueMultiplier, 0.005f),
                new OreSeed("OreData_Coal_Anthracite", "coal_anthracite", "무연탄", "coal_05_anthracite", 25, 38, 5f, MasteryStatType.DroneAttackSpeedPercent, 0.005f),
            },
            new OreSeed("OreData_Coal_SunDiamond", "coal_sun_diamond", "태양 다이아", "coal_06_rare_sun_diamond", 25, 63, 0f, MasteryStatType.FinalDamagePercent, 0.012f)),
        new ZoneDraft("MineZone_IronSilverMine", "iron_silver_mine", "철·은 광산", 2500, 0x1B222C, "03-iron", "entrance_iron.png", "floor_iron.png",
            new[] { new CostDraft("coal_scorched", 12), new CostDraft("coal_lignite", 8), new CostDraft("coal_bituminous", 5), new CostDraft("coal_graphite", 3), new CostDraft("coal_anthracite", 2) },
            new[]
            {
                new OreSeed("OreData_IronSilver_Dolomite", "iron_dolomite", "백운암", "iron_01_dolomite", 18, 6, 45f, MasteryStatType.DamagePercent, 0.008f),
                new OreSeed("OreData_IronSilver_IronOre", "iron_ore", "철광석", "iron_02_iron_ore", 24, 12, 25f, MasteryStatType.AttackSpeed, 0.006f),
                new OreSeed("OreData_IronSilver_Nickel", "iron_nickel", "니켈", "iron_03_nickel", 30, 24, 16f, MasteryStatType.RangePercent, 0.004f),
                new OreSeed("OreData_IronSilver_SilverOre", "iron_silver_ore", "은광석", "iron_04_silver", 42, 48, 9f, MasteryStatType.ValueMultiplier, 0.008f),
                new OreSeed("OreData_IronSilver_MithrilShard", "iron_mithril", "미스릴 조각", "iron_05_mithril", 60, 90, 5f, MasteryStatType.DroneDamagePercent, 0.01f),
            },
            new OreSeed("OreData_IronSilver_MoonlightPlatinum", "iron_platinum", "월광 백금", "iron_06_rare_moon_platinum", 60, 150, 0f, MasteryStatType.FinalDamagePercent, 0.018f)),
        new ZoneDraft("MineZone_CrystalMine", "crystal_mine", "수정 동굴", 12000, 0x1E1930, "04-crystal", "entrance_crystal.png", "floor_crystal.png",
            new[] { new CostDraft("iron_dolomite", 14), new CostDraft("iron_ore", 10), new CostDraft("iron_nickel", 6), new CostDraft("iron_silver_ore", 4), new CostDraft("iron_mithril", 2) },
            new[]
            {
                new OreSeed("OreData_Crystal_ClearQuartz", "crystal_clear_quartz", "투명 석영", "crystal_01_clear_quartz", 45, 14, 45f, MasteryStatType.DamagePercent, 0.012f),
                new OreSeed("OreData_Crystal_Amethyst", "crystal_amethyst", "자수정", "crystal_02_amethyst", 60, 28, 25f, MasteryStatType.AttackSpeed, 0.009f),
                new OreSeed("OreData_Crystal_BlueJade", "crystal_blue_jade", "청옥", "crystal_03_sapphire", 75, 56, 16f, MasteryStatType.CritChance, 0.002f),
                new OreSeed("OreData_Crystal_Jade", "crystal_jade", "비취", "crystal_04_jade", 105, 112, 9f, MasteryStatType.ValueMultiplier, 0.012f),
                new OreSeed("OreData_Crystal_Adamantite", "crystal_adamantite", "아다만타이트", "crystal_05_adamantite", 150, 210, 5f, MasteryStatType.DroneCritPercent, 0.003f),
            },
            new OreSeed("OreData_Crystal_NebulaCrystal", "crystal_nebula", "성운 크리스탈", "crystal_06_rare_nebula_crystal", 150, 350, 0f, MasteryStatType.FinalDamagePercent, 0.025f)),
        new ZoneDraft("MineZone_MagmaDepths", "magma_depths", "마그마 심층", 60000, 0x2B1618, "05-magma", "entrance_magma.png", "floor_magma.png",
            new[] { new CostDraft("crystal_clear_quartz", 16), new CostDraft("crystal_amethyst", 12), new CostDraft("crystal_blue_jade", 8), new CostDraft("crystal_jade", 5), new CostDraft("crystal_adamantite", 3) },
            new[]
            {
                new OreSeed("OreData_Magma_Basalt", "magma_basalt", "현무암", "magma_01_basalt", 120, 35, 45f, MasteryStatType.DamagePercent, 0.018f),
                new OreSeed("OreData_Magma_Sulfur", "magma_sulfur", "유황", "magma_02_sulfur", 160, 70, 25f, MasteryStatType.AttackSpeed, 0.013f),
                new OreSeed("OreData_Magma_Hematite", "magma_hematite", "적철석", "magma_03_hematite", 200, 140, 16f, MasteryStatType.CritDamagePercent, 0.012f),
                new OreSeed("OreData_Magma_Obsidian", "magma_obsidian", "흑요석", "magma_04_obsidian", 280, 280, 9f, MasteryStatType.ValueMultiplier, 0.016f),
                new OreSeed("OreData_Magma_RubyRough", "magma_ruby", "루비 원석", "magma_05_ruby", 400, 525, 5f, MasteryStatType.DroneDamagePercent, 0.018f),
            },
            new OreSeed("OreData_Magma_FlameHeart", "magma_flame_heart", "화염의 심장", "magma_06_rare_flame_heart", 400, 875, 0f, MasteryStatType.FinalDamagePercent, 0.035f)),
        new ZoneDraft("MineZone_AncientRuins", "ancient_ruins", "고대 유적", 300000, 0x132629, "06-ancient", "entrance_ancient.png", "floor_ancient.png",
            new[] { new CostDraft("magma_basalt", 20), new CostDraft("magma_sulfur", 14), new CostDraft("magma_hematite", 10), new CostDraft("magma_obsidian", 6), new CostDraft("magma_ruby", 4) },
            new[]
            {
                new OreSeed("OreData_Ancient_Sandstone", "ancient_sandstone", "사암", "ancient_01_sandstone", 300, 90, 45f, MasteryStatType.DamagePercent, 0.025f),
                new OreSeed("OreData_Ancient_BronzeFragment", "ancient_bronze", "청동 파편", "ancient_02_bronze", 400, 180, 25f, MasteryStatType.AttackSpeed, 0.018f),
                new OreSeed("OreData_Ancient_GoldOre", "ancient_gold", "금광석", "ancient_03_gold", 500, 360, 16f, MasteryStatType.CritDamagePercent, 0.025f),
                new OreSeed("OreData_Ancient_Orichalcum", "ancient_orichalcum", "오리할콘", "ancient_04_orichalcum", 700, 720, 9f, MasteryStatType.ValueMultiplier, 0.022f),
                new OreSeed("OreData_Ancient_AetherCrystal", "ancient_aether", "에테르 결정", "ancient_05_ether", 1000, 1350, 5f, MasteryStatType.DroneDamagePercent, 0.025f),
            },
            new OreSeed("OreData_Ancient_Core", "ancient_core", "고대 코어", "ancient_06_rare_ancient_core", 1000, 2250, 0f, MasteryStatType.FinalDamagePercent, 0.05f)),
    };

    private static void EnsureContent(out MineZoneSO[] zones, out OreDataSO[] ores)
    {
        var zoneAssets = new List<MineZoneSO>(ZoneDrafts.Length);
        var allOres = new List<OreDataSO>(ZoneDrafts.Length * 6);

        foreach (ZoneDraft draft in ZoneDrafts)
        {
            var regular = new OreDataSO[draft.RegularOres.Length];
            for (int i = 0; i < draft.RegularOres.Length; i++)
            {
                regular[i] = EnsureOre(draft.ArtFolder, draft.RegularOres[i], false);
                allOres.Add(regular[i]);
            }

            OreDataSO rare = EnsureOre(draft.ArtFolder, draft.RareOre, true);
            allOres.Add(rare);
            zoneAssets.Add(EnsureZone(draft, regular, rare));
        }

        zones = zoneAssets.ToArray();
        ores = allOres.ToArray();
    }

    // 광석 1종: 맵 스프라이트(_sprite) = *_rock.png, 도감/원석 이미지(_gemSprite) = *_gem.png,
    // 희귀 광석은 클로즈업(_closeUpSprite)도 *_gem.png(512×512)을 쓴다. 틴트는 흰색.
    private static OreDataSO EnsureOre(string artFolder, OreSeed seed, bool isRare)
    {
        string path = $"{OresDataFolder}/{seed.AssetName}.asset";
        OreDataSO ore = AssetDatabase.LoadAssetAtPath<OreDataSO>(path);
        bool created = ore == null;
        if (created)
        {
            if (AssetDatabase.LoadMainAssetAtPath(path) != null)
            {
                Warn($"다른 형식의 에셋이 있어 건너뜁니다: {path}");
                return null;
            }

            ore = ScriptableObject.CreateInstance<OreDataSO>();
            AssetDatabase.CreateAsset(ore, path);
        }

        Sprite rock = LoadFirstSprite($"{OresSpriteFolder}/{artFolder}/{seed.ArtStem}_rock.png");
        Sprite gem = LoadFirstSprite($"{OresSpriteFolder}/{artFolder}/{seed.ArtStem}_gem.png");
        if (rock == null || gem == null)
        {
            Warn($"{seed.ArtStem}의 rock/gem 스프라이트를 찾지 못했습니다. ({OresSpriteFolder}/{artFolder})");
        }

        var so = new SerializedObject(ore);
        bool changed = false;
        changed |= SetString(so, "_id", seed.Id, path);
        changed |= SetString(so, "_displayName", seed.DisplayName, path);
        if (rock != null)
        {
            changed |= SetObject(so, "_sprite", rock, path);
        }

        if (gem != null)
        {
            changed |= SetObject(so, "_gemSprite", gem, path);
        }

        changed |= SetColor(so, "_tintColor", Color.white, path);
        changed |= SetInt(so, "_maxHp", seed.MaxHp, path);
        changed |= SetInt(so, "_value", seed.Value, path);
        changed |= SetFloat(so, "_spawnWeight", seed.SpawnWeight, path);
        changed |= SetBool(so, "_isRareEvent", isRare, path);
        changed |= SetInt(so, "_masteryXpPerLevel", isRare ? 5 : 3, path);
        // v4.1: 확정된 도감 원석 36종 능력치(레벨당 %). 36종 모두 표에 따라 자동 주입한다.
        changed |= SetInt(so, "_masteryStatType", (int)seed.MasteryStat, path);
        changed |= SetFloat(so, "_masteryBonusPerLevel", seed.MasteryBonus, path);
        changed |= SetObject(so, "_closeUpSprite", isRare ? gem : null, path);
        if (changed)
        {
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(ore);
        }

        CountAsset(created, changed);
        return ore;
    }

    private static MineZoneSO EnsureZone(ZoneDraft draft, OreDataSO[] regularOres, OreDataSO rareOre)
    {
        string path = $"{ZonesFolder}/{draft.AssetName}.asset";
        MineZoneSO zone = AssetDatabase.LoadAssetAtPath<MineZoneSO>(path);
        bool created = zone == null;
        if (created)
        {
            if (AssetDatabase.LoadMainAssetAtPath(path) != null)
            {
                Warn($"다른 형식의 에셋이 있어 건너뜁니다: {path}");
                return null;
            }

            zone = ScriptableObject.CreateInstance<MineZoneSO>();
            AssetDatabase.CreateAsset(zone, path);
        }

        Sprite entrance = LoadFirstSprite($"{EntrancesSpriteFolder}/{draft.EntranceFile}");
        Sprite floor = LoadFirstSprite($"{FloorsSpriteFolder}/{draft.FloorFile}");
        string hubFile = draft.EntranceFile.Replace("entrance_", "hub_bg_");
        Sprite hubBackground = LoadFirstSprite($"{HubBackgroundFolder}/{hubFile}");
        if (hubBackground == null)
        {
            Warn($"{draft.ZoneName}의 허브 배경을 찾지 못했습니다. {hubFile}");
        }
        if (entrance == null || floor == null)
        {
            Warn($"{draft.ZoneName}의 입구/바닥 스프라이트를 찾지 못했습니다. ({draft.EntranceFile}, {draft.FloorFile})");
        }

        var so = new SerializedObject(zone);
        bool changed = false;
        changed |= SetString(so, "_zoneId", draft.ZoneId, path);
        changed |= SetString(so, "_zoneName", draft.ZoneName, path);
        changed |= SetInt(so, "_unlockCost", draft.UnlockCost, path);
        changed |= SetOreCostArray(so, "_unlockOreCost", draft.UnlockOreCost, path);
        changed |= SetObjectArray(so, "_regularOres", regularOres, path);
        changed |= SetObjectArray(so, "_rareEventOres", new Object[] { rareOre }, path);
        changed |= SetColor(so, "_backgroundColor", FromHex(draft.BackgroundHex), path);
        if (entrance != null)
        {
            changed |= SetObject(so, "_entranceSprite", entrance, path);
            // 기존 미리보기 슬롯도 같은 입구 이미지로 맞춰 둔다.
            changed |= SetObject(so, "_previewSprite", entrance, path);
        }

        if (hubBackground != null)
        {
            changed |= SetObject(so, "_hubBackgroundSprite", hubBackground, path);
        }

        if (floor != null)
        {
            changed |= SetObject(so, "_floorSprite", floor, path);
        }

        if (changed)
        {
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(zone);
        }

        CountAsset(created, changed);
        return zone;
    }

    private static Color FromHex(int rgb)
    {
        return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
    }

    // GameBootstrap의 데이터·월드 참조를 한 번에 배선한다(UI 참조는 BuildAllUi가 채운다).
    private static void WireBootstrap(GameBootstrap bootstrap, MineConfigSO config, SkillNodeSO[] skills,
                                      FacilityUpgradeSO[] facilities, PickaxeDataSO pickaxe, MineZoneSO[] zones,
                                      OreDataSO[] ores, WorldRefs world, OreView orePrefab, OrePickupView pickupPrefab)
    {
        var so = new SerializedObject(bootstrap);
        SetObject(so, "_config", config, "GameBootstrap");
        SetObjectArray(so, "_oreTable", ores, "GameBootstrap");
        SetObjectArray(so, "_zones", zones, "GameBootstrap");
        SetObjectArray(so, "_skillNodes", skills, "GameBootstrap");
        SetObjectArray(so, "_facilities", facilities, "GameBootstrap");
        SetObject(so, "_pickaxeData", pickaxe, "GameBootstrap");
        SetObject(so, "_orePrefab", orePrefab, "GameBootstrap");
        SetObject(so, "_oreRoot", world.OreRoot, "GameBootstrap");
        SetObject(so, "_simulation", world.Simulation, "GameBootstrap");
        SetObject(so, "_cursor", world.Cursor, "GameBootstrap");
        SetObject(so, "_pickupService", world.PickupService, "GameBootstrap");
        SetObject(so, "_bagTarget", world.BagTarget, "GameBootstrap");
        SetObject(so, "_droneController", world.Drone, "GameBootstrap");
        SetObject(so, "_bombService", world.Bomb, "GameBootstrap");
        SetObject(so, "_rareEventController", world.RareEventController, "GameBootstrap");
        SetObject(so, "_audioService", world.Audio, "GameBootstrap");
        SetObject(so, "_gameFeelService", world.Feel, "GameBootstrap");
        SetObject(so, "_flow", world.Flow, "GameBootstrap");
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(bootstrap);
    }

    // ---------------------------------------------------------------------
    // 직렬화 필드 설정 헬퍼(필드 이름이 어그나면 조용히 넘기지 않고 경고)
    // ---------------------------------------------------------------------

    private static SerializedProperty RequireProperty(SerializedObject so, string field, string context)
    {
        SerializedProperty property = so.FindProperty(field);
        if (property == null)
        {
            string label = string.IsNullOrEmpty(context) ? so.targetObject.GetType().Name : context;
            Warn($"{label}에 {field} 필드가 없어 건너뜁니다.");
        }

        return property;
    }

    private static bool SetObject(SerializedObject so, string field, Object value, string context = null)
    {
        SerializedProperty property = RequireProperty(so, field, context);
        if (property == null || property.objectReferenceValue == value)
        {
            return false;
        }

        property.objectReferenceValue = value;
        return true;
    }

    private static bool SetRef(SerializedObject so, string field, Object value)
    {
        return SetObject(so, field, value, so.targetObject.GetType().Name);
    }

    private static bool SetObjectArray(SerializedObject so, string field, Object[] values, string context = null)
    {
        SerializedProperty property = RequireProperty(so, field, context);
        if (property == null)
        {
            return false;
        }

        bool isSame = property.arraySize == values.Length;
        if (isSame)
        {
            for (int i = 0; i < values.Length; i++)
            {
                if (property.GetArrayElementAtIndex(i).objectReferenceValue != values[i])
                {
                    isSame = false;
                    break;
                }
            }
        }

        if (isSame)
        {
            return false;
        }

        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        return true;
    }

    private static bool SetString(SerializedObject so, string field, string value, string context = null)
    {
        SerializedProperty property = RequireProperty(so, field, context);
        if (property == null || property.stringValue == value)
        {
            return false;
        }

        property.stringValue = value;
        return true;
    }

    private static bool SetInt(SerializedObject so, string field, int value, string context = null)
    {
        SerializedProperty property = RequireProperty(so, field, context);
        if (property == null || property.intValue == value)
        {
            return false;
        }

        property.intValue = value;
        return true;
    }

    private static bool SetFloat(SerializedObject so, string field, float value, string context = null)
    {
        SerializedProperty property = RequireProperty(so, field, context);
        if (property == null || Mathf.Abs(property.floatValue - value) < 0.0001f)
        {
            return false;
        }

        property.floatValue = value;
        return true;
    }

    private static bool SetBool(SerializedObject so, string field, bool value, string context = null)
    {
        SerializedProperty property = RequireProperty(so, field, context);
        if (property == null || property.boolValue == value)
        {
            return false;
        }

        property.boolValue = value;
        return true;
    }

    private static bool SetVector2(SerializedObject so, string field, Vector2 value, string context = null)
    {
        SerializedProperty property = RequireProperty(so, field, context);
        if (property == null)
        {
            return false;
        }

        if ((property.vector2Value - value).sqrMagnitude < 0.0001f)
        {
            return false;
        }

        property.vector2Value = value;
        return true;
    }

    private static bool SetColor(SerializedObject so, string field, Color value, string context = null)
    {
        SerializedProperty property = RequireProperty(so, field, context);
        if (property == null)
        {
            return false;
        }

        Color current = property.colorValue;
        if (Mathf.Abs(current.r - value.r) < 0.0001f && Mathf.Abs(current.g - value.g) < 0.0001f &&
            Mathf.Abs(current.b - value.b) < 0.0001f && Mathf.Abs(current.a - value.a) < 0.0001f)
        {
            return false;
        }

        property.colorValue = value;
        return true;
    }

    private static bool SetStringArray(SerializedObject so, string field, string[] values, string context = null)
    {
        SerializedProperty property = RequireProperty(so, field, context);
        if (property == null)
        {
            return false;
        }

        bool isSame = property.arraySize == values.Length;
        if (isSame)
        {
            for (int i = 0; i < values.Length; i++)
            {
                if (property.GetArrayElementAtIndex(i).stringValue != values[i])
                {
                    isSame = false;
                    break;
                }
            }
        }

        if (isSame)
        {
            return false;
        }

        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            property.GetArrayElementAtIndex(i).stringValue = values[i];
        }

        return true;
    }

    private static bool SetIntArray(SerializedObject so, string field, int[] values, string context = null)
    {
        SerializedProperty property = RequireProperty(so, field, context);
        if (property == null)
        {
            return false;
        }

        bool isSame = property.arraySize == values.Length;
        if (isSame)
        {
            for (int i = 0; i < values.Length; i++)
            {
                if (property.GetArrayElementAtIndex(i).intValue != values[i])
                {
                    isSame = false;
                    break;
                }
            }
        }

        if (isSame)
        {
            return false;
        }

        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            property.GetArrayElementAtIndex(i).intValue = values[i];
        }

        return true;
    }

    private static bool SetFloatArray(SerializedObject so, string field, float[] values, string context = null)
    {
        SerializedProperty property = RequireProperty(so, field, context);
        if (property == null)
        {
            return false;
        }

        bool isSame = property.arraySize == values.Length;
        if (isSame)
        {
            for (int i = 0; i < values.Length; i++)
            {
                if (Mathf.Abs(property.GetArrayElementAtIndex(i).floatValue - values[i]) > 0.0001f)
                {
                    isSame = false;
                    break;
                }
            }
        }

        if (isSame)
        {
            return false;
        }

        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            property.GetArrayElementAtIndex(i).floatValue = values[i];
        }

        return true;
    }

    private static bool SetOreCostArray(SerializedObject so, string field, CostDraft[] values, string context = null)
    {
        SerializedProperty property = RequireProperty(so, field, context);
        if (property == null)
        {
            return false;
        }

        CostDraft[] safe = values ?? Array.Empty<CostDraft>();
        bool isSame = property.arraySize == safe.Length;
        if (isSame)
        {
            for (int i = 0; i < safe.Length; i++)
            {
                SerializedProperty element = property.GetArrayElementAtIndex(i);
                SerializedProperty oreId = element.FindPropertyRelative("OreId");
                SerializedProperty amount = element.FindPropertyRelative("Amount");
                if (oreId == null || amount == null ||
                    oreId.stringValue != safe[i].OreId || amount.intValue != safe[i].Amount)
                {
                    isSame = false;
                    break;
                }
            }
        }

        if (isSame)
        {
            return false;
        }

        property.arraySize = safe.Length;
        for (int i = 0; i < safe.Length; i++)
        {
            SerializedProperty element = property.GetArrayElementAtIndex(i);
            element.FindPropertyRelative("OreId").stringValue = safe[i].OreId;
            element.FindPropertyRelative("Amount").intValue = safe[i].Amount;
        }

        return true;
    }

    // ---------------------------------------------------------------------
    // 5) v4 UI — 9-slice 스킨·아이콘 8종·이벤트 시스템·캔버스·HUD
    // ---------------------------------------------------------------------

    private static void LoadUiSprites()
    {
        s_PanelFrame = LoadBoldSprite("panel_slate");
        s_WoodPanel = LoadBoldSprite("panel_wood");
        s_CreamPanel = LoadBoldSprite("panel_cream");
        s_ButtonPrimary = LoadBoldSprite("btn_gold");
        s_ButtonSecondary = LoadBoldSprite("btn_wood");
        s_ButtonEvolve = LoadBoldSprite("btn_green");
        s_ButtonDanger = LoadBoldSprite("btn_red");
        s_NodeActive = LoadBoldSprite("node_active");
        s_NodeLocked = LoadBoldSprite("node_locked");
        s_Track = LoadBoldSprite("bar_track");
        s_GreenFill = LoadBoldSprite("bar_fill_green");
        s_GoldFill = LoadBoldSprite("bar_fill_gold");
        s_IconBag = LoadFirstSprite(UiSpriteFolder + "/icon_bag.png");
        s_IconPause = LoadFirstSprite(UiSpriteFolder + "/icon_pause.png");
        s_IconSettings = LoadFirstSprite(UiSpriteFolder + "/icon_settings.png");
        s_IconPickaxe = LoadFirstSprite(UiSpriteFolder + "/icon_pickaxe.png");
        s_IconSkill = LoadFirstSprite(UiSpriteFolder + "/icon_skill.png");
        s_IconLab = LoadFirstSprite(UiSpriteFolder + "/icon_lab.png");
        s_IconEncyclopedia = LoadFirstSprite(UiSpriteFolder + "/icon_encyclopedia.png");
        s_IconLock = LoadFirstSprite(UiSpriteFolder + "/icon_lock.png");

        foreach (string missing in new[]
                 {
                     s_IconBag == null ? "icon_bag" : null,
                     s_IconPause == null ? "icon_pause" : null,
                     s_IconSettings == null ? "icon_settings" : null,
                     s_IconPickaxe == null ? "icon_pickaxe" : null,
                     s_IconSkill == null ? "icon_skill" : null,
                     s_IconLab == null ? "icon_lab" : null,
                     s_IconEncyclopedia == null ? "icon_encyclopedia" : null,
                     s_IconLock == null ? "icon_lock" : null,
                 })
        {
            if (missing != null)
            {
                Warn($"UI 스킨 스프라이트 {missing}을 찾지 못해 단색 폴백으로 그립니다. ({UiSpriteFolder})");
            }
        }
    }

    private static Sprite LoadBoldSprite(string key)
    {
        string path = $"{BoldFolder}/ui_bold_{key}.png";
        Sprite sprite = LoadFirstSprite(path);
        if (sprite == null)
        {
            Warn($"굵은 도트 스프라이트를 찾지 못했습니다. {path}");
        }

        return sprite;
    }

    private static Font ResolveKoreanFont()
    {
        Font bold = AssetDatabase.LoadAssetAtPath<Font>(FontFolder + "/Galmuri11-Bold.ttf");
        if (bold != null)
        {
            return bold;
        }

        Warn("Galmuri11-Bold.ttf를 찾지 못해 다른 한글 폰트를 사용합니다.");
        if (AssetDatabase.IsValidFolder(FontFolder))
        {
            string[] guids = AssetDatabase.FindAssets("t:Font", new[] { FontFolder });
            Font anyFont = null;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Font font = AssetDatabase.LoadAssetAtPath<Font>(path);
                if (font == null)
                {
                    continue;
                }

                string fileName = Path.GetFileNameWithoutExtension(path);
                for (int i = 0; i < FontNameHints.Length; i++)
                {
                    if (fileName.IndexOf(FontNameHints[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return font;
                    }
                }

                anyFont ??= font;
            }

            if (anyFont != null)
            {
                return anyFont;
            }
        }

        Warn($"한글 폰트를 {FontFolder}/에서 찾지 못해 LegacyRuntime.ttf로 대체합니다. " +
             "Galmuri11-Bold.ttf를 복구한 뒤 이 툴을 다시 실행하세요. 한글이 □로 보일 수 있습니다.");
        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    private static void ApplyKoreanFontToCanvas(GameObject canvasObject)
    {
        if (s_KoreanFont == null || canvasObject == null)
        {
            return;
        }

        foreach (Text text in canvasObject.GetComponentsInChildren<Text>(true))
        {
            if (text.font != s_KoreanFont)
            {
                text.font = s_KoreanFont;
                EditorUtility.SetDirty(text);
            }
        }
    }

    private static void EnsureEventSystem(Scene scene)
    {
        EventSystem system = FindInScene<EventSystem>(scene);
        if (system == null)
        {
            GameObject root = FindOrCreateRoot(scene, "EventSystem");
            system = GetOrAddComponent<EventSystem>(root);
        }

        // activeInputHandler: 1(New Input System 전용)이라 옛 StandaloneInputModule은 UI 클릭이 동작하지 않는다.
        GetOrAddComponent<InputSystemUIInputModule>(system.gameObject);
    }

    private static void BuildAllUi(Scene scene, GameBootstrap bootstrap, SkillNodeSO[] skills)
    {
        // v3 이전 UI가 남은 기존 GameCanvas는 통째로 새로 구성한다(이름 기준 재사용으로는 v4 레이아웃을 깨끗이 만들 수 없다).
        GameObject oldCanvas = FindRootObject(scene, "GameCanvas");
        if (oldCanvas != null)
        {
            Object.DestroyImmediate(oldCanvas);
        }

        EnsureEventSystem(scene);
        LoadUiSprites();
        EnsureFolder(FontFolder);
        s_KoreanFont = ResolveKoreanFont();

        var canvasObject = new GameObject("GameCanvas", typeof(RectTransform));
        if (canvasObject.scene != scene)
        {
            SceneManager.MoveGameObjectToScene(canvasObject, scene);
        }

        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        // 가로로 긴 휴대폰에서도 기준 해상도의 도감 6행과 하단 버튼을 모두 확보한다.
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        canvasObject.AddComponent<GraphicRaycaster>();
        s_Created++;
        RectTransform canvasRect = (RectTransform)canvasObject.transform;

        HudView hud = BuildHud(canvasRect);
        // v4.1: HUD 좌하단 UI 가방 아이콘을 픽업 비행 목적지로 연결한다.
        RectTransform hudBagTarget = hud.transform.Find("BagTarget") as RectTransform;
        ResultPopupView result = BuildResult(canvasRect);
        HubView hub = BuildHub(canvasRect, skills, out EncyclopediaView encyclopedia, out PickaxeView pickaxeView);
        RareEventView rare = BuildRareOverlay(canvasRect);
        SettingsView settings = BuildSettings(canvasRect, hub);

        // 그리기 순서(뒤 → 앞): HUD → Hub → ResultPopup → RareEventOverlay → SettingsPopup
        hud.transform.SetSiblingIndex(0);
        hub.transform.SetSiblingIndex(1);
        result.transform.SetSiblingIndex(2);
        rare.transform.SetSiblingIndex(3);
        settings.transform.SetSiblingIndex(4);

        var bootSo = new SerializedObject(bootstrap);
        bootSo.Update();
        SetObject(bootSo, "_hudView", hud, "GameBootstrap");
        SetObject(bootSo, "_uiBagTarget", hudBagTarget, "GameBootstrap");
        SetObject(bootSo, "_resultPopupView", result, "GameBootstrap");
        SetObject(bootSo, "_hubView", hub, "GameBootstrap");
        SetObject(bootSo, "_pickaxeView", pickaxeView, "GameBootstrap");
        SetObject(bootSo, "_encyclopediaView", encyclopedia, "GameBootstrap");
        SetObject(bootSo, "_settingsView", settings, "GameBootstrap");
        SetObject(bootSo, "_rareEventView", rare, "GameBootstrap");
        bootSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(bootstrap);

        ApplyKoreanFontToCanvas(canvasObject);
    }

    private static RectTransform BuildLevelBadge(RectTransform root, out Text level, out Image xpFill, out Text xpText)
    {
        Image badge = EnsureChildImage(root, "StatusBar", TopLeft, new Vector2(246f, -52f),
            new Vector2(452f, 80f), SurfaceColor, false);
        UiSkin.ApplyPanel(badge, s_WoodPanel);
        level = EnsureText(badge.transform, "LevelText", 22, LeftMiddle, new Vector2(96f, 0f),
            new Vector2(132f, 44f), "레벨 1");
        StyleText(level, 22, TextAnchor.MiddleCenter, true, 16, 22, true);
        AddTextShadow(level);
        RectTransform track = EnsureRect(badge.transform, "XpTrack", out _);
        SetRect(track, LeftMiddle, new Vector2(292f, 0f), new Vector2(252f, 40f));
        xpFill = EnsureGauge(track, "XpBar", s_GreenFill);
        xpText = EnsureText(track, "XpText", 22, Center, Vector2.zero, new Vector2(236f, 36f), "경험치 0/3");
        StyleText(xpText, 22, TextAnchor.MiddleCenter, false, 14, 22, true);
        AddTextShadow(xpText);
        return badge.rectTransform;
    }

    private static HudView BuildHud(RectTransform canvas)
    {
        RectTransform root = EnsureRect(canvas, "HUD", out _);
        StretchInParent(root);
        HudView view = GetOrAddComponent<HudView>(root.gameObject);
        var so = new SerializedObject(view);
        so.Update();

        Image counters = EnsureChildImage(root, "Counters", Top, new Vector2(0f, -52f),
            new Vector2(600f, 80f), SurfaceColor, false);
        UiSkin.ApplyPanel(counters, s_PanelFrame);
        Text timer = EnsureText(counters.transform, "TimerText", 22, Center, new Vector2(-152f, 0f), new Vector2(240f, 50f), "남은 시간 0초");
        Text oreCount = EnsureText(counters.transform, "OreCountText", 22, Center, new Vector2(116f, 0f), new Vector2(292f, 50f), "남은 광석 0/0");

        BuildLevelBadge(root, out Text level, out Image xpFill, out Text xpText);

        // 우상단: 일시정지 버튼(icon_pause)
        RectTransform pauseRect = EnsureRect(root, "PauseButton", out _);
        SetRect(pauseRect, TopRight, new Vector2(-64f, -52f), new Vector2(72f, 72f));
        Image pauseImage = EnsureImage(pauseRect, ButtonColor, true);
        ApplySkin(pauseImage, SkinKind.Secondary, 72f);
        Button pauseButton = GetOrAddComponent<Button>(pauseRect.gameObject);
        pauseButton.targetGraphic = pauseImage;
        SetDisabledTint(pauseButton);
        EnsureChildIcon(pauseRect, "Icon", Center, Vector2.zero, new Vector2(44f, 44f), s_IconPause);

        // 좌하단: 가방 아이콘(BagTarget)만 깔끔하게 표시. 픽업이 이 RectTransform의 스크린 중심으로 날아간다.
        RectTransform bag = EnsureRect(root, "BagTarget", out _);
        SetRect(bag, BottomLeft, new Vector2(64f, 64f), new Vector2(96f, 96f));
        Image bagImage = EnsureImage(bag, Color.white, false);
        if (!UiSkin.ApplyIcon(bagImage, s_IconBag))
        {
            bagImage.color = ClearColor;
            bagImage.enabled = false;
        }

        // 우상단: Auto Run 토글 — 일시정지 버튼 바로 좌측에 나란히(16:9·4:3 모두 안전).
        // PauseButton: TopRight (-64, -52), 72×72 → 왼쪽 경계 -100. 12px 간격 두고 폭 210 버튼을 놓는다.
        Button autoRun = CreateSkinnedButton(root, "AutoRunButton", TopRight, new Vector2(-217f, -52f), new Vector2(210f, 58f),
            "자동 반복 꺼짐", 18, SkinKind.Secondary, out Text autoLabel, "AutoRunLabel");

        // 중앙 일시정지 팝업(작은 석판 프레임)
        RectTransform pausePopup = EnsureRect(root, "PausePopup", out _);
        SetRect(pausePopup, Center, Vector2.zero, new Vector2(760f, 520f));
        Image pausePanelImage = EnsureImage(pausePopup, SurfaceColor, true);
        ApplySkin(pausePanelImage, SkinKind.Panel, 150f);
        Text pauseTitle = EnsureText(pausePopup, "TitleText", 30, Center, new Vector2(0f, 150f), new Vector2(400f, 44f), "일시정지");
        pauseTitle.fontStyle = FontStyle.Bold;
        Text progress = EnsureText(pausePopup, "ProgressText", 21, Center, new Vector2(0f, 96f), new Vector2(620f, 44f), "채굴한 광석 0/0 · 남은 시간 0초");
        progress.color = MutedTextColor;
        CreateSkinnedButton(pausePopup, "ResumeButton", Center, new Vector2(0f, 26f), new Vector2(420f, 72f), "이어하기", 26, SkinKind.Primary, out _);
        CreateSkinnedButton(pausePopup, "RestartButton", Center, new Vector2(0f, -52f), new Vector2(420f, 64f), "재도전", 24, SkinKind.Secondary, out _);
        CreateSkinnedButton(pausePopup, "PauseSettingsButton", Center, new Vector2(-150f, -140f), new Vector2(280f, 58f), "환경설정", 22, SkinKind.Secondary, out _);
        CreateSkinnedButton(pausePopup, "LeaveMineButton", Center, new Vector2(150f, -140f), new Vector2(280f, 58f), "광산 나가기", 22, SkinKind.Secondary, out _);

        SetRef(so, "_root", root.gameObject);
        SetRef(so, "_timerText", timer);
        SetRef(so, "_oreCountText", oreCount);
        SetRef(so, "_levelText", level);
        SetRef(so, "_xpText", xpText);
        SetRef(so, "_xpBarFill", xpFill);
        SetRef(so, "_pauseButton", pauseButton);
        SetRef(so, "_autoRunButton", autoRun);
        SetRef(so, "_autoRunLabel", autoLabel);
        SetRef(so, "_pausePopup", pausePopup.gameObject);
        SetRef(so, "_pauseProgressText", progress);
        SetRef(so, "_resumeButton", FindSkinnedButton(pausePopup, "ResumeButton"));
        SetRef(so, "_restartButton", FindSkinnedButton(pausePopup, "RestartButton"));
        SetRef(so, "_pauseSettingsButton", FindSkinnedButton(pausePopup, "PauseSettingsButton"));
        SetRef(so, "_leaveMineButton", FindSkinnedButton(pausePopup, "LeaveMineButton"));
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(view);
        return view;
    }

    // 버튼을 만들고 나서 필드 이름으로 다시 찾기 위한 헬퍼(방금 만든 자식이라 항상 존재).
    private static Button FindSkinnedButton(Transform parent, string name)
    {
        Transform child = parent.Find(name);
        return child != null ? child.GetComponent<Button>() : null;
    }

    // 버튼을 만들 때 바로 Button을 반환하는 오버로드(호출부 가독성용).
    private static Button CreateSkinnedButton(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size,
        string label, int fontSize, SkinKind skin, out Text labelText, string labelName = "Label", bool bold = false)
    {
        RectTransform rect = EnsureRect(parent, name, out _);
        SetRect(rect, anchor, position, size);
        Image image = EnsureImage(rect, ButtonColor, true);
        ApplySkin(image, skin, size.y);
        Button button = GetOrAddComponent<Button>(rect.gameObject);
        button.targetGraphic = image;
        SetDisabledTint(button);
        labelText = EnsureText(rect, labelName, fontSize, Center, Vector2.zero, size, label, TextAnchor.MiddleCenter, bold);
        if (skin == SkinKind.Primary || skin == SkinKind.Evolve)
        {
            labelText.color = Ink;
        }
        else
        {
            AddTextShadow(labelText);
        }

        return button;
    }

    private static void AddTextShadow(Text label)
    {
        Shadow shadow = GetOrAddComponent<Shadow>(label.gameObject);
        shadow.effectColor = new Color32(43, 22, 14, 230);
        shadow.effectDistance = new Vector2(0f, -2f);
    }

    private static Button CreateIconButton(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size,
        string label, int fontSize, Sprite icon, SkinKind skin, out Text labelText)
    {
        Button button = CreateSkinnedButton(parent, name, anchor, position, size, label, fontSize, skin, out labelText);
        // 왼쪽 아이콘 + 오른쪽 글씨 배치
        labelText.rectTransform.anchoredPosition = new Vector2(26f, 0f);
        labelText.rectTransform.sizeDelta = new Vector2(size.x - 84f, size.y);
        EnsureChildIcon(button.transform, "Icon", LeftMiddle, new Vector2(40f, 0f), new Vector2(44f, 44f), icon);
        return button;
    }

    private static void SetDisabledTint(Button button)
    {
        ColorBlock colors = button.colors;
        colors.disabledColor = new Color(0.57f, 0.62f, 0.68f, 0.75f);
        button.colors = colors;
    }

    private static void ApplySkin(Image image, SkinKind kind, float height)
    {
        if (kind == SkinKind.Panel)
        {
            UiSkin.ApplyPanel(image, s_PanelFrame, height);
            return;
        }

        Sprite sprite = kind switch
        {
            SkinKind.Primary => s_ButtonPrimary,
            SkinKind.Evolve => s_ButtonEvolve,
            SkinKind.Danger => s_ButtonDanger,
            _ => s_ButtonSecondary
        };
        UiSkin.ApplyButton(image, sprite, height);
    }

    private static Image EnsureGauge(RectTransform track, string fillName, Sprite fillSprite)
    {
        Image frame = EnsureImage(track, TrackColor, false);
        UiSkin.ApplySliced(frame, s_Track);
        RectTransform inset = EnsureRect(track, "Inset", out _);
        float padding = track.sizeDelta.y <= 16f ? 1f : 4f;
        Stretch(inset, padding, padding, padding, padding);
        RectTransform rect = EnsureRect(inset, fillName, out _);
        StretchInParent(rect);
        Image fill = EnsureImage(rect, XpFillColor, false);
        UiSkin.ApplySliced(fill, fillSprite);
        UiSkin.SetGauge(fill, 0f);
        return fill;
    }

    private static Image EnsureChildIcon(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Sprite sprite)
    {
        RectTransform rect = EnsureRect(parent, name, out _);
        SetRect(rect, anchor, position, size);
        Image image = EnsureImage(rect, Color.white, false);
        if (!UiSkin.ApplyIcon(image, sprite))
        {
            // 아이콘이 없으면 흰 사각형이 튀지 않게 숨긴다.
            image.color = ClearColor;
            image.enabled = false;
        }

        return image;
    }

    private static Image EnsureChildImage(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color color, bool raycast)
    {
        RectTransform rect = EnsureRect(parent, name, out _);
        SetRect(rect, anchor, position, size);
        return EnsureImage(rect, color, raycast);
    }

    private static RectTransform EnsureRect(Transform parent, string name, out bool created)
    {
        Transform existing = parent.Find(name);
        if (existing != null)
        {
            created = false;
            return existing as RectTransform ?? (RectTransform)existing;
        }

        created = true;
        s_Created++;
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static void SetRect(RectTransform rect, Vector2 anchor, Vector2 anchoredPosition, Vector2 sizeDelta)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = Center;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;
    }

    private static void SetTopLeftRect(RectTransform rect, Vector2 anchoredPosition, Vector2 sizeDelta)
    {
        rect.anchorMin = TopLeft;
        rect.anchorMax = TopLeft;
        rect.pivot = TopLeft;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;
    }

    private static void Stretch(RectTransform rect, float left, float top, float right, float bottom)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = Top;
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

    private static void StretchInParent(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = Center;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static Image EnsureImage(RectTransform rect, Color color, bool raycastTarget)
    {
        if (!rect.TryGetComponent(out Image image))
        {
            image = rect.gameObject.AddComponent<Image>();
        }

        image.color = color;
        image.raycastTarget = raycastTarget;
        return image;
    }

    private static Text EnsureText(Transform parent, string name, int fontSize, Vector2 anchor, Vector2 position,
        Vector2 size, string label, TextAnchor alignment = TextAnchor.MiddleCenter, bool bold = false)
    {
        RectTransform rect = EnsureRect(parent, name, out _);
        SetRect(rect, anchor, position, size);
        if (!rect.TryGetComponent(out Text text))
        {
            text = rect.gameObject.AddComponent<Text>();
            text.color = Color.white;
            text.raycastTarget = false;
        }

        StyleText(text, fontSize, alignment, bold);
        text.text = label;
        return text;
    }

    // 좌상단 기준 텍스트: 앵커·피벗 모두 좌상단이라 anchoredPosition이 곧 왼쪽 위 여백이다.
    private static Text EnsureTopLeftText(Transform parent, string name, int fontSize, Vector2 position, Vector2 size,
        string label, TextAnchor alignment = TextAnchor.MiddleLeft, bool bold = false)
    {
        RectTransform rect = EnsureRect(parent, name, out _);
        SetTopLeftRect(rect, position, size);
        if (!rect.TryGetComponent(out Text text))
        {
            text = rect.gameObject.AddComponent<Text>();
        }

        StyleText(text, fontSize, alignment, bold);
        text.text = label;
        return text;
    }

    private static void StyleText(Text text, int fontSize, TextAnchor alignment, bool bold = false, int minSize = 8,
        int maxSize = 12, bool bestFit = false)
    {
        if (text == null)
        {
            return;
        }

        text.font = s_KoreanFont;
        // 밀집된 카드만 작은 글꼴을 허용하고, 일반 문구는 갈무리의 기본 격자에 맞춘다.
        text.fontSize = fontSize < 18 ? fontSize : fontSize < 28 ? 22 : fontSize < 40 ? 33 : 44;
        text.alignment = alignment;
        text.color = Color.white;
        text.raycastTarget = false;
        // 이미 굵은 서체 위에 합성 볼드를 덧씌우지 않는다.
        text.fontStyle = FontStyle.Normal;
        text.resizeTextForBestFit = bestFit;
        if (bestFit)
        {
            text.resizeTextMinSize = minSize;
            text.resizeTextMaxSize = maxSize;
        }

        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = bestFit ? VerticalWrapMode.Truncate : VerticalWrapMode.Overflow;
    }

    // ---------------------------------------------------------------------
    // 5-a) 허브(메인 캐러셀 + 하단 4버튼 + 오버레이 4종) · 스킬 · 곡괭이
    // ---------------------------------------------------------------------

    private static HubView BuildHub(RectTransform canvas, SkillNodeSO[] skills, out EncyclopediaView encyclopedia,
                                    out PickaxeView pickaxeView)
    {
        RectTransform root = EnsureRect(canvas, "Hub", out _);
        StretchInParent(root);
        EnsureImage(root, BackgroundColor, false);
        HubView hub = GetOrAddComponent<HubView>(root.gameObject);
        var so = new SerializedObject(hub);
        so.Update();
        SetRef(so, "_root", root.gameObject);

        SetRef(so, "_entranceBackground", EnsureCoverImage(EnsureRect(root, "HubBackground", out _)));
        SetRef(so, "_nextBackground", EnsureCoverImage(EnsureRect(root, "NextBackground", out _)));

        RectTransform statusBar = BuildLevelBadge(root, out Text playerLevel, out Image xpFill, out Text xpText);
        Button settingsButton = CreateSkinnedButton(root, "SettingsButton", TopRight, new Vector2(-68f, -58f),
            new Vector2(84f, 84f), "", 22, SkinKind.Secondary, out _);
        EnsureChildIcon(settingsButton.transform, "Gear", Center, Vector2.zero, new Vector2(56f, 56f), s_IconSettings);

        Image sign = EnsureChildImage(root, "MineSign", Top, new Vector2(0f, -166f),
            new Vector2(544f, 112f), SurfaceColor, false);
        UiSkin.ApplyPanel(sign, s_WoodPanel, 96f);
        Text zoneName = EnsureText(sign.transform, "ZoneNameText", 44, Center, Vector2.zero,
            new Vector2(440f, 76f), "광산 이름");
        AddTextShadow(zoneName);

        // 입구 누끼만 보이도록 슬라이드와 드래그 영역은 투명하게 둔다.
        RectTransform viewport = EnsureRect(root, "CarouselViewport", out _);
        SetRect(viewport, Center, new Vector2(0f, 6f), new Vector2(1560f, 524f));
        EnsureImage(viewport, ClearColor, true);
        GetOrAddComponent<RectMask2D>(viewport.gameObject);
        RectTransform track = EnsureRect(viewport, "CarouselTrack", out _);
        SetRect(track, Center, Vector2.zero, Vector2.zero);

        var slideBackgrounds = new Image[6];
        var slideIcons = new Image[6];
        var slideLocks = new Image[6];
        for (int i = 0; i < 6; i++)
        {
            RectTransform slide = EnsureRect(track, $"Slide{i}", out _);
            SetRect(slide, Center, Vector2.zero, new Vector2(564f, 456f));
            slideBackgrounds[i] = EnsureImage(slide, ClearColor, false);
            Image entrance = EnsureChildImage(slide, "EntranceIcon", Center, Vector2.zero,
                new Vector2(564f, 456f), Color.white, false);
            entrance.preserveAspect = true;
            slideIcons[i] = entrance;

            Image lockIcon = EnsureChildImage(slide, "LockIcon", Center, Vector2.zero, new Vector2(96f, 96f), Color.white, false);
            if (!UiSkin.ApplyIcon(lockIcon, s_IconLock))
            {
                lockIcon.enabled = false;
            }

            lockIcon.gameObject.SetActive(false);
            slideLocks[i] = lockIcon;
        }

        Button prev = CreateSkinnedButton(root, "CarouselPrevButton", Center, new Vector2(-808f, 6f),
            new Vector2(76f, 96f), "◀", 33, SkinKind.Secondary, out _);
        Button next = CreateSkinnedButton(root, "CarouselNextButton", Center, new Vector2(808f, 6f),
            new Vector2(76f, 96f), "▶", 33, SkinKind.Secondary, out _);
        Button zoneAction = CreateSkinnedButton(root, "ZoneActionButton", Bottom, new Vector2(0f, 202f),
            new Vector2(388f, 100f), "입장", 44, SkinKind.Primary, out Text zoneActionText);

        // 하단 4버튼: 곡괭이 · 스킬 · 연구소 · 도감 (아이콘 적용)
        Button pickaxeButton = CreateIconButton(root, "PickaxeButton", BottomLeft, new Vector2(115f, 64f), new Vector2(190f, 64f), "곡괭이", 22, s_IconPickaxe, SkinKind.Secondary, out _);
        Button skillsButton = CreateIconButton(root, "SkillsButton", BottomLeft, new Vector2(321f, 64f), new Vector2(190f, 64f), "스킬", 22, s_IconSkill, SkinKind.Secondary, out _);
        Button labButton = CreateIconButton(root, "LabButton", BottomLeft, new Vector2(527f, 64f), new Vector2(190f, 64f), "연구소", 22, s_IconLab, SkinKind.Secondary, out _);
        Button encyclopediaButton = CreateIconButton(root, "EncyclopediaButton", BottomLeft, new Vector2(733f, 64f), new Vector2(190f, 64f), "도감", 22, s_IconEncyclopedia, SkinKind.Secondary, out _);

        // 오버레이 4종
        RectTransform pickaxePanel = BuildOverlayPanel(root, "PickaxePanel", "곡괭이", out Button pickaxeClose);
        RectTransform skillsPanel = BuildOverlayPanel(root, "SkillsPanel", "스킬", out Button skillsClose);
        RectTransform labPanel = BuildOverlayPanel(root, "LabPanel", "연구소", out Button labClose);
        RectTransform encyclopediaPanel = BuildOverlayPanel(root, "EncyclopediaPanel", "도감", out Button encyclopediaClose);

        pickaxeView = BuildPickaxeOverlay(pickaxePanel);
        BuildSkillsOverlay(skillsPanel, skills, so);
        BuildLabOverlay(labPanel, so);
        encyclopedia = BuildEncyclopediaOverlay(encyclopediaPanel);

        pickaxePanel.SetAsLastSibling();
        skillsPanel.SetAsLastSibling();
        labPanel.SetAsLastSibling();
        encyclopediaPanel.SetAsLastSibling();
        pickaxePanel.gameObject.SetActive(false);
        skillsPanel.gameObject.SetActive(false);
        labPanel.gameObject.SetActive(false);
        encyclopediaPanel.gameObject.SetActive(false);

        SetRef(so, "_statusBar", statusBar.gameObject);
        SetRef(so, "_mineSign", sign.gameObject);
        SetRef(so, "_playerLevelText", playerLevel);
        SetRef(so, "_xpText", xpText);
        SetRef(so, "_xpBarFill", xpFill);
        SetRef(so, "_carouselViewport", viewport);
        SetRef(so, "_carouselTrack", track);
        SetArray(so, "_slideBackgrounds", slideBackgrounds);
        SetArray(so, "_slideIcons", slideIcons);
        SetArray(so, "_slideLockIcons", slideLocks);
        SetRef(so, "_fallbackIconSprite", AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"));
        SetRef(so, "_lockIconSprite", s_IconLock);
        SetRef(so, "_prevButton", prev);
        SetRef(so, "_nextButton", next);
        SetRef(so, "_zoneActionButton", zoneAction);
        SetRef(so, "_zoneActionText", zoneActionText);
        SetRef(so, "_zoneNameText", zoneName);
        SetFloat(so, "_slideSpacing", 550f, "HubView");
        SetFloat(so, "_snapSmoothTime", 0.14f, "HubView");
        SetFloat(so, "_swipeThreshold", 0.18f, "HubView");
        SetRef(so, "_pickaxeButton", pickaxeButton);
        SetRef(so, "_skillsButton", skillsButton);
        SetRef(so, "_labButton", labButton);
        SetRef(so, "_encyclopediaButton", encyclopediaButton);
        SetRef(so, "_settingsButton", settingsButton);
        SetRef(so, "_pickaxePanel", pickaxePanel.gameObject);
        SetRef(so, "_skillsPanel", skillsPanel.gameObject);
        SetRef(so, "_labPanel", labPanel.gameObject);
        SetRef(so, "_encyclopediaPanel", encyclopediaPanel.gameObject);
        SetRef(so, "_pickaxeCloseButton", pickaxeClose);
        SetRef(so, "_skillsCloseButton", skillsClose);
        SetRef(so, "_labCloseButton", labClose);
        SetRef(so, "_encyclopediaCloseButton", encyclopediaClose);

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(hub);
        // 허브 루트는 씬에서 꺼 둔다. HubPresenter가 Hub 상태일 때 켜면서 Awake가 리스너를 등록한다.
        root.gameObject.SetActive(false);
        return hub;
    }

    private static Image EnsureCoverImage(RectTransform rect)
    {
        StretchInParent(rect);
        Image image = EnsureImage(rect, Color.white, false);
        image.preserveAspect = false;
        image.enabled = false;
        var fitter = GetOrAddComponent<AspectRatioFitter>(rect.gameObject);
        fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        return image;
    }

    private static RectTransform BuildOverlayPanel(RectTransform hubRoot, string name, string title, out Button closeButton)
    {
        RectTransform panel = EnsureRect(hubRoot, name, out _);
        Stretch(panel, 48f, 96f, 48f, 40f);
        UiSkin.ApplyPanel(EnsureImage(panel, SurfaceColor, true), s_PanelFrame, 96f);

        EnsureTopLeftText(panel, "TitleText", 26, new Vector2(100f, -40f), new Vector2(400f, 44f), title, TextAnchor.MiddleLeft, true);
        closeButton = CreateSkinnedButton(panel, "CloseButton", TopRight, new Vector2(-70f, -40f), new Vector2(120f, 48f), "닫기", 20, SkinKind.Secondary, out _);
        return panel;
    }

    private static void BuildSkillsOverlay(RectTransform panel, SkillNodeSO[] skills, SerializedObject hubSo)
    {
        Text badge = EnsureTopLeftText(panel, "SkillPointsBadgeText", 22, new Vector2(240f, -24f),
            new Vector2(500f, 44f), "남은 포인트: 0", TextAnchor.MiddleLeft);
        badge.color = BadgeTextColor;
        Text hint = EnsureText(panel, "ZoomHint", 22, Top, new Vector2(0f, -46f), new Vector2(714f, 44f),
            "휠이나 두 손가락으로 확대·축소   ·   끌어서 이동");
        hint.color = MutedTextColor;
        Button zoomOut = CreateSkinnedButton(panel, "ZoomOut", TopRight, new Vector2(-380f, -50f),
            new Vector2(72f, 60f), "-", 33, SkinKind.Secondary, out _);
        Button zoomIn = CreateSkinnedButton(panel, "ZoomIn", TopRight, new Vector2(-290f, -50f),
            new Vector2(72f, 60f), "+", 33, SkinKind.Secondary, out _);

        RectTransform viewport = EnsureRect(panel, "TreeViewport", out _);
        StretchInParent(viewport);
        viewport.offsetMin = new Vector2(28f, 32f);
        viewport.offsetMax = new Vector2(-28f, -100f);
        EnsureImage(viewport, ClearColor, true);
        GetOrAddComponent<RectMask2D>(viewport.gameObject);
        RectTransform content = EnsureRect(viewport, "TreeContent", out _);
        SetRect(content, Center, Vector2.zero, new Vector2(1520f, 960f));
        var gestures = GetOrAddComponent<SkillTreeViewport>(viewport.gameObject);
        var gestureSo = new SerializedObject(gestures);
        SetRef(gestureSo, "_content", content);
        SetRef(gestureSo, "_zoomIn", zoomIn);
        SetRef(gestureSo, "_zoomOut", zoomOut);
        gestureSo.ApplyModifiedPropertiesWithoutUndo();

        RectTransform linesRoot = EnsureRect(content, "SkillLines", out _);
        StretchInParent(linesRoot);
        var buttons = new Button[skills.Length];
        var texts = new Text[skills.Length];
        for (int i = 0; i < skills.Length; i++)
        {
            SkillNodeSO node = skills[i];
            Vector2 position = node != null ? node.UiPosition : Vector2.zero;
            RectTransform rect = EnsureRect(content, $"SkillNode{i}", out _);
            SetRect(rect, Top, position - Vector2.up * SkillTopPadding, new Vector2(334f, 122f));
            Image image = EnsureImage(rect, CardColor, true);
            UiSkin.ApplySliced(image, s_NodeLocked);
            Button button = GetOrAddComponent<Button>(rect.gameObject);
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.disabledColor = Color.white;
            button.colors = colors;

            Text label = EnsureText(rect, "Label", 22, Center, Vector2.zero, new Vector2(302f, 102f),
                node != null ? node.DisplayName : string.Empty);
            StyleText(label, 22, TextAnchor.MiddleCenter, false, 16, 22, true);
            buttons[i] = button;
            texts[i] = label;
        }

        SetRef(hubSo, "_skillViewport", gestures);
        SetRef(hubSo, "_activeNodeSprite", s_NodeActive);
        SetRef(hubSo, "_lockedNodeSprite", s_NodeLocked);
        SetObjectArray(hubSo, "_skillNodes", skills, "HubView");
        SetArray(hubSo, "_skillNodeButtons", buttons);
        SetArray(hubSo, "_skillNodeTexts", texts);
        SetRef(hubSo, "_skillPointsBadgeText", badge);
        SetRef(hubSo, "_skillLinesRoot", linesRoot);
    }

    private static PickaxeView BuildPickaxeOverlay(RectTransform panel)
    {
        PickaxeView view = GetOrAddComponent<PickaxeView>(panel.gameObject);
        var so = new SerializedObject(view);
        so.Update();

        // 좌측: 현재 장착 곡괭이 큰 이미지 + 능력치 + 특성
        RectTransform imageRect = EnsureRect(panel, "PickaxeImage", out _);
        SetRect(imageRect, Center, new Vector2(-540f, 120f), new Vector2(380f, 380f));
        Image pickaxeImage = EnsureImage(imageRect, Color.white, false);
        pickaxeImage.preserveAspect = true;
        pickaxeImage.enabled = false;
        Text levelTitle = EnsureText(panel, "LevelTitleText", 26, Center, new Vector2(-540f, -120f), new Vector2(560f, 44f), "1단계 곡괭이 · 레벨 1 / 3", TextAnchor.MiddleCenter, true);
        Text statsText = EnsureText(panel, "StatsText", 24, Center, new Vector2(-540f, -230f), new Vector2(560f, 130f), "공격력 1\n공격 속도 초당 2회\n범위 1.15");
        Text traitsText = EnsureText(panel, "TraitsText", 20, Center, new Vector2(-540f, -350f), new Vector2(560f, 80f), "특성: 나무·돌 · 다음 진화까지 2레벨 남음", TextAnchor.MiddleCenter);
        traitsText.color = MutedTextColor;

        // 바로 붙여서 우측: 필요 원석 세로 1열(최대 5줄) — [원석 이미지] 이름 · 보유 / 필요
        RectTransform costPanel = EnsureRect(panel, "CostPanel", out _);
        SetRect(costPanel, Center, new Vector2(140f, 70f), new Vector2(700f, 500f));
        Image costPanelImage = EnsureImage(costPanel, SurfaceColor, false);
        ApplySkin(costPanelImage, SkinKind.Panel, 140f);
        EnsureText(costPanel, "CostTitleText", 24, Top, new Vector2(0f, -66f), new Vector2(560f, 40f), "필요 원석", TextAnchor.MiddleCenter, true);

        var rowRoots = new GameObject[5];
        var rowIcons = new Image[5];
        var rowTexts = new Text[5];
        for (int i = 0; i < 5; i++)
        {
            RectTransform row = EnsureRect(costPanel, $"CostRow{i}", out _);
            SetRect(row, Top, new Vector2(0f, -120f - i * 66f), new Vector2(560f, 60f));
            Image icon = EnsureChildImage(row, "Icon", LeftMiddle, new Vector2(36f, 0f), new Vector2(54f, 54f), Color.white, false);
            icon.preserveAspect = true;
            icon.enabled = false;
            Text text = EnsureText(row, "Text", 22, LeftMiddle, new Vector2(312f, 0f), new Vector2(480f, 56f), string.Empty, TextAnchor.MiddleLeft);
            rowRoots[i] = row.gameObject;
            rowIcons[i] = icon;
            rowTexts[i] = text;
        }

        // 하단 버튼: [레벨업] — 진화 직전 레벨에서는 ui_button_evolve 스킨 + [진화!]
        Button actionButton = CreateSkinnedButton(panel, "PickaxeActionButton", Center, new Vector2(0f, -350f), new Vector2(420f, 96f),
            "레벨업", 30, SkinKind.Primary, out Text actionLabel, "Label", true);
        Image actionImage = actionButton.targetGraphic as Image;

        SetRef(so, "_pickaxeImage", pickaxeImage);
        SetRef(so, "_levelTitleText", levelTitle);
        SetRef(so, "_statsText", statsText);
        SetRef(so, "_traitsText", traitsText);
        SetArray(so, "_costRowRoots", rowRoots);
        SetArray(so, "_costIcons", rowIcons);
        SetArray(so, "_costTexts", rowTexts);
        SetRef(so, "_actionButton", actionButton);
        SetRef(so, "_actionButtonImage", actionImage);
        SetRef(so, "_actionLabel", actionLabel);
        SetRef(so, "_buttonPrimarySprite", s_ButtonPrimary);
        SetRef(so, "_buttonEvolveSprite", s_ButtonEvolve);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(view);
        return view;
    }

    // ---------------------------------------------------------------------
    // 5-b) 연구소(좌/우 카드 + 고정 상세 패널) · 도감(6×6 그리드)
    // ---------------------------------------------------------------------

    private static void BuildLabOverlay(RectTransform panel, SerializedObject hubSo)
    {
        // 좌측: 드론 8종 (2열 × 4행, 각 335×150)
        EnsureTopLeftText(panel, "DroneHeaderText", 22, new Vector2(60f, -100f), new Vector2(300f, 32f), "드론", TextAnchor.MiddleLeft, true);
        var droneCards = new LabCardView[8];
        for (int i = 0; i < droneCards.Length; i++)
        {
            int column = i % 2;
            int row = i / 2;
            float x = column == 0 ? 228f : 573f;
            float y = -(225f + row * 160f);
            droneCards[i] = BuildLabCard(panel, $"DroneCard{i}", TopLeft, new Vector2(x, y), new Vector2(335f, 150f), 19, 15);
        }

        // 우측: 일반 연구 4종 + 다음 잠긴 광산 1개 해금 카드 (480×130)
        EnsureTopLeftText(panel, "GeneralHeaderText", 22, new Vector2(772f, -100f), new Vector2(400f, 32f), "일반 연구", TextAnchor.MiddleLeft, true);
        var generalCards = new LabCardView[4];
        for (int i = 0; i < generalCards.Length; i++)
        {
            float y = -(215f + i * 140f);
            generalCards[i] = BuildLabCard(panel, $"GeneralCard{i}", TopLeft, new Vector2(1012f, y), new Vector2(480f, 130f), 19, 15);
        }

        LabCardView unlockCard = BuildLabCard(panel, "UnlockCard", TopLeft, new Vector2(1012f, -775f), new Vector2(480f, 130f), 19, 15);
        unlockCard.SetVisible(false);

        // 우측 맨 끝 고정 상세 패널(504×800)
        RectTransform detail = EnsureRect(panel, "LabDetailPanel", out _);
        SetRect(detail, TopLeft, new Vector2(1524f, -504f), new Vector2(504f, 800f));
        Image detailImage = EnsureImage(detail, SurfaceColor, true);
        ApplySkin(detailImage, SkinKind.Panel, 110f);

        Text detailTitle = EnsureText(detail, "DetailTitleText", 22, Top, new Vector2(0f, -60f), new Vector2(420f, 44f), "상세", TextAnchor.MiddleCenter, true);
        StyleText(detailTitle, 22, TextAnchor.MiddleCenter, true, 16, 22, true);
        Text detailEffect = EnsureText(detail, "DetailEffectText", 18, Top, new Vector2(0f, -150f), new Vector2(420f, 130f), "카드를 선택하세요.", TextAnchor.UpperCenter);
        StyleText(detailEffect, 22, TextAnchor.UpperCenter, false, 16, 22, true);
        detailEffect.color = MutedTextColor;
        Text costHeader = EnsureText(detail, "DetailCostHeaderText", 17, Top, new Vector2(0f, -230f), new Vector2(420f, 28f), "필요 원석");
        costHeader.color = MutedTextColor;

        var costRowRoots = new GameObject[5];
        var costIcons = new Image[5];
        var costTexts = new Text[5];
        for (int i = 0; i < 5; i++)
        {
            RectTransform row = EnsureRect(detail, $"DetailCostRow{i}", out _);
            SetRect(row, Top, new Vector2(0f, -268f - i * 52f), new Vector2(420f, 44f));
            Image icon = EnsureChildImage(row, "Icon", LeftMiddle, new Vector2(29f, 0f), new Vector2(44f, 44f), Color.white, false);
            icon.preserveAspect = true;
            icon.enabled = false;
            Text text = EnsureText(row, "Text", 18, LeftMiddle, new Vector2(240f, 0f), new Vector2(356f, 44f), string.Empty, TextAnchor.MiddleLeft);
            costRowRoots[i] = row.gameObject;
            costIcons[i] = icon;
            costTexts[i] = text;
            row.gameObject.SetActive(false);
        }

        Button actionButton = CreateSkinnedButton(detail, "DetailActionButton", Bottom, new Vector2(0f, 80f), new Vector2(360f, 80f),
            "강화", 26, SkinKind.Primary, out Text actionText, "Label", true);

        SetArray(hubSo, "_droneCards", droneCards);
        SetArray(hubSo, "_generalCards", generalCards);
        SetRef(hubSo, "_unlockCard", unlockCard);
        SetRef(hubSo, "_labDetailTitleText", detailTitle);
        SetRef(hubSo, "_labDetailEffectText", detailEffect);
        SetArray(hubSo, "_labDetailCostRows", costRowRoots);
        SetArray(hubSo, "_labDetailCostIcons", costIcons);
        SetArray(hubSo, "_labDetailCostTexts", costTexts);
        SetRef(hubSo, "_labDetailActionButton", actionButton);
        SetRef(hubSo, "_labDetailActionText", actionText);
    }

    private static LabCardView BuildLabCard(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size,
                                            int nameFont, int statFont)
    {
        RectTransform card = EnsureRect(parent, name, out _);
        SetRect(card, anchor, position, size);
        Image background = EnsureImage(card, CardColor, true);
        UiSkin.ApplySliced(background, s_NodeLocked);
        Button button = GetOrAddComponent<Button>(card.gameObject);
        button.targetGraphic = background;
        SetDisabledTint(button);

        // 왼쪽 선택 강조 바(선택된 카드에서만 보인다 — LabCardView가 켜고 끈다)
        RectTransform barRect = EnsureRect(card, "SelectionBar", out _);
        barRect.anchorMin = new Vector2(0f, 0f);
        barRect.anchorMax = new Vector2(0f, 1f);
        barRect.pivot = new Vector2(0f, 0.5f);
        barRect.anchoredPosition = Vector2.zero;
        barRect.sizeDelta = new Vector2(8f, 0f);
        Image bar = EnsureImage(barRect, AccentColor, false);
        bar.gameObject.SetActive(false);

        bool wide = size.x >= 400f;
        float iconSize = wide ? 58f : 68f;
        float iconX = wide ? 44f : 50f;
        float iconY = wide ? -58f : -64f;
        RectTransform iconRect = EnsureRect(card, "Icon", out _);
        iconRect.anchorMin = iconRect.anchorMax = TopLeft;
        iconRect.pivot = Center;
        iconRect.anchoredPosition = new Vector2(iconX, iconY);
        iconRect.sizeDelta = new Vector2(iconSize, iconSize);
        Image icon = EnsureImage(iconRect, CategoryFallbackColor, false);
        icon.preserveAspect = true;

        float textLeft = iconX + iconSize * 0.5f + 12f;
        float textWidth = size.x - textLeft - 12f;
        Text nameText = EnsureTopLeftText(card, "NameText", nameFont, new Vector2(textLeft, -10f), new Vector2(textWidth, 30f), "시설 이름", TextAnchor.MiddleLeft, true);
        Text statText = EnsureTopLeftText(card, "StatText", statFont, new Vector2(textLeft, -42f), new Vector2(textWidth, size.y - 48f), "현재 → 다음", TextAnchor.UpperLeft);
        StyleText(nameText, 22, TextAnchor.MiddleLeft, true, 14, 22, true);
        StyleText(statText, statFont, TextAnchor.UpperLeft, false, 12, statFont, true);
        statText.color = MutedTextColor;

        LabCardView view = GetOrAddComponent<LabCardView>(card.gameObject);
        var so = new SerializedObject(view);
        so.Update();
        SetRef(so, "_background", background);
        SetRef(so, "_selectionBar", bar.gameObject);
        SetRef(so, "_icon", icon);
        SetRef(so, "_nameText", nameText);
        SetRef(so, "_statText", statText);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(view);
        return view;
    }

    private static EncyclopediaView BuildEncyclopediaOverlay(RectTransform panel)
    {
        EncyclopediaView view = GetOrAddComponent<EncyclopediaView>(panel.gameObject);
        var so = new SerializedObject(view);
        so.Update();

        // 상단 헤더: 발견률 % + 게이지 바(‘레벨업 가능’ 문구는 넣지 않는다).
        Text summary = EnsureText(panel, "SummaryText", 20, TopRight, new Vector2(-864f, -44f), new Vector2(420f, 36f),
            "발견 0% (0 / 36)", TextAnchor.MiddleRight);
        summary.color = MutedTextColor;

        RectTransform discoveryTrack = EnsureRect(panel, "DiscoveryTrack", out _);
        SetRect(discoveryTrack, TopRight, new Vector2(-420f, -44f), new Vector2(420f, 28f));
        Image discoveryFill = EnsureGauge(discoveryTrack, "DiscoveryFill", s_GoldFill);

        const int cellCount = 36;
        var cellRoots = new GameObject[cellCount];
        var oreImages = new Image[cellCount];
        var nameTexts = new Text[cellCount];
        var levelTexts = new Text[cellCount];
        var progressTexts = new Text[cellCount];
        var statTexts = new Text[cellCount];
        var statCurrentTexts = new Text[cellCount];
        var gaugeFills = new Image[cellCount];
        var levelUpButtons = new Button[cellCount];
        var levelUpLabels = new Text[cellCount];

        for (int i = 0; i < cellCount; i++)
        {
            int column = i % 6;
            int row = i / 6;
            float x = 187f + column * 288f;
            // 카드 높이 114, 세로 간격 125 → 6행 하단 -847, 하단 [모두 레벨업] 버튼(위 856)과 9px 여유.
            float y = -(165f + row * 125f);

            RectTransform cell = EnsureRect(panel, $"OreCell{i}", out _);
            SetRect(cell, TopLeft, new Vector2(x, y), new Vector2(278f, 114f));
            UiSkin.ApplySliced(EnsureImage(cell, CardColor, false), s_NodeLocked);

            // 원석(*_gem) 이미지
            Image gem = EnsureChildImage(cell, "Gem", TopLeft, new Vector2(42f, -50f), new Vector2(64f, 64f), Color.white, false);
            gem.preserveAspect = true;
            gem.enabled = false;

            Text nameText = EnsureTopLeftText(cell, "NameText", 15, new Vector2(80f, -4f), new Vector2(122f, 22f), string.Empty, TextAnchor.MiddleLeft, true);
            Text levelText = EnsureTopLeftText(cell, "LevelText", 13, new Vector2(200f, -4f), new Vector2(72f, 22f), "레벨 0", TextAnchor.MiddleRight);
            StyleText(nameText, 15, TextAnchor.MiddleLeft, true, 11, 15, true);
            StyleText(levelText, 13, TextAnchor.MiddleRight, false, 11, 13, true);
            levelText.color = MutedTextColor;
            // 원석 능력치 효과(예: 레벨당 공격력 +0.3%)와 현재 누적 수치(예: 현재 +0.9%).
            Text statText = EnsureTopLeftText(cell, "StatText", 12, new Vector2(80f, -24f), new Vector2(192f, 18f), "-", TextAnchor.MiddleLeft);
            StyleText(statText, 12, TextAnchor.MiddleLeft, false, 10, 12, true);
            statText.color = BadgeTextColor;
            Text statCurrentText = EnsureTopLeftText(cell, "CurrentText", 12, new Vector2(80f, -42f), new Vector2(110f, 18f), string.Empty, TextAnchor.MiddleLeft);
            statCurrentText.color = MutedTextColor;
            StyleText(statCurrentText, 12, TextAnchor.MiddleLeft, false, 9, 12, true);
            Text progressText = EnsureTopLeftText(cell, "ProgressText", 12, new Vector2(186f, -42f), new Vector2(86f, 18f), "0/0", TextAnchor.MiddleRight);
            progressText.color = MutedTextColor;
            StyleText(progressText, 12, TextAnchor.MiddleRight, false, 9, 12, true);

            // 진행 게이지(현재/필요)
            RectTransform track = EnsureRect(cell, "GaugeTrack", out _);
            track.anchorMin = track.anchorMax = TopLeft;
            track.pivot = Center;
            track.anchoredPosition = new Vector2(175f, -67f);
            track.sizeDelta = new Vector2(192f, 12f);
            Image fill = EnsureGauge(track, "GaugeFill", s_GreenFill);

            // 가득 차면 나타나는 [레벨업!] 버튼
            Button levelUp = CreateSkinnedButton(cell, "LevelUpButton", TopLeft, new Vector2(175f, -92f), new Vector2(192f, 28f),
                "레벨업!", 13, SkinKind.Primary, out Text levelUpLabel, "Label", true);
            levelUp.gameObject.SetActive(false);

            cellRoots[i] = cell.gameObject;
            oreImages[i] = gem;
            nameTexts[i] = nameText;
            levelTexts[i] = levelText;
            progressTexts[i] = progressText;
            statTexts[i] = statText;
            statCurrentTexts[i] = statCurrentText;
            gaugeFills[i] = fill;
            levelUpButtons[i] = levelUp;
            levelUpLabels[i] = levelUpLabel;
        }

        Button allButton = CreateSkinnedButton(panel, "LevelUpAllButton", Bottom, new Vector2(0f, 56f), new Vector2(320f, 64f),
            "모두 레벨업", 23, SkinKind.Primary, out Text allLabel, "LevelUpAllText", true);

        SetArray(so, "_cellRoots", cellRoots);
        SetArray(so, "_oreImages", oreImages);
        SetArray(so, "_nameTexts", nameTexts);
        SetArray(so, "_levelTexts", levelTexts);
        SetArray(so, "_progressTexts", progressTexts);
        SetArray(so, "_statTexts", statTexts);
        SetArray(so, "_statCurrentTexts", statCurrentTexts);
        SetArray(so, "_gaugeFills", gaugeFills);
        SetArray(so, "_levelUpButtons", levelUpButtons);
        SetArray(so, "_levelUpLabels", levelUpLabels);
        SetRef(so, "_summaryText", summary);
        SetRef(so, "_discoveryGaugeFill", discoveryFill);
        SetRef(so, "_levelUpAllButton", allButton);
        SetRef(so, "_levelUpAllText", allLabel);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(view);
        return view;
    }

    // ---------------------------------------------------------------------
    // 5-c) 결과 팝업 · 희귀 이벤트 오버레이 · 환경설정 팝업
    // ---------------------------------------------------------------------

    private static ResultPopupView BuildResult(RectTransform canvas)
    {
        RectTransform root = EnsureRect(canvas, "ResultPopup", out _);
        StretchInParent(root);
        EnsureImage(root, DimColor, true);
        ResultPopupView view = GetOrAddComponent<ResultPopupView>(root.gameObject);
        var so = new SerializedObject(view);
        so.Update();
        SetRef(so, "_root", root.gameObject);

        RectTransform panel = EnsureRect(root, "Panel", out _);
        SetRect(panel, Center, Vector2.zero, new Vector2(620f, 440f));
        Image panelImage = EnsureImage(panel, SurfaceColor, true);
        UiSkin.ApplyPanel(panelImage, s_CreamPanel, 96f);

        Text title = EnsureText(panel, "TitleText", 32, Center, new Vector2(0f, 128f), new Vector2(520f, 44f), "채굴 종료", TextAnchor.MiddleCenter, true);
        Text oresBroken = EnsureText(panel, "OresBrokenText", 23, Center, new Vector2(0f, 58f), new Vector2(520f, 44f), string.Empty);
        Text oresEarned = EnsureText(panel, "GoldEarnedText", 23, Center, new Vector2(0f, 8f), new Vector2(540f, 44f), string.Empty);
        Text xp = EnsureText(panel, "XpText", 23, Center, new Vector2(0f, -42f), new Vector2(560f, 44f), string.Empty);
        title.color = oresBroken.color = oresEarned.color = xp.color = Ink;
        Button toHub = CreateSkinnedButton(panel, "ToHubButton", Center, new Vector2(-168f, -108f), new Vector2(154f, 54f), "허브로", 20, SkinKind.Secondary, out _);
        Button runAgain = CreateSkinnedButton(panel, "RunAgainButton", Center, new Vector2(0f, -108f), new Vector2(154f, 54f), "재도전", 20, SkinKind.Primary, out _);
        Button autoRun = CreateSkinnedButton(panel, "AutoRunButton", Center, new Vector2(168f, -108f), new Vector2(154f, 54f), "자동 반복", 20, SkinKind.Secondary, out _);

        SetRef(so, "_titleText", title);
        SetRef(so, "_oresBrokenText", oresBroken);
        SetRef(so, "_goldEarnedText", oresEarned);
        SetRef(so, "_xpText", xp);
        SetRef(so, "_toHubButton", toHub);
        SetRef(so, "_runAgainButton", runAgain);
        SetRef(so, "_autoRunButton", autoRun);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(view);
        root.gameObject.SetActive(false);
        return view;
    }

    private static RareEventView BuildRareOverlay(RectTransform canvas)
    {
        RectTransform overlay = EnsureRect(canvas, "RareEventOverlay", out _);
        StretchInParent(overlay);
        RareEventView view = GetOrAddComponent<RareEventView>(overlay.gameObject);
        var so = new SerializedObject(view);
        so.Update();
        SetRef(so, "_root", overlay.gameObject);

        RectTransform dim = EnsureRect(overlay, "Dim", out _);
        StretchInParent(dim);
        Image dimImage = EnsureImage(dim, new Color32(14, 21, 34, 184), true);
        dimImage.raycastTarget = true;

        Image oreImage = EnsureChildImage(overlay, "OreImage", Center, Vector2.zero, new Vector2(420f, 420f), Color.white, false);
        oreImage.preserveAspect = true;
        Text title = EnsureText(overlay, "TitleText", 44, Center, new Vector2(0f, 323f), new Vector2(600f, 68f), "희귀 광석 발견!", TextAnchor.MiddleCenter, true);
        Text progress = EnsureText(overlay, "ProgressText", 32, Center, new Vector2(0f, -278f), new Vector2(400f, 50f), "0 / 5");
        Text prompt = EnsureText(overlay, "PromptText", 28, Center, new Vector2(0f, -336f), new Vector2(600f, 50f), "눌러서 광석을 깨세요!");

        RectTransform jackpot = EnsureRect(overlay, "JackpotPanel", out _);
        SetRect(jackpot, Center, Vector2.zero, new Vector2(440f, 176f));
        UiSkin.ApplyPanel(EnsureImage(jackpot, SurfaceColor, false), s_WoodPanel, 96f);
        Text jackpotText = EnsureText(jackpot, "JackpotText", 36, Center, Vector2.zero, new Vector2(400f, 150f), "원석 +3\n경험치 +10");
        jackpot.gameObject.SetActive(false);

        RectTransform tap = EnsureRect(overlay, "TapButton", out _);
        StretchInParent(tap);
        Image tapImage = EnsureImage(tap, ClearColor, true);
        tapImage.color = ClearColor;
        tapImage.raycastTarget = true;
        Button tapButton = GetOrAddComponent<Button>(tap.gameObject);
        tapButton.targetGraphic = tapImage;
        tap.SetAsLastSibling();

        SetRef(so, "_dimImage", dimImage);
        SetRef(so, "_oreImage", oreImage);
        SetRef(so, "_titleText", title);
        SetRef(so, "_progressText", progress);
        SetRef(so, "_promptText", prompt);
        SetRef(so, "_jackpotPanel", jackpot.gameObject);
        SetRef(so, "_jackpotText", jackpotText);
        SetRef(so, "_tapButton", tapButton);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(view);
        overlay.gameObject.SetActive(false);
        return view;
    }

    private static SettingsView BuildSettings(RectTransform canvas, HubView hub)
    {
        Button openButton = null;
        if (hub != null)
        {
            var hubSo = new SerializedObject(hub);
            hubSo.Update();
            openButton = hubSo.FindProperty("_settingsButton")?.objectReferenceValue as Button;
        }

        RectTransform popup = EnsureRect(canvas, "SettingsPopup", out _);
        StretchInParent(popup);
        Image popupDim = EnsureImage(popup, DimColor, true);
        popupDim.raycastTarget = true;

        RectTransform panel = EnsureRect(popup, "Panel", out _);
        SetRect(panel, Center, Vector2.zero, new Vector2(980f, 880f));
        Image panelImage = EnsureImage(panel, SurfaceColor, true);
        ApplySkin(panelImage, SkinKind.Panel, 150f);

        Text title = EnsureText(panel, "TitleText", 30, Top, new Vector2(0f, -70f), new Vector2(400f, 46f), "환경설정", TextAnchor.MiddleCenter, true);
        Button closeButton = CreateSkinnedButton(panel, "CloseButton", TopRight, new Vector2(-80f, -70f), new Vector2(120f, 46f), "닫기", 20, SkinKind.Secondary, out _);

        EnsureText(panel, "TouchOffsetRowLabel", 22, LeftMiddle, new Vector2(250f, 250f), new Vector2(360f, 46f), "터치 위치 위로 보정", TextAnchor.MiddleLeft);
        Button touchButton = CreateSkinnedButton(panel, "TouchOffsetButton", RightMiddle, new Vector2(-190f, 250f), new Vector2(240f, 50f), "켜짐", 22, SkinKind.Secondary, out Text touchValue);
        EnsureText(panel, "SoundRowLabel", 22, LeftMiddle, new Vector2(250f, 170f), new Vector2(360f, 46f), "전체 소리", TextAnchor.MiddleLeft);
        Button soundButton = CreateSkinnedButton(panel, "SoundButton", RightMiddle, new Vector2(-190f, 170f), new Vector2(240f, 50f), "켜짐", 22, SkinKind.Secondary, out Text soundValue);

        EnsureText(panel, "SfxRowLabel", 22, LeftMiddle, new Vector2(250f, 90f), new Vector2(360f, 46f), "효과음 크기", TextAnchor.MiddleLeft);
        Slider sfxSlider = EnsureSlider(panel, "SfxSlider", new Vector2(-300f, 90f), new Vector2(250f, 26f));
        Text sfxValue = EnsureText(panel, "SfxValueText", 20, RightMiddle, new Vector2(-80f, 90f), new Vector2(110f, 44f), "100%");

        EnsureText(panel, "BgmRowLabel", 22, LeftMiddle, new Vector2(250f, 10f), new Vector2(360f, 46f), "배경음 크기", TextAnchor.MiddleLeft);
        Slider bgmSlider = EnsureSlider(panel, "BgmSlider", new Vector2(-300f, 10f), new Vector2(250f, 26f));
        Text bgmValue = EnsureText(panel, "BgmValueText", 20, RightMiddle, new Vector2(-80f, 10f), new Vector2(110f, 44f), "70%");

        EnsureText(panel, "ScreenShakeRowLabel", 22, LeftMiddle, new Vector2(250f, -70f), new Vector2(360f, 46f), "화면 흔들림", TextAnchor.MiddleLeft);
        Button shakeButton = CreateSkinnedButton(panel, "ScreenShakeButton", RightMiddle, new Vector2(-190f, -70f), new Vector2(240f, 50f), "켜짐", 22, SkinKind.Secondary, out Text shakeValue);
        EnsureText(panel, "HapticsRowLabel", 22, LeftMiddle, new Vector2(250f, -150f), new Vector2(360f, 46f), "진동", TextAnchor.MiddleLeft);
        Button hapticsButton = CreateSkinnedButton(panel, "HapticsButton", RightMiddle, new Vector2(-190f, -150f), new Vector2(240f, 50f), "켜짐", 22, SkinKind.Secondary, out Text hapticsValue);

        Button resetButton = CreateSkinnedButton(panel, "ResetButton", Center, new Vector2(0f, -290f), new Vector2(360f, 66f), "저장 데이터 초기화", 24, SkinKind.Danger, out _);

        // 2단계 확인 팝업
        RectTransform confirmPopup = EnsureRect(popup, "ConfirmPopup", out _);
        StretchInParent(confirmPopup);
        Image confirmDim = EnsureImage(confirmPopup, DimStrongColor, true);
        confirmDim.raycastTarget = true;

        RectTransform confirmPanel = EnsureRect(confirmPopup, "ConfirmPanel", out _);
        SetRect(confirmPanel, Center, Vector2.zero, new Vector2(700f, 360f));
        Image confirmPanelImage = EnsureImage(confirmPanel, SurfaceColor, true);
        ApplySkin(confirmPanelImage, SkinKind.Panel, 130f);
        EnsureText(confirmPanel, "ConfirmText", 24, Center, new Vector2(0f, 56f), new Vector2(620f, 130f),
            "저장 데이터를 초기화할까요?\n모든 원석·레벨·강화 기록이 사라지고 되돌릴 수 없습니다.");
        Button cancelButton = CreateSkinnedButton(confirmPanel, "ConfirmCancelButton", Center, new Vector2(-170f, -100f), new Vector2(260f, 64f), "취소", 22, SkinKind.Secondary, out _);
        Button confirmButton = CreateSkinnedButton(confirmPanel, "ConfirmResetButton", Center, new Vector2(170f, -100f), new Vector2(260f, 64f), "정말 초기화", 22, SkinKind.Danger, out _);

        confirmPopup.gameObject.SetActive(false);

        SettingsView view = GetOrAddComponent<SettingsView>(popup.gameObject);
        var so = new SerializedObject(view);
        so.Update();
        SetRef(so, "_root", popup.gameObject);
        SetRef(so, "_openButton", openButton);
        SetRef(so, "_closeButton", closeButton);
        SetRef(so, "_touchOffsetButton", touchButton);
        SetRef(so, "_touchOffsetLabel", touchValue);
        SetRef(so, "_soundButton", soundButton);
        SetRef(so, "_soundLabel", soundValue);
        SetRef(so, "_screenShakeButton", shakeButton);
        SetRef(so, "_screenShakeLabel", shakeValue);
        SetRef(so, "_hapticsButton", hapticsButton);
        SetRef(so, "_hapticsLabel", hapticsValue);
        SetRef(so, "_sfxSlider", sfxSlider);
        SetRef(so, "_sfxValueText", sfxValue);
        SetRef(so, "_bgmSlider", bgmSlider);
        SetRef(so, "_bgmValueText", bgmValue);
        SetRef(so, "_resetButton", resetButton);
        SetRef(so, "_confirmRoot", confirmPopup.gameObject);
        SetRef(so, "_confirmCancelButton", cancelButton);
        SetRef(so, "_confirmResetButton", confirmButton);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(view);

        // SettingsPopup은 씬에서 활성 상태로 둔다. 비활성이면 SettingsView.Awake가 돌지 않아 ⚙ 열기 버튼이 연결되지 않는다.
        // 첫 표시는 SettingsView.Awake의 SetOpen(false)가 닫아 준다.
        popup.gameObject.SetActive(true);
        return view;
    }

    private static Slider EnsureSlider(Transform parent, string name, Vector2 position, Vector2 size)
    {
        RectTransform root = EnsureRect(parent, name, out _);
        SetRect(root, RightMiddle, position, size);
        Image track = EnsureImage(root, TrackColor, true);
        UiSkin.ApplySliced(track, s_Track);
        Slider slider = GetOrAddComponent<Slider>(root.gameObject);

        RectTransform fillArea = EnsureRect(root, "Fill Area", out _);
        fillArea.anchorMin = new Vector2(0f, 0f);
        fillArea.anchorMax = new Vector2(1f, 1f);
        fillArea.pivot = Center;
        fillArea.offsetMin = new Vector2(0f, 3f);
        fillArea.offsetMax = new Vector2(0f, -3f);
        RectTransform fill = EnsureRect(fillArea, "Fill", out _);
        StretchInParent(fill);
        Image fillImage = EnsureImage(fill, XpFillColor, false);
        UiSkin.ApplySliced(fillImage, s_GreenFill);

        RectTransform handleArea = EnsureRect(root, "Handle Slide Area", out _);
        handleArea.anchorMin = new Vector2(0f, 0f);
        handleArea.anchorMax = new Vector2(1f, 1f);
        handleArea.pivot = Center;
        handleArea.offsetMin = new Vector2(12f, 0f);
        handleArea.offsetMax = new Vector2(-12f, 0f);
        RectTransform handle = EnsureRect(handleArea, "Handle", out _);
        handle.anchorMin = new Vector2(0f, 0f);
        handle.anchorMax = new Vector2(0f, 1f);
        handle.pivot = Center;
        handle.sizeDelta = new Vector2(24f, 0f);
        handle.anchoredPosition = Vector2.zero;
        Image handleImage = EnsureImage(handle, XpFillColor, true);
        UiSkin.ApplySliced(handleImage, s_GoldFill);

        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImage;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
        slider.value = 0.5f;
        return slider;
    }

    // 오브젝트 참조 배열을 그대로 쓴다(길이나 순서가 바뀌었을 때만 갱신해도 되지만, 멱등성을 위해 항상 같은 값으로 수렴).
    private static void SetArray<T>(SerializedObject so, string field, T[] values) where T : Object
    {
        SerializedProperty property = RequireProperty(so, field, so.targetObject.GetType().Name);
        if (property == null)
        {
            return;
        }

        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }

    // ---------------------------------------------------------------------
    // 데이터 드래프트 구조체
    // ---------------------------------------------------------------------

    private readonly struct NineSliceDraft
    {
        public readonly string FileName;
        public readonly Rect ContentRect;
        public readonly Vector4 ContentBorder;
        public readonly Vector4 FullCanvasBorder;

        public NineSliceDraft(string fileName, Rect contentRect, Vector4 contentBorder, Vector4 fullCanvasBorder)
        {
            FileName = fileName;
            ContentRect = contentRect;
            ContentBorder = contentBorder;
            FullCanvasBorder = fullCanvasBorder;
        }
    }

    private readonly struct SkillDraft
    {
        public readonly string Id;
        public readonly string DisplayName;
        public readonly int MaxLevel;
        public readonly MasteryStatType StatType;
        public readonly float ValuePerLevel;
        public readonly float UiX;
        public readonly float UiY;
        public readonly string[] Prerequisites;

        public SkillDraft(string id, string displayName, int maxLevel, MasteryStatType statType, float valuePerLevel,
            float uiX, float uiY, params string[] prerequisites)
        {
            Id = id;
            DisplayName = displayName;
            MaxLevel = maxLevel;
            StatType = statType;
            ValuePerLevel = valuePerLevel;
            UiX = uiX;
            UiY = uiY;
            Prerequisites = prerequisites;
        }
    }

    private readonly struct CostDraft
    {
        public readonly string OreId;
        public readonly int Amount;

        public CostDraft(string oreId, int amount)
        {
            OreId = oreId;
            Amount = amount;
        }
    }

    private readonly struct GeneralFacilityDraft
    {
        public readonly string AssetName;
        public readonly string Id;
        public readonly string DisplayName;
        public readonly FacilityEffectType EffectType;
        public readonly FacilityLabCategory LabCategory;
        public readonly int MaxLevel;
        public readonly int BaseCost;
        public readonly float CostGrowth;
        public readonly float ValuePerLevel;
        public readonly int SpawnCountPerLevel;
        public readonly float MapWidthPerLevel;
        public readonly string ZoneId;
        public readonly CostDraft[] BaseOreCost;

        public GeneralFacilityDraft(string assetName, string id, string displayName, FacilityEffectType effectType,
            FacilityLabCategory labCategory, int maxLevel, int baseCost, float costGrowth, float valuePerLevel,
            int spawnCountPerLevel, float mapWidthPerLevel, string zoneId, CostDraft[] baseOreCost)
        {
            AssetName = assetName;
            Id = id;
            DisplayName = displayName;
            EffectType = effectType;
            LabCategory = labCategory;
            MaxLevel = maxLevel;
            BaseCost = baseCost;
            CostGrowth = costGrowth;
            ValuePerLevel = valuePerLevel;
            SpawnCountPerLevel = spawnCountPerLevel;
            MapWidthPerLevel = mapWidthPerLevel;
            ZoneId = zoneId;
            BaseOreCost = baseOreCost;
        }
    }

    private readonly struct DroneFacilityDraft
    {
        public readonly string AssetName;
        public readonly string Id;
        public readonly string DisplayName;
        public readonly FacilityEffectType EffectType;
        public readonly int MaxLevel;
        public readonly float CostGrowth;
        public readonly float ValuePerLevel;
        public readonly float BonusDropChancePerLevel;
        public readonly int DroneBaseDamage;
        public readonly float DroneBaseSpeed;
        public readonly float DroneBaseRadius;
        public readonly string ZoneId;
        public readonly CostDraft[] BaseOreCost;

        public DroneFacilityDraft(string assetName, string id, string displayName, FacilityEffectType effectType, int maxLevel,
            float costGrowth, float valuePerLevel, float bonusDropChancePerLevel, int droneBaseDamage, float droneBaseSpeed,
            float droneBaseRadius, string zoneId, CostDraft[] baseOreCost)
        {
            AssetName = assetName;
            Id = id;
            DisplayName = displayName;
            EffectType = effectType;
            MaxLevel = maxLevel;
            CostGrowth = costGrowth;
            ValuePerLevel = valuePerLevel;
            BonusDropChancePerLevel = bonusDropChancePerLevel;
            DroneBaseDamage = droneBaseDamage;
            DroneBaseSpeed = droneBaseSpeed;
            DroneBaseRadius = droneBaseRadius;
            ZoneId = zoneId;
            BaseOreCost = baseOreCost;
        }
    }

    private readonly struct OreSeed
    {
        public readonly string AssetName;
        public readonly string Id;
        public readonly string DisplayName;
        public readonly string ArtStem;
        public readonly int MaxHp;
        public readonly int Value;
        public readonly float SpawnWeight;
        // v4.1 도감 원석 능력치(레벨당 증가, %는 비율 0.003 = 레벨당 +0.3%).
        public readonly MasteryStatType MasteryStat;
        public readonly float MasteryBonus;

        public OreSeed(string assetName, string id, string displayName, string artStem, int maxHp, int value, float spawnWeight,
            MasteryStatType masteryStat, float masteryBonus)
        {
            AssetName = assetName;
            Id = id;
            DisplayName = displayName;
            ArtStem = artStem;
            MaxHp = maxHp;
            Value = value;
            SpawnWeight = spawnWeight;
            MasteryStat = masteryStat;
            MasteryBonus = masteryBonus;
        }
    }

    private readonly struct ZoneDraft
    {
        public readonly string AssetName;
        public readonly string ZoneId;
        public readonly string ZoneName;
        public readonly int UnlockCost;
        public readonly int BackgroundHex;
        public readonly string ArtFolder;
        public readonly string EntranceFile;
        public readonly string FloorFile;
        public readonly CostDraft[] UnlockOreCost;
        public readonly OreSeed[] RegularOres;
        public readonly OreSeed RareOre;

        public ZoneDraft(string assetName, string zoneId, string zoneName, int unlockCost, int backgroundHex, string artFolder,
            string entranceFile, string floorFile, CostDraft[] unlockOreCost, OreSeed[] regularOres, OreSeed rareOre)
        {
            AssetName = assetName;
            ZoneId = zoneId;
            ZoneName = zoneName;
            UnlockCost = unlockCost;
            BackgroundHex = backgroundHex;
            ArtFolder = artFolder;
            EntranceFile = entranceFile;
            FloorFile = floorFile;
            UnlockOreCost = unlockOreCost;
            RegularOres = regularOres;
            RareOre = rareOre;
        }
    }
}
