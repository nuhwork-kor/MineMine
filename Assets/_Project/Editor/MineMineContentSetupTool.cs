using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Week 4 콘텐츠 확장(6개 광산 × 6종 광물 = 36종)을 한 번에 만들고 갱신하는 에디터 툴.
/// 이 파일의 표가 단일 소스이며, 몇 번을 실행해도 같은 경로의 에셋을 갱신할 뿐 중복 생성하지 않는다.
/// Game 씬의 GameBootstrap에 광산 6개와 광석 36종을 순서대로 연결하고, 예전 에셋은 삭제하지 않는다.
/// .meta 파일은 직접 건드리지 않는다(Unity 에디터가 생성·관리).
/// </summary>
public static class MineMineContentSetupTool
{
    private const string Title = "MineMine Setup Week 4 Content";
    private const string RootFolder = "Assets/_Project";
    private const string OresFolder = RootFolder + "/Art/Placeholder/Ores";
    private const string RareFolder = RootFolder + "/Art/Placeholder/Rare";
    private const string OreDataFolder = RootFolder + "/ScriptableObjects/Ores";
    private const string ZoneFolder = RootFolder + "/ScriptableObjects/Zones";
    private const string SkillsFolder = RootFolder + "/ScriptableObjects/Skills";
    private const string FacilitiesFolder = RootFolder + "/ScriptableObjects/Facilities";

    // 스킬·시설 표시 이름(한글, MM-16). _id 키는 그대로 두어 기존 세이브가 깨지지 않게 한다.
    private static readonly (string Id, string DisplayName)[] SkillDisplayNames =
    {
        ("mining_basics", "채굴 기초"),
        ("strong_arm", "강한 팔"),
        ("wide_swing", "넓은 스윙"),
        ("heavy_swing", "강타"),
        ("greed", "탐욕"),
        ("deep_pockets", "깊은 주머니"),
        ("lucky_eye", "행운의 눈"),
        ("quick_hands", "빠른 손"),
        ("rapid_strikes", "연타"),
        ("sharp_edge", "예리한 날"),
        ("earthbreaker", "대지 분쇄"),
        ("bomb_node", "폭탄 해금"),
    };

    private static readonly (string Id, string DisplayName)[] FacilityDisplayNames =
    {
        ("drone", "드론 배치"),
        ("luck", "행운 증폭"),
        ("value_multiplier", "원석 추가 획득"),
        ("run_duration", "런 시간 연장"),
        ("spawn_expansion", "스폰량 확장"),
    };

    private static readonly ZoneDraft[] Zones = BuildZones();
    private static readonly Dictionary<string, Sprite> SpriteCache = new();
    private static int _created;
    private static int _updated;
    private static int _kept;
    private static int _warnings;

