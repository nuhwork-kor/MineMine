using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// 플레이스홀더 아트·FX 임포트 설정과 스프라이트 슬롯 연결을 메뉴 한 번으로 적용하는 에디터 툴.
/// 임포트·슬라이스는 값이 다를 때만 갱신하고, 수동으로 바꾼 스프라이트 슬롯은 Force 메뉴에서만 덮어쓴다.
/// 런타임 코드는 스프라이트 이름·경로를 모르고 OreDataSO 직렬화 슬롯과 Inspector 참조만 읽는다.
///
/// FX 시트 훅 메모
/// - RareEventController._auraPrefab: 비어 있을 때만 AuraPlaceholder.prefab(첫 프레임)을 만들어 연결한다.
/// - GameFeelService._sparkPrefab: 자동 배선하지 않는다. 필요하면 fx_impact_spark_sheet_0~_80(9×9, _0 빈 프레임),
///   fx_aura_twirl_sheet_0~_63(8×8, 뒤 3칸 빈 프레임) 중 고른 프레임을 ParticleSystem Texture Sheet Animation의
///   Start Frame/Frame Count에 지정한다.
/// </summary>
public static class MineMineArtVfxSetupTool
{
    private const string Title = "MineMine Placeholder Art & VFX";
    private const string RootFolder = "Assets/_Project";
    private const string OresFolder = RootFolder + "/Art/Placeholder/Ores";
    private const string FxFolder = RootFolder + "/Art/Placeholder/FX";
    private const string RareFolder = RootFolder + "/Art/Placeholder/Rare";
    private const string TempSpriteFolder = RootFolder + "/Art/Sprites/Temp";
    private const string OreDataFolder = RootFolder + "/ScriptableObjects/Ores";
    private const string ZoneFolder = RootFolder + "/ScriptableObjects/Zones";
    private const string FxPrefabFolder = RootFolder + "/Prefabs/FX";
    private const string AuraPrefabPath = FxPrefabFolder + "/AuraPlaceholder.prefab";
    private const string AuraSheetPath = FxFolder + "/fx_aura_twirl_sheet.png";
    private const string AuraFrameName = "fx_aura_twirl_sheet_0";

    private const int FxCellSize = 100;
    private const int RareMinTextureSize = 1024;
    private const int RareMaxTextureSize = 2048;
    private const float OrePixelsPerUnit = 32f;
    private const float FxPixelsPerUnit = 100f;
    // 1024px 클로즈업을 PPU 32로 두면 월드에서 32유닛이 되므로 UI Image 전용으로 PPU 100을 유지한다.
    private const float RarePixelsPerUnit = 100f;
    // 일반 광석(0)·드론(1) 위, 스파크 파티클(3) 아래에 그려 아우라가 광석을 감싸 보이게 한다.
    private const int AuraSortingOrder = 2;

    private static readonly Vector2 Center = new(0.5f, 0.5f);
    private static readonly ImportSpec OreSpec = new(SpriteImportMode.Single, OrePixelsPerUnit, true, true, 0);
    private static readonly ImportSpec FxSpec = new(SpriteImportMode.Multiple, FxPixelsPerUnit, true, false, 0);
    private static readonly ImportSpec RareSpec = new(SpriteImportMode.Single, RarePixelsPerUnit, false, false, RareMinTextureSize);

    // 신규 초안 5종은 에셋이 없을 때만 이 수치로 만든다(기존 에셋·수동 튜닝 값은 덮지 않음).
    private static readonly OreDraft[] DraftOres =
    {
        new OreDraft("OreData_Coal", "coal", "Coal", "ore_coal.png", 3, 1, 1f, 3, MasteryStatType.None, 0f),
        new OreDraft("OreData_Silver", "silver", "Silver", "ore_silver.png", 4, 2, 0.6f, 3, MasteryStatType.None, 0f),
        new OreDraft("OreData_Gold", "gold", "Gold", "ore_gold.png", 5, 4, 0.35f, 3, MasteryStatType.None, 0f),
        new OreDraft("OreData_Mithril", "mithril", "Mithril", "ore_mithril.png", 7, 8, 0.18f, 3, MasteryStatType.None, 0f),
        new OreDraft("OreData_Adamantite", "adamantite", "Adamantite", "ore_adamantite.png", 10, 15, 0.08f, 3, MasteryStatType.None, 0f),
    };