    [MenuItem("MineMine/Setup Week 4 Content (6 Zones x 6 Ores)")]
    public static void SetupWeek4Content()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog(Title, "Play 모드를 끝낸 뒤 다시 실행하세요.", "OK");
            return;
        }

        _created = _updated = _kept = _warnings = 0;
        SpriteCache.Clear();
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
        GameBootstrap bootstrap = FindBootstrap();
        if (bootstrap == null)
        {
            EditorUtility.DisplayDialog(Title,
                "Game 씬을 연 상태에서 실행하세요. (GameBootstrap을 찾지 못했습니다.)", "OK");
            return;
        }

        EnsureFolder(OreDataFolder);
        EnsureFolder(ZoneFolder);
        LocalizeUpgradeNames();

        var zoneAssets = new List<MineZoneSO>(Zones.Length);
        var allOres = new List<OreDataSO>(Zones.Length * 6);
        foreach (ZoneDraft zone in Zones)
        {
            var regularOres = new OreDataSO[zone.RegularOres.Length];
            for (int i = 0; i < zone.RegularOres.Length; i++)
            {
                regularOres[i] = EnsureOre(zone.RegularOres[i]);
                allOres.Add(regularOres[i]);
            }

            OreDataSO rareOre = EnsureOre(zone.RareOre);
            allOres.Add(rareOre);
            zoneAssets.Add(EnsureZone(zone, regularOres, rareOre));
        }

        // 허브의 광산 순환과 도감·마스터리 등록이 같은 순서를 보도록 부트스트랩 배열을 통째로 맞춘다.
        var setup = new SerializedObject(bootstrap);
        SetObjectArray(setup, "_zones", zoneAssets.ToArray(), "GameBootstrap._zones");
        SetObjectArray(setup, "_oreTable", allOres.ToArray(), "GameBootstrap._oreTable");
        setup.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(bootstrap);

        AssetDatabase.SaveAssets();
        Scene scene = bootstrap.gameObject.scene;
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
        {
            Warn("에셋은 갱신했지만 Game 씬을 저장하지 못했습니다. 씬을 직접 저장하세요.");
        }

        EditorUtility.DisplayDialog(Title,
            $"에셋 생성 {_created} / 갱신 {_updated} / 유지 {_kept}\n" +
            $"광산 {zoneAssets.Count}개 · 광물 {allOres.Count}종 연결" +
            (_warnings > 0 ? $"\n경고 {_warnings}건 (Console 확인)" : ""), "OK");
    }

    // 스킬 노드·시설 업그레이드 에셋의 표시 이름만 한글로 맞춘다. Id는 건드리지 않는다.
    private static void LocalizeUpgradeNames()
    {
        foreach (var (id, displayName) in SkillDisplayNames)
        {
            string path = $"{SkillsFolder}/SkillNode_{id}.asset";
            SkillNodeSO asset = AssetDatabase.LoadAssetAtPath<SkillNodeSO>(path);
            if (asset == null || asset.Id != id)
            {
                continue;
            }

            var so = new SerializedObject(asset);
            bool changed = SetString(so, "_displayName", displayName, path);
            if (changed)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
            }

            CountAsset(false, changed);
        }

        foreach (var (id, displayName) in FacilityDisplayNames)
        {
            string path = $"{FacilitiesFolder}/Facility_{id}.asset";
            FacilityUpgradeSO asset = AssetDatabase.LoadAssetAtPath<FacilityUpgradeSO>(path);
            if (asset == null || asset.Id != id)
            {
                continue;
            }

            var so = new SerializedObject(asset);
            bool changed = SetString(so, "_displayName", displayName, path);
            if (changed)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
            }

            CountAsset(false, changed);
        }
    }

    private static OreDataSO EnsureOre(OreDraft draft)
    {
        string path = $"{OreDataFolder}/{draft.AssetName}.asset";
        OreDataSO ore = AssetDatabase.LoadAssetAtPath<OreDataSO>(path);
        bool created = ore == null;
        if (created)
        {
            if (AssetDatabase.LoadMainAssetAtPath(path) != null)
            {
                throw new InvalidOperationException($"다른 형식의 에셋이 있어 덮어쓸 수 없습니다. {path}");
            }

            ore = ScriptableObject.CreateInstance<OreDataSO>();
            AssetDatabase.CreateAsset(ore, path);
        }

        var so = new SerializedObject(ore);
        bool changed = false;
        changed |= SetString(so, "_id", draft.Id, path);
        changed |= SetString(so, "_displayName", draft.DisplayName, path);
        Sprite sprite = LoadSprite($"{OresFolder}/{draft.SpriteFile}", draft.SpriteFile);
        if (sprite != null)
        {
            changed |= SetObject(so, "_sprite", sprite, path);
        }

        changed |= SetColor(so, "_tintColor", draft.Tint, path);
        changed |= SetInt(so, "_maxHp", draft.MaxHp, path);
        changed |= SetInt(so, "_value", draft.Value, path);
        changed |= SetFloat(so, "_spawnWeight", draft.SpawnWeight, path);
        changed |= SetBool(so, "_isRareEvent", draft.IsRareEvent, path);
        changed |= SetInt(so, "_masteryXpPerLevel", draft.MasteryXpPerLevel, path);
        changed |= SetInt(so, "_masteryStatType", (int)draft.StatType, path);
        changed |= SetFloat(so, "_masteryBonusPerLevel", draft.MasteryBonusPerLevel, path);

        // 돌·수정 희귀 광석만 전용 클로즈업을 쓰고, 나머지 4종은 비워 두어 CloseUpSprite가 맵 스프라이트로 폴백하게 한다.
        if (string.IsNullOrEmpty(draft.CloseUpFile))
        {
            changed |= SetObject(so, "_closeUpSprite", null, path);
        }
        else
        {
            Sprite closeUp = LoadSprite($"{RareFolder}/{draft.CloseUpFile}", draft.CloseUpFile);
            if (closeUp != null)
            {
                changed |= SetObject(so, "_closeUpSprite", closeUp, path);
            }
        }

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
        string path = $"{ZoneFolder}/{draft.AssetName}.asset";
        MineZoneSO zone = AssetDatabase.LoadAssetAtPath<MineZoneSO>(path);
        bool created = zone == null;
        if (created)
        {
            if (AssetDatabase.LoadMainAssetAtPath(path) != null)
            {
                throw new InvalidOperationException($"다른 형식의 에셋이 있어 덮어쓸 수 없습니다. {path}");
            }

            zone = ScriptableObject.CreateInstance<MineZoneSO>();
            AssetDatabase.CreateAsset(zone, path);
        }

        var so = new SerializedObject(zone);
        bool changed = false;
        changed |= SetString(so, "_zoneId", draft.ZoneId, path);
        changed |= SetString(so, "_zoneName", draft.ZoneName, path);
        changed |= SetInt(so, "_unlockCost", draft.UnlockCost, path);
        changed |= SetObjectArray(so, "_regularOres", regularOres, path);
        changed |= SetObjectArray(so, "_rareEventOres", new Object[] { rareOre }, path);
        changed |= SetColor(so, "_backgroundColor", draft.Background, path);

        if (changed)
        {
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(zone);
        }

        CountAsset(created, changed);
        return zone;
    }

    private static void CountAsset(bool created, bool changed)
    {
        if (created)
        {
            _created++;
        }
        else if (changed)
        {
            _updated++;
        }
        else
        {
            _kept++;
        }
    }

    private static Sprite LoadSprite(string path, string fileName)
    {
        if (SpriteCache.TryGetValue(path, out Sprite cached))
        {
            return cached;
        }

        Sprite sprite = null;
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            if (asset is Sprite found)
            {
                sprite = found;
                break;
            }
        }

        if (sprite == null)
        {
            Warn($"{fileName} 스프라이트를 찾지 못했습니다. MineMine → Apply Placeholder Art & VFX 실행 후 다시 시도하세요. ({path})");
        }

        SpriteCache[path] = sprite;
        return sprite;
    }

    private static bool SetString(SerializedObject so, string field, string value, string path)
    {
        SerializedProperty property = RequireProperty(so, field, path);
        if (property == null || property.stringValue == value)
        {
            return false;
        }

        property.stringValue = value;
        return true;
    }

    private static bool SetInt(SerializedObject so, string field, int value, string path)
    {
        SerializedProperty property = RequireProperty(so, field, path);
        if (property == null || property.intValue == value)
        {
            return false;
        }

        property.intValue = value;
        return true;
    }

    private static bool SetFloat(SerializedObject so, string field, float value, string path)
    {
        SerializedProperty property = RequireProperty(so, field, path);
        if (property == null || Mathf.Abs(property.floatValue - value) < 0.0001f)
        {
            return false;
        }

        property.floatValue = value;
        return true;
    }

    private static bool SetBool(SerializedObject so, string field, bool value, string path)
    {
        SerializedProperty property = RequireProperty(so, field, path);
        if (property == null || property.boolValue == value)
        {
            return false;
        }

        property.boolValue = value;
        return true;
    }

    private static bool SetColor(SerializedObject so, string field, Color value, string path)
    {
        SerializedProperty property = RequireProperty(so, field, path);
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

    private static bool SetObject(SerializedObject so, string field, Object value, string path)
    {
        SerializedProperty property = RequireProperty(so, field, path);
        if (property == null || property.objectReferenceValue == value)
        {
            return false;
        }

        property.objectReferenceValue = value;
        return true;
    }

    private static bool SetObjectArray(SerializedObject so, string field, Object[] values, string path)
    {
        SerializedProperty property = RequireProperty(so, field, path);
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

    private static SerializedProperty RequireProperty(SerializedObject so, string field, string path)
    {
        SerializedProperty property = so.FindProperty(field);
        if (property == null)
        {
            Warn($"{so.targetObject.GetType().Name}에 {field} 필드가 없어 건너뜁니다. ({path})");
        }

        return property;
    }

    private static GameBootstrap FindBootstrap()
    {
        Scene active = SceneManager.GetActiveScene();
        GameBootstrap bootstrap = FindInScene<GameBootstrap>(active);
        if (bootstrap != null)
        {
            return bootstrap;
        }

        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (scene.isLoaded && scene != active)
            {
                bootstrap = FindInScene<GameBootstrap>(scene);
                if (bootstrap != null)
                {
                    return bootstrap;
                }
            }
        }

        return null;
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
        Debug.LogWarning("[MineMineContent] " + message);
    }

    // ---- 승인 설계 v3 데이터 표 ----
    // 일반 5종: HP 3/4/5/7/10, 가치 1/2/4/8/15, 가중치 45/25/16/9/5에 광산별 배수를 곱했다.
    // 희귀 1종: HP 10, 가치 25, 가중치 0, 도감 XP 5, Luck +0.02 기준에 같은 배수를 곱했다.
    // 틴트는 기존 CC0 스프라이트에 곱해지는 0~255 RGB 값이다.

    private static ZoneDraft[] BuildZones()
    {
        return new[]
        {
            new ZoneDraft("MineZone_StoneMine", "stone_mine", "돌 광산", 0, Hex(0x1C212E),
                new[]
                {
                    Regular("OreData_Stone_Gravel", "stone_gravel", "자갈", "ore_silver.png", 204, 199, 189, 3, 1, 45f),
                    Regular("OreData_Stone_Pebble", "stone_pebble", "조약돌", "stone_01.png", 255, 242, 217, 4, 2, 25f),
                    Regular("OreData_Stone_Granite", "stone_granite", "화강암", "ore_silver.png", 242, 199, 204, 5, 4, 16f),
                    Regular("OreData_Stone_CopperShard", "stone_copper", "구리 조각", "ore_gold.png", 255, 153, 89, 7, 8, 9f),
                    Regular("OreData_Stone_IronOre", "stone_iron", "철 원석", "stone_01.png", 179, 184, 204, 10, 15, 5f),
                },
                Rare("OreData_Stone_QuartzCore", "stone_quartz_core", "거대 석영 핵", "ore_silver.png", 204, 250, 255, 10, 25,
                    "rare_stone_closeup.png")),
            new ZoneDraft("MineZone_CoalMine", "coal_mine", "석탄 탄광", 500, Hex(0x1E1B18),
                new[]
                {
                    Regular("OreData_Coal_ScorchedStone", "coal_scorched", "그을린 돌", "ore_coal.png", 217, 191, 166, 8, 3, 45f),
                    Regular("OreData_Coal_Lignite", "coal_lignite", "갈탄", "stone_01.png", 166, 122, 89, 10, 5, 25f),
                    Regular("OreData_Coal_Bituminous", "coal_bituminous", "석탄", "ore_coal.png", 140, 140, 148, 13, 10, 16f),
                    Regular("OreData_Coal_Graphite", "coal_graphite", "흑연", "ore_silver.png", 128, 133, 148, 18, 20, 9f),
                    Regular("OreData_Coal_Anthracite", "coal_anthracite", "무연탄", "ore_coal.png", 102, 107, 133, 25, 38, 5f),
                },
                Rare("OreData_Coal_SunDiamond", "coal_sun_diamond", "태양 다이아", "ore_gold.png", 255, 242, 153, 25, 63,
                    null)),
            new ZoneDraft("MineZone_IronSilverMine", "iron_silver_mine", "철·은 광산", 2500, Hex(0x1B222C),
                new[]
                {
                    Regular("OreData_IronSilver_Dolomite", "iron_dolomite", "백운암", "stone_01.png", 242, 230, 217, 18, 6, 45f),
                    Regular("OreData_IronSilver_IronOre", "iron_ore", "철광석", "stone_01.png", 230, 133, 107, 24, 12, 25f),
                    Regular("OreData_IronSilver_Nickel", "iron_nickel", "니켈", "ore_silver.png", 191, 224, 204, 30, 24, 16f),
                    Regular("OreData_IronSilver_SilverOre", "iron_silver_ore", "은광석", "ore_silver.png", 242, 247, 255, 42, 48, 9f),
                    Regular("OreData_IronSilver_MithrilShard", "iron_mithril", "미스릴 조각", "ore_mithril.png", 230, 242, 255, 60, 90, 5f),
                },
                Rare("OreData_IronSilver_MoonlightPlatinum", "iron_platinum", "월광 백금", "ore_silver.png", 179, 209, 255, 60, 150,
                    null)),
            new ZoneDraft("MineZone_CrystalMine", "crystal_mine", "수정 동굴", 12000, Hex(0x1E1930),
                new[]
                {
                    Regular("OreData_Crystal_ClearQuartz", "crystal_clear_quartz", "투명 석영", "ore_silver.png", 217, 250, 255, 45, 14, 45f),
                    Regular("OreData_Crystal_Amethyst", "crystal_amethyst", "자수정", "ore_mithril.png", 224, 153, 255, 60, 28, 25f),
                    Regular("OreData_Crystal_BlueJade", "crystal_blue_jade", "청옥", "ore_mithril.png", 140, 204, 255, 75, 56, 16f),
                    Regular("OreData_Crystal_Jade", "crystal_jade", "비취", "ore_adamantite.png", 179, 255, 209, 105, 112, 9f),
                    Regular("OreData_Crystal_Adamantite", "crystal_adamantite", "아다만타이트", "ore_adamantite.png", 217, 242, 255, 150, 210, 5f),
                },
                Rare("OreData_Crystal_NebulaCrystal", "crystal_nebula", "성운 크리스탈", "ore_mithril.png", 255, 166, 242, 150, 350,
                    "rare_crystal_closeup.png")),
            new ZoneDraft("MineZone_MagmaDepths", "magma_depths", "마그마 심층", 60000, Hex(0x2B1618),
                new[]
                {
                    Regular("OreData_Magma_Basalt", "magma_basalt", "현무암", "ore_coal.png", 179, 158, 158, 120, 35, 45f),
                    Regular("OreData_Magma_Sulfur", "magma_sulfur", "유황", "ore_gold.png", 255, 242, 102, 160, 70, 25f),
                    Regular("OreData_Magma_Hematite", "magma_hematite", "적철석", "stone_01.png", 255, 115, 89, 200, 140, 16f),
                    Regular("OreData_Magma_Obsidian", "magma_obsidian", "흑요석", "ore_mithril.png", 102, 82, 140, 280, 280, 9f),
                    Regular("OreData_Magma_RubyRough", "magma_ruby", "루비 원석", "ore_silver.png", 255, 77, 102, 400, 525, 5f),
                },
                Rare("OreData_Magma_FlameHeart", "magma_flame_heart", "화염의 심장", "ore_gold.png", 255, 128, 51, 400, 875,
                    null)),
            new ZoneDraft("MineZone_AncientRuins", "ancient_ruins", "고대 유적", 300000, Hex(0x132629),
                new[]
                {
                    Regular("OreData_Ancient_Sandstone", "ancient_sandstone", "사암", "stone_01.png", 255, 224, 158, 300, 90, 45f),
                    Regular("OreData_Ancient_BronzeFragment", "ancient_bronze", "청동 파편", "ore_gold.png", 204, 153, 97, 400, 180, 25f),
                    Regular("OreData_Ancient_GoldOre", "ancient_gold", "금광석", "ore_gold.png", 255, 230, 115, 500, 360, 16f),
                    Regular("OreData_Ancient_Orichalcum", "ancient_orichalcum", "오리할콘", "ore_mithril.png", 128, 242, 230, 700, 720, 9f),
                    Regular("OreData_Ancient_AetherCrystal", "ancient_aether", "에테르 결정", "ore_adamantite.png", 153, 242, 255, 1000, 1350, 5f),
                },
                Rare("OreData_Ancient_Core", "ancient_core", "고대 코어", "ore_gold.png", 255, 184, 89, 1000, 2250,
                    null)),
        };
    }

    private static OreDraft Regular(string assetName, string id, string displayName, string spriteFile,
        int tintR, int tintG, int tintB, int maxHp, int value, float spawnWeight)
    {
        return new OreDraft(assetName, id, displayName, spriteFile, Rgb(tintR, tintG, tintB), maxHp, value, spawnWeight,
            false, 3, MasteryStatType.None, 0f, null);
    }

    private static OreDraft Rare(string assetName, string id, string displayName, string spriteFile,
        int tintR, int tintG, int tintB, int maxHp, int value, string closeUpFile)
    {
        return new OreDraft(assetName, id, displayName, spriteFile, Rgb(tintR, tintG, tintB), maxHp, value, 0f,
            true, 5, MasteryStatType.Luck, 0.02f, closeUpFile);
    }

    private static Color Rgb(int r, int g, int b)
    {
        return new Color(r / 255f, g / 255f, b / 255f, 1f);
    }

    private static Color Hex(int rgb)
    {
        return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
    }

    private readonly struct ZoneDraft
    {
        public readonly string AssetName;
        public readonly string ZoneId;
        public readonly string ZoneName;
        public readonly int UnlockCost;
        public readonly Color Background;
        public readonly OreDraft[] RegularOres;
        public readonly OreDraft RareOre;

        public ZoneDraft(string assetName, string zoneId, string zoneName, int unlockCost, Color background,
            OreDraft[] regularOres, OreDraft rareOre)
        {
            AssetName = assetName;
            ZoneId = zoneId;
            ZoneName = zoneName;
            UnlockCost = unlockCost;
            Background = background;
            RegularOres = regularOres;
            RareOre = rareOre;
        }
    }

    private readonly struct OreDraft
    {
        public readonly string AssetName;
        public readonly string Id;
        public readonly string DisplayName;
        public readonly string SpriteFile;
        public readonly Color Tint;
        public readonly int MaxHp;
        public readonly int Value;
        public readonly float SpawnWeight;
        public readonly bool IsRareEvent;
        public readonly int MasteryXpPerLevel;
        public readonly MasteryStatType StatType;
        public readonly float MasteryBonusPerLevel;
        public readonly string CloseUpFile;

        public OreDraft(string assetName, string id, string displayName, string spriteFile, Color tint, int maxHp,
            int value, float spawnWeight, bool isRareEvent, int masteryXpPerLevel, MasteryStatType statType,
            float masteryBonusPerLevel, string closeUpFile)
        {
            AssetName = assetName;
            Id = id;
            DisplayName = displayName;
            SpriteFile = spriteFile;
            Tint = tint;
            MaxHp = maxHp;
            Value = value;
            SpawnWeight = spawnWeight;
            IsRareEvent = isRareEvent;
            MasteryXpPerLevel = masteryXpPerLevel;
            StatType = statType;
            MasteryBonusPerLevel = masteryBonusPerLevel;
            CloseUpFile = closeUpFile;
        }
    }
}