    private static int _importUpdated;
    private static int _importKept;
    private static int _linked;
    private static int _kept;
    private static int _created;
    private static int _warnings;

    [MenuItem("MineMine/Apply Placeholder Art & VFX")]
    public static void ApplyPlaceholderArtAndVfx()
    {
        Run(false);
    }

    [MenuItem("MineMine/Apply Placeholder Art & VFX (Force)")]
    public static void ApplyPlaceholderArtAndVfxForce()
    {
        Run(true);
    }

    private static void Run(bool force)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog(Title, "Play 모드를 끝낸 뒤 다시 실행하세요.", "OK");
            return;
        }

        if (force && !EditorUtility.DisplayDialog(Title,
                "수동으로 바꾼 스프라이트·클로즈업 슬롯까지 플레이스홀더 매핑으로 다시 덮어씁니다.\n계속할까요?",
                "덮어쓰기", "취소"))
        {
            return;
        }

        _importUpdated = _importKept = _linked = _kept = _created = _warnings = 0;
        try
        {
            RunApply(force);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            EditorUtility.DisplayDialog(Title, "적용을 중단했습니다. Console을 확인하세요.\n" + exception.Message, "OK");
        }
    }

    private static void RunApply(bool force)
    {
        ConfigureSingleSpriteFolder(OresFolder, OreSpec);
        ConfigureFxFolder();
        ConfigureSingleSpriteFolder(RareFolder, RareSpec);

        WireOreSprites(force);
        WireRareSprites(force);
        WireAura();

        AssetDatabase.SaveAssets();

        EditorUtility.DisplayDialog(Title,
            $"임포트 갱신 {_importUpdated} / 유지 {_importKept}\n" +
            $"스프라이트 연결 {_linked} / 기존 유지 {_kept}\n" +
            $"에셋 생성 {_created} / 경고 {_warnings}" +
            (_warnings > 0 ? "\n경고 내용은 Console에서 확인하세요." : ""), "OK");
    }

    private static void ConfigureSingleSpriteFolder(string folder, ImportSpec spec)
    {
        string[] paths = FindPngPaths(folder);
        if (paths.Length == 0)
        {
            Warn($"{folder} 폴더에서 PNG를 찾지 못했습니다.");
            return;
        }

        foreach (string path in paths)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
            {
                Warn($"TextureImporter를 찾지 못해 임포트 설정을 건너뜁니다. {path}");
                continue;
            }

            if (ApplyImporterSettings(importer, spec))
            {
                importer.SaveAndReimport();
                _importUpdated++;
            }
            else
            {
                _importKept++;
            }
        }
    }

    private static void ConfigureFxFolder()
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
                Warn($"TextureImporter를 찾지 못해 임포트 설정을 건너뜁니다. {path}");
                continue;
            }

            bool changed = ApplyImporterSettings(importer, FxSpec);
            if (changed)
            {
                importer.SaveAndReimport();
                importer = AssetImporter.GetAtPath(path) as TextureImporter;
            }

            bool sliced = importer != null && ResliceFxSheet(importer, path);
            if (changed || sliced)
            {
                _importUpdated++;
            }
            else
            {
                _importKept++;
            }
        }
    }

    /// <summary>값이 다를 때만 임포터 필드를 바꾸고 true를 반환한다. 재임포트는 호출자가 한 번만 실행한다.</summary>
    private static bool ApplyImporterSettings(TextureImporter importer, ImportSpec spec)
    {
        bool changed = false;

        if (importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            changed = true;
        }

        if (importer.spriteImportMode != spec.Mode)
        {
            importer.spriteImportMode = spec.Mode;
            changed = true;
        }

        if (!Mathf.Approximately(importer.spritePixelsPerUnit, spec.PixelsPerUnit))
        {
            importer.spritePixelsPerUnit = spec.PixelsPerUnit;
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

        if (importer.alphaIsTransparency != spec.AlphaIsTransparency)
        {
            importer.alphaIsTransparency = spec.AlphaIsTransparency;
            changed = true;
        }

        if (spec.ClampWrap && importer.wrapMode != TextureWrapMode.Clamp)
        {
            importer.wrapMode = TextureWrapMode.Clamp;
            changed = true;
        }

        if (spec.MinTextureSize > 0 && importer.maxTextureSize < spec.MinTextureSize)
        {
            importer.maxTextureSize = Mathf.Max(spec.MinTextureSize, RareMaxTextureSize);
            changed = true;
        }

        // Single 스프라이트는 피벗을 중앙(0.5, 0.5)으로 둔다. Multiple은 프레임별 피벗을 SpriteRect로 지정한다.
        if (spec.Mode == SpriteImportMode.Single)
        {
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            if (settings.spriteAlignment != (int)SpriteAlignment.Center ||
                (settings.spritePivot - Center).sqrMagnitude > 0.0001f)
            {
                settings.spriteAlignment = (int)SpriteAlignment.Center;
                settings.spritePivot = Center;
                importer.SetTextureSettings(settings);
                changed = true;
            }
        }

        return changed;
    }

    /// <summary>FX 시트를 100×100 셀 그리드로 다시 슬라이스한다. 기존 rect가 이미 원하는 그리드면 아무것도 하지 않는다.</summary>
    private static bool ResliceFxSheet(TextureImporter importer, string path)
    {
        if (!(AssetDatabase.LoadAssetAtPath<Texture2D>(path) is Texture2D texture))
        {
            Warn($"텍스처를 읽지 못해 FX 슬라이스를 건너뜁니다. {path}");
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
            Warn($"Sprite Editor 데이터 프로바이더를 얻지 못해 슬라이스를 건너뜁니다. {path}");
            return false;
        }

        provider.InitSpriteEditorDataProvider();
        SpriteRect[] current = provider.GetSpriteRects();
        if (IsDesiredGrid(current, baseName, cols, rows, height))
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
                // SpriteRect는 텍스처 좌하단이 원점(y 위쪽)이므로 행을 왼쪽 위(0번)부터 뒤집어 계산한다.
                rect = new Rect(column * FxCellSize, height - (row + 1) * FxCellSize, FxCellSize, FxCellSize),
                alignment = SpriteAlignment.Center,
                pivot = Center,
            };
            pairs.Add(new SpriteNameFileIdPair(frameName, spriteId));
        }

        provider.SetSpriteRects(rects);
        ISpriteNameFileIdDataProvider nameFileIds = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
        if (nameFileIds != null)
        {
            nameFileIds.SetNameFileIdPairs(pairs);
        }

        provider.Apply();
        importer.SaveAndReimport();
        return true;
    }

    private static bool IsDesiredGrid(SpriteRect[] rects, string baseName, int cols, int rows, int textureHeight)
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
            // Center 정렬이면 Unity가 pivot을 (0,0)으로 직렬화하므로 정렬 값만 확인한다.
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

    private static void WireOreSprites(bool force)
    {
        OreDataSO testOre = AssetDatabase.LoadAssetAtPath<OreDataSO>(OreDataFolder + "/OreData_Test.asset");
        if (testOre == null)
        {
            Warn("OreData_Test.asset이 없어 기본 광석 스프라이트 연결을 건너뜁니다. 먼저 MineMine → Setup Week 1 Scene을 실행하세요.");
        }
        else
        {
            WireSpriteField(testOre, "_sprite", LoadSingleSprite(OresFolder + "/stone_01.png"), force);
        }

        foreach (OreDraft draft in DraftOres)
        {
            Sprite sprite = LoadSingleSprite($"{OresFolder}/{draft.SpriteFile}");
            EnsureDraftOre(draft, sprite, force);
        }
    }

    private static void EnsureDraftOre(OreDraft draft, Sprite sprite, bool force)
    {
        string path = $"{OreDataFolder}/{draft.AssetName}.asset";
        OreDataSO ore = AssetDatabase.LoadAssetAtPath<OreDataSO>(path);
        if (ore != null)
        {
            WireSpriteField(ore, "_sprite", sprite, force);
            return;
        }

        if (AssetDatabase.LoadMainAssetAtPath(path) != null)
        {
            Warn($"다른 형식의 에셋이 있어 덮어쓸 수 없습니다. {path}");
            return;
        }

        ore = ScriptableObject.CreateInstance<OreDataSO>();
        AssetDatabase.CreateAsset(ore, path);
        var so = new SerializedObject(ore);
        so.FindProperty("_id").stringValue = draft.Id;
        so.FindProperty("_displayName").stringValue = draft.DisplayName;
        so.FindProperty("_sprite").objectReferenceValue = sprite;
        so.FindProperty("_maxHp").intValue = draft.MaxHp;
        so.FindProperty("_value").intValue = draft.Value;
        so.FindProperty("_spawnWeight").floatValue = draft.SpawnWeight;
        so.FindProperty("_isRareEvent").boolValue = false;
        so.FindProperty("_masteryXpPerLevel").intValue = draft.MasteryXpPerLevel;
        so.FindProperty("_masteryStatType").intValue = (int)draft.StatType;
        so.FindProperty("_masteryBonusPerLevel").floatValue = draft.BonusPerLevel;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(ore);
        _created++;

        if (sprite != null)
        {
            _linked++;
        }
        else
        {
            Warn($"{draft.SpriteFile} 스프라이트를 찾지 못해 {path}의 _sprite를 비워 두었습니다.");
        }
    }

    private static void WireRareSprites(bool force)
    {
        OreDataSO rareGem = AssetDatabase.LoadAssetAtPath<OreDataSO>(OreDataFolder + "/OreData_RareGem.asset");
        Sprite stoneCloseUp = LoadSingleSprite(RareFolder + "/rare_stone_closeup.png");
        Sprite crystalCloseUp = LoadSingleSprite(RareFolder + "/rare_crystal_closeup.png");

        if (rareGem != null)
        {
            WireSpriteField(rareGem, "_closeUpSprite", stoneCloseUp, force);
        }
        else
        {
            Warn("OreData_RareGem.asset이 없어 희귀 클로즈업 연결을 건너뜁니다. 먼저 MineMine → Setup Week 3을 실행하세요.");
        }

        OreDataSO rareCrystal = EnsureRareCrystal(rareGem, crystalCloseUp, force);
        if (rareCrystal != null)
        {
            WireCrystalMineRareOres(rareGem, rareCrystal);
        }
    }

    private static OreDataSO EnsureRareCrystal(OreDataSO rareGem, Sprite closeUpSprite, bool force)
    {
        string path = OreDataFolder + "/OreData_RareCrystal.asset";
        OreDataSO crystal = AssetDatabase.LoadAssetAtPath<OreDataSO>(path);
        if (crystal != null)
        {
            WireSpriteField(crystal, "_closeUpSprite", closeUpSprite, force);
            return crystal;
        }

        if (AssetDatabase.LoadMainAssetAtPath(path) != null)
        {
            Warn($"다른 형식의 에셋이 있어 OreData_RareCrystal을 만들 수 없습니다. {path}");
            return null;
        }

        crystal = ScriptableObject.CreateInstance<OreDataSO>();
        AssetDatabase.CreateAsset(crystal, path);
        // 수치는 OreData_RareGem과 동일하게 복사하고, RareGem이 없을 때만 이슈 #23의 초안값을 쓴다.
        var so = new SerializedObject(crystal);
        so.FindProperty("_id").stringValue = "rare_crystal";
        so.FindProperty("_displayName").stringValue = "Rare Crystal";
        so.FindProperty("_sprite").objectReferenceValue = rareGem != null ? rareGem.Sprite : null;
        so.FindProperty("_maxHp").intValue = rareGem != null ? rareGem.MaxHp : 10;
        so.FindProperty("_value").intValue = rareGem != null ? rareGem.Value : 25;
        so.FindProperty("_spawnWeight").floatValue = rareGem != null ? rareGem.SpawnWeight : 0f;
        so.FindProperty("_isRareEvent").boolValue = true;
        so.FindProperty("_masteryXpPerLevel").intValue = rareGem != null ? rareGem.MasteryXpPerLevel : 5;
        so.FindProperty("_masteryStatType").intValue = rareGem != null ? (int)rareGem.MasteryStatType : (int)MasteryStatType.Luck;
        so.FindProperty("_masteryBonusPerLevel").floatValue = rareGem != null ? rareGem.MasteryBonusPerLevel : 0.02f;
        so.FindProperty("_closeUpSprite").objectReferenceValue = closeUpSprite;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(crystal);
        _created++;

        if (closeUpSprite != null)
        {
            _linked++;
        }
        else
        {
            Warn("rare_crystal_closeup.png 스프라이트를 찾지 못해 OreData_RareCrystal._closeUpSprite를 비워 두었습니다.");
        }

        return crystal;
    }

    private static void WireCrystalMineRareOres(OreDataSO rareGem, OreDataSO rareCrystal)
    {
        string path = ZoneFolder + "/MineZone_CrystalMine.asset";
        MineZoneSO crystalMine = AssetDatabase.LoadAssetAtPath<MineZoneSO>(path);
        if (crystalMine == null)
        {
            Warn("MineZone_CrystalMine.asset이 없어 희귀 광석 구성을 건너뜁니다. 먼저 MineMine → Setup Week 3을 실행하세요.");
            return;
        }

        var so = new SerializedObject(crystalMine);
        SerializedProperty array = so.FindProperty("_rareEventOres");
        if (array == null)
        {
            Warn("MineZoneSO에 _rareEventOres 필드가 없어 건너뜁니다.");
            return;
        }

        // 비어 있거나 Setup Week 3 기본값([RareGem])일 때만 바꿔 사용자가 직접 짠 구성을 보존한다.
        bool isEmpty = array.arraySize == 0;
        bool isDefaultGemOnly = rareGem != null && array.arraySize == 1 &&
            array.GetArrayElementAtIndex(0).objectReferenceValue == rareGem;
        if (!isEmpty && !isDefaultGemOnly)
        {
            _kept++;
            return;
        }

        array.arraySize = 1;
        array.GetArrayElementAtIndex(0).objectReferenceValue = rareCrystal;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(crystalMine);
        _linked++;
    }

    private static void WireAura()
    {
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

        RareEventController controller = FindLoadedSceneComponent<RareEventController>();
        if (controller == null)
        {
            Warn("RareEventController를 찾지 못해 _auraPrefab 연결을 건너뜁니다. Game 씬을 연 상태에서 다시 실행하세요.");
            return;
        }

        var so = new SerializedObject(controller);
        SerializedProperty slot = so.FindProperty("_auraPrefab");
        if (slot == null)
        {
            Warn("RareEventController에 _auraPrefab 필드가 없어 건너뜁니다.");
            return;
        }

        if (slot.objectReferenceValue != null)
        {
            // FX 훅은 비어 있는 슬롯만 채운다(Force 대상은 스프라이트 매핑 슬롯뿐).
            _kept++;
            return;
        }

        slot.objectReferenceValue = auraRenderer;
        so.ApplyModifiedPropertiesWithoutUndo();
        _linked++;

        Scene scene = controller.gameObject.scene;
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
        {
            Warn("아우라 프리팹은 연결했지만 Game 씬을 저장하지 못했습니다. 씬을 직접 저장하세요.");
        }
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

            _created++;
        }
        else
        {
            _kept++;
        }

        var auraRenderer = prefab.GetComponent<SpriteRenderer>();
        if (auraRenderer == null)
        {
            Warn($"아우라 프리팹에 SpriteRenderer가 없습니다. {AuraPrefabPath}");
        }

        return auraRenderer;
    }

    /// <summary>OreDataSO의 스프라이트 슬롯을 연결한다. null·Temp 스프라이트일 때만 교체하고 수동 변경은 보존한다.</summary>
    private static void WireSpriteField(OreDataSO ore, string field, Sprite target, bool force)
    {
        if (target == null)
        {
            Warn($"{field}에 연결할 스프라이트를 찾지 못해 건너뜁니다. {AssetDatabase.GetAssetPath(ore)}");
            return;
        }

        var so = new SerializedObject(ore);
        SerializedProperty slot = so.FindProperty(field);
        if (slot == null)
        {
            Warn($"OreDataSO에 {field} 필드가 없어 건너뜁니다. {AssetDatabase.GetAssetPath(ore)}");
            return;
        }

        var current = slot.objectReferenceValue as Sprite;
        if (current == target)
        {
            _kept++;
            return;
        }

        if (!force && current != null && !IsTempSprite(current))
        {
            _kept++;
            return;
        }

        slot.objectReferenceValue = target;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(ore);
        _linked++;
    }

    private static bool IsTempSprite(Sprite sprite)
    {
        string path = AssetDatabase.GetAssetPath(sprite);
        return !string.IsNullOrEmpty(path) &&
            path.StartsWith(TempSpriteFolder + "/", StringComparison.Ordinal);
    }

    private static string[] FindPngPaths(string folder)
    {
        if (!AssetDatabase.IsValidFolder(folder))
        {
            return Array.Empty<string>();
        }

        string[] guids = AssetDatabase.FindAssets("", new[] { folder });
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

    private static Sprite LoadSingleSprite(string path)
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
        foreach (Object asset in assets)
        {
            if (asset is Sprite sprite)
            {
                return sprite;
            }
        }

        return null;
    }

    private static Sprite LoadFxFrame(string path, string frameName)
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
        foreach (Object asset in assets)
        {
            if (asset is Sprite sprite && sprite.name == frameName)
            {
                return sprite;
            }
        }

        return null;
    }

    private static T FindLoadedSceneComponent<T>() where T : Component
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded)
            {
                continue;
            }

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                T component = root.GetComponentInChildren<T>(true);
                if (component != null)
                {
                    return component;
                }
            }
        }

        return null;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
        {
            return;
        }

        int separator = path.LastIndexOf('/');
        string parent = path.Substring(0, separator);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(separator + 1));
    }

    private static void Warn(string message)
    {
        _warnings++;
        Debug.LogWarning("[MineMineArtVfx] " + message);
    }

    private readonly struct ImportSpec
    {
        public readonly SpriteImportMode Mode;
        public readonly float PixelsPerUnit;
        public readonly bool AlphaIsTransparency;
        public readonly bool ClampWrap;
        public readonly int MinTextureSize;

        public ImportSpec(SpriteImportMode mode, float pixelsPerUnit, bool alphaIsTransparency, bool clampWrap,
            int minTextureSize)
        {
            Mode = mode;
            PixelsPerUnit = pixelsPerUnit;
            AlphaIsTransparency = alphaIsTransparency;
            ClampWrap = clampWrap;
            MinTextureSize = minTextureSize;
        }
    }

    private readonly struct OreDraft
    {
        public readonly string AssetName;
        public readonly string Id;
        public readonly string DisplayName;
        public readonly string SpriteFile;
        public readonly int MaxHp;
        public readonly int Value;
        public readonly float SpawnWeight;
        public readonly int MasteryXpPerLevel;
        public readonly MasteryStatType StatType;
        public readonly float BonusPerLevel;

        public OreDraft(string assetName, string id, string displayName, string spriteFile, int maxHp, int value,
            float spawnWeight, int masteryXpPerLevel, MasteryStatType statType, float bonusPerLevel)
        {
            AssetName = assetName;
            Id = id;
            DisplayName = displayName;
            SpriteFile = spriteFile;
            MaxHp = maxHp;
            Value = value;
            SpawnWeight = spawnWeight;
            MasteryXpPerLevel = masteryXpPerLevel;
            StatType = statType;
            BonusPerLevel = bonusPerLevel;
        }
    }
}
