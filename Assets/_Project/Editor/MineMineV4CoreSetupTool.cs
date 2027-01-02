using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// MineMine v4 코어(원석 직결 경제 · 곡괭이 Lv 1~30 · 드론 8종 · 순차 광산 해금) 1클릭 설정 툴.
/// - PickaxeData.asset 생성/갱신 + GameBootstrap._pickaxeData 연결
/// - 드론 8종 FacilityUpgradeSO 생성/갱신(기존 Facility_drone.asset은 "드론 공격력"으로 재사용)
/// - GameBootstrap._facilities / HubView._droneFacility / HubView._labFacilities 연결
/// - 광산 5곳 _unlockOreCost, 시설 _baseOreCost·_oreCostZoneId 재확인
/// .meta 파일은 직접 건드리지 않는다(Unity 에디터가 생성·관리). 파일 삭제·기존 에셋 이름 변경도 하지 않는다.
/// </summary>
public static class MineMineV4CoreSetupTool
{
    private const string Title = "MineMine Setup v4 Core";
    private const string RootFolder = "Assets/_Project";
    private const string FacilitiesFolder = RootFolder + "/ScriptableObjects/Facilities";
    private const string ConfigFolder = RootFolder + "/ScriptableObjects/Config";
    private const string ZonesFolder = RootFolder + "/ScriptableObjects/Zones";
    private const string PickaxeSpriteFolder = RootFolder + "/Art/Sprites/Pickaxes";
    private const string PickaxeAssetPath = ConfigFolder + "/PickaxeData.asset";

    private static readonly string[] TierZoneIds =
    {
        "stone_mine", "coal_mine", "iron_silver_mine", "crystal_mine", "magma_depths", "ancient_ruins"
    };

    private static readonly string[] TierNames =
    {
        "나무·돌", "석탄", "철·은", "수정", "마그마", "고대 유적"
    };

    // PickaxeDataSO 기본 표와 같은 값(Python 시뮬레이션 검증표). 이미 에셋에 값이 있어도 같은 값으로 맞춘다.
    private static readonly int[] DamageByLevel =
    {
        1, 2, 2, 2, 3,
        4, 5, 5, 5, 8,
        12, 15, 15, 15, 19,
        30, 36, 36, 36, 45,
        70, 80, 80, 80, 94,
        146, 166, 166, 166, 194
    };

    private static readonly float[] AttacksPerSecondByLevel =
    {
        2.0f, 2.0f, 2.35f, 2.35f, 2.65f,
        3.05f, 3.05f, 3.4f, 3.4f, 3.7f,
        4.1f, 4.1f, 4.55f, 4.55f, 4.85f,
        5.25f, 5.25f, 5.7f, 5.7f, 6.0f,
        6.4f, 6.4f, 6.85f, 6.85f, 7.15f,
        7.55f, 7.55f, 8.0f, 8.0f, 8.3f
    };

    private static readonly float[] RangeByLevel =
    {
        1.15f, 1.15f, 1.15f, 1.29f, 1.41f,
        1.66f, 1.66f, 1.66f, 1.8f, 1.92f,
        2.17f, 2.17f, 2.17f, 2.35f, 2.47f,
        2.72f, 2.72f, 2.72f, 2.9f, 3.02f,
        3.27f, 3.27f, 3.27f, 3.45f, 3.57f,
        3.82f, 3.82f, 3.82f, 4.0f, 4.12f
    };

    private static readonly int[] CostPattern =
    {
        2, 0, 0, 0, 0,
        4, 2, 0, 0, 0,
        3, 3, 1, 0, 0,
        3, 3, 2, 1, 0,
        5, 4, 3, 1, 1
    };

    private static readonly float[] TierCostMultipliers = { 1f, 1.35f, 1.8f, 2.4f, 3.2f, 4.2f };

    private static int _created;
    private static int _updated;
    private static int _kept;
    private static int _warnings;

    [MenuItem("MineMine/Setup v4 Core (Ore Economy · Pickaxe 30 · Drone 8)")]
    public static void SetupV4Core()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog(Title, "Play 모드를 끝낸 뒤 다시 실행하세요.", "OK");
            return;
        }

        _created = _updated = _kept = _warnings = 0;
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

        EnsureFolder(ConfigFolder);
        EnsureFolder(FacilitiesFolder);

        var bootSo = new SerializedObject(bootstrap);
        HubView hub = bootSo.FindProperty("_hubView")?.objectReferenceValue as HubView;

        // 1) PickaxeData.asset
        PickaxeDataSO pickaxe = EnsurePickaxeData();

        // 2) 기존 연구소 시설 4종 비용 재확인
        var existingLabPaths = new[]
        {
            FacilitiesFolder + "/Facility_luck.asset",
            FacilitiesFolder + "/Facility_value_multiplier.asset",
            FacilitiesFolder + "/Facility_run_duration.asset",
            FacilitiesFolder + "/Facility_spawn_expansion.asset",
        };
        UpdateExistingLabFacilities();

        // 3) 드론 8종 시설 에셋(기존 Facility_drone.asset 포함)
        FacilityDraft[] droneDrafts = BuildDroneFacilities();
        var droneAssets = new FacilityUpgradeSO[droneDrafts.Length];
        for (int i = 0; i < droneDrafts.Length; i++)
        {
            droneAssets[i] = EnsureDroneFacility(droneDrafts[i]);
        }

        // 4) 광산 해금 원석 비용 재확인
        UpdateZoneUnlockCosts();

        // 5) GameBootstrap 연결
        Changed(bootSo, "_pickaxeData", pickaxe);
        var facilities = new List<FacilityUpgradeSO>();
        var labFacilities = new List<FacilityUpgradeSO>();
        CollectExisting(labFacilities, existingLabPaths);
        var existingBootFacilities = ReadFacilityArray(bootSo, "_facilities");
        if (existingBootFacilities != null)
        {
            for (int i = 0; i < existingBootFacilities.Length; i++)
            {
                FacilityUpgradeSO facility = existingBootFacilities[i];
                if (facility != null && !facilities.Contains(facility))
                {
                    facilities.Add(facility);
                }
            }
        }

        for (int i = 0; i < droneAssets.Length; i++)
        {
            FacilityUpgradeSO drone = droneAssets[i];
            if (drone == null)
            {
                continue;
            }

            if (!facilities.Contains(drone))
            {
                facilities.Add(drone);
            }

            // 첫 번째(드론 공격력 = 기존 Facility_drone)는 HubView._droneFacility 슬롯이 따로 있다.
            if (i > 0 && !labFacilities.Contains(drone))
            {
                labFacilities.Add(drone);
            }
        }

        SetObjectArray(bootSo, "_facilities", facilities.ToArray(), "GameBootstrap._facilities");
        bootSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(bootstrap);

        if (hub != null)
        {
            var hubSo = new SerializedObject(hub);
            Changed(hubSo, "_droneFacility", droneAssets[0]);
            SetObjectArray(hubSo, "_labFacilities", labFacilities.ToArray(), "HubView._labFacilities");
            hubSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(hub);
        }
        else
        {
            Warn("HubView를 찾지 못해 허브 연구소 카드 연결을 건너뜁니다.");
        }

        AssetDatabase.SaveAssets();
        Scene scene = bootstrap.gameObject.scene;
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
        {
            Warn("에셋은 갱신했지만 Game 씬을 저장하지 못했습니다. 씬을 직접 저장하세요.");
        }

        EditorUtility.DisplayDialog(Title,
            $"에셋 생성 {_created} / 갱신 {_updated} / 유지 {_kept}\n" +
            $"곡괭이 데이터 1 · 드론 시설 8 · 시설 연결 {facilities.Count}개" +
            (_warnings > 0 ? $"\n경고 {_warnings}건 (Console 확인)" : ""), "OK");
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
        changed |= SetIntArray(so, "_damageByLevel", DamageByLevel, PickaxeAssetPath);
        changed |= SetFloatArray(so, "_attacksPerSecondByLevel", AttacksPerSecondByLevel, PickaxeAssetPath);
        changed |= SetFloatArray(so, "_rangeByLevel", RangeByLevel, PickaxeAssetPath);
        changed |= SetIntArray(so, "_costPattern", CostPattern, PickaxeAssetPath);
        changed |= SetFloatArray(so, "_tierCostMultipliers", TierCostMultipliers, PickaxeAssetPath);

        Sprite[] sprites = LoadPickaxeSprites();
        if (sprites != null)
        {
            changed |= SetObjectArray(so, "_levelSprites", sprites, PickaxeAssetPath);
        }

        if (changed)
        {
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pickaxe);
        }

        CountAsset(created, changed);
        return pickaxe;
    }

    // PR42에서 곡괭이 30장이 Art/Sprites/Pickaxes에 들어오면 파일명 순(pickaxe_01..30)으로 30칸에 연결한다.
    private static Sprite[] LoadPickaxeSprites()
    {
        if (!AssetDatabase.IsValidFolder(PickaxeSpriteFolder))
        {
            Warn($"곡괭이 스프라이트 폴더({PickaxeSpriteFolder})가 없어 레벨별 외형은 비워 둡니다. 아트 반영 후 이 툴을 다시 실행하세요.");
            return null;
        }

        string[] guids = AssetDatabase.FindAssets("t:Sprite", new[] { PickaxeSpriteFolder });
        var sprites = new List<(string Name, Sprite Sprite)>();
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string fileName = Path.GetFileNameWithoutExtension(path);
            if (!fileName.StartsWith("pickaxe_", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite != null)
            {
                sprites.Add((fileName, sprite));
            }
        }

        if (sprites.Count == 0)
        {
            Warn($"곡괭이 스프라이트(pickaxe_*)를 찾지 못해 레벨별 외형은 비워 둡니다. ({PickaxeSpriteFolder})");
            return null;
        }

        sprites.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
        var result = new Sprite[PickaxeDataSO.MaxLevel];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = i < sprites.Count ? sprites[i].Sprite : null;
        }

        if (sprites.Count < PickaxeDataSO.MaxLevel)
        {
            Warn($"곡괭이 스프라이트가 {sprites.Count}장뿐입니다(30장 필요). 찾은 순서대로 채웠습니다.");
        }

        return result;
    }

    private static void UpdateExistingLabFacilities()
    {
        var drafts = new[]
        {
            new CostOnlyDraft("Facility_luck", "stone_mine", 1.4f, "행운 증폭",
                new[] { new OreCostDraft("stone_pebble", 3), new OreCostDraft("stone_copper", 1) }),
            new CostOnlyDraft("Facility_value_multiplier", "coal_mine", 1.4f, "원석 추가 획득",
                new[] { new OreCostDraft("coal_scorched", 4), new OreCostDraft("coal_lignite", 2) }),
            new CostOnlyDraft("Facility_run_duration", "stone_mine", 1.45f, "런 시간 연장",
                new[] { new OreCostDraft("stone_pebble", 4), new OreCostDraft("stone_granite", 2) }),
            new CostOnlyDraft("Facility_spawn_expansion", "coal_mine", 1.38f, "스폰량 확장",
                new[] { new OreCostDraft("coal_scorched", 3), new OreCostDraft("coal_lignite", 2), new OreCostDraft("coal_bituminous", 1) }),
        };

        foreach (CostOnlyDraft draft in drafts)
        {
            string path = $"{FacilitiesFolder}/{draft.AssetName}.asset";
            FacilityUpgradeSO asset = AssetDatabase.LoadAssetAtPath<FacilityUpgradeSO>(path);
            if (asset == null)
            {
                Warn($"기존 연구소 시설 에셋을 찾지 못했습니다: {path}");
                continue;
            }

            var so = new SerializedObject(asset);
            bool changed = false;
            changed |= SetString(so, "_displayName", draft.DisplayName, path);
            changed |= SetFloat(so, "_costGrowth", draft.CostGrowth, path);
            changed |= SetString(so, "_oreCostZoneId", draft.ZoneId, path);
            changed |= SetOreCostArray(so, "_baseOreCost", draft.BaseOreCost, path);
            if (changed)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
            }

            CountAsset(false, changed);
        }
    }

    private static FacilityUpgradeSO EnsureDroneFacility(FacilityDraft draft)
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

    private static FacilityDraft[] BuildDroneFacilities()
    {
        return new[]
        {
            new FacilityDraft("Facility_drone", "drone_damage", "드론 공격력", FacilityEffectType.DroneDamage, 20, 1.25f,
                1f, 0f, 1, 1.5f, 0.8f, "stone_mine",
                new[] { new OreCostDraft("stone_gravel", 4), new OreCostDraft("stone_pebble", 2) }),
            new FacilityDraft("Facility_drone_attack_speed", "drone_attack_speed", "드론 공격 속도", FacilityEffectType.DroneAttackSpeed, 10, 1.28f,
                0.08f, 0f, 1, 1.5f, 0.8f, "stone_mine",
                new[] { new OreCostDraft("stone_gravel", 4), new OreCostDraft("stone_pebble", 3) }),
            new FacilityDraft("Facility_drone_move_speed", "drone_move_speed", "드론 이동 속도", FacilityEffectType.DroneMoveSpeed, 10, 1.25f,
                0.2f, 0f, 1, 1.5f, 0.8f, "stone_mine",
                new[] { new OreCostDraft("stone_gravel", 4), new OreCostDraft("stone_granite", 1) }),
            new FacilityDraft("Facility_drone_count", "drone_count", "드론 개수", FacilityEffectType.DroneCount, 5, 1.5f,
                0f, 0f, 1, 1.5f, 0.8f, "stone_mine",
                new[] { new OreCostDraft("stone_gravel", 6), new OreCostDraft("stone_pebble", 4), new OreCostDraft("stone_granite", 2) }),
            new FacilityDraft("Facility_drone_radius", "drone_radius", "드론 타격 범위", FacilityEffectType.DroneRadius, 10, 1.25f,
                0.08f, 0f, 1, 1.5f, 0.8f, "coal_mine",
                new[] { new OreCostDraft("coal_scorched", 4), new OreCostDraft("coal_lignite", 2) }),
            new FacilityDraft("Facility_drone_luck_crit", "drone_luck_crit", "드론 행운·치명타", FacilityEffectType.DroneLuckCrit, 5, 1.45f,
                0.05f, 0.04f, 1, 1.5f, 0.8f, "iron_silver_mine",
                new[] { new OreCostDraft("iron_dolomite", 4), new OreCostDraft("iron_ore", 3) }),
            new FacilityDraft("Facility_drone_smart_target", "drone_smart_target", "스마트 타겟팅", FacilityEffectType.DroneSmartTarget, 1, 1f,
                0f, 0f, 1, 1.5f, 0.8f, "iron_silver_mine",
                new[] { new OreCostDraft("iron_dolomite", 6), new OreCostDraft("iron_ore", 4), new OreCostDraft("iron_nickel", 2) }),
            new FacilityDraft("Facility_drone_overclock", "drone_overclock", "오버클럭", FacilityEffectType.DroneOverclock, 5, 1.5f,
                0.03f, 0f, 1, 1.5f, 0.8f, "crystal_mine",
                new[] { new OreCostDraft("crystal_clear_quartz", 4), new OreCostDraft("crystal_amethyst", 2) }),
        };
    }

    private static void UpdateZoneUnlockCosts()
    {
        var drafts = new[]
        {
            new ZoneCostDraft("MineZone_CoalMine", new[]
            {
                new OreCostDraft("stone_gravel", 12), new OreCostDraft("stone_pebble", 8), new OreCostDraft("stone_granite", 5),
                new OreCostDraft("stone_copper", 3), new OreCostDraft("stone_iron", 1)
            }),
            new ZoneCostDraft("MineZone_IronSilverMine", new[]
            {
                new OreCostDraft("coal_scorched", 12), new OreCostDraft("coal_lignite", 8), new OreCostDraft("coal_bituminous", 5),
                new OreCostDraft("coal_graphite", 3), new OreCostDraft("coal_anthracite", 2)
            }),
            new ZoneCostDraft("MineZone_CrystalMine", new[]
            {
                new OreCostDraft("iron_dolomite", 14), new OreCostDraft("iron_ore", 10), new OreCostDraft("iron_nickel", 6),
                new OreCostDraft("iron_silver_ore", 4), new OreCostDraft("iron_mithril", 2)
            }),
            new ZoneCostDraft("MineZone_MagmaDepths", new[]
            {
                new OreCostDraft("crystal_clear_quartz", 16), new OreCostDraft("crystal_amethyst", 12), new OreCostDraft("crystal_blue_jade", 8),
                new OreCostDraft("crystal_jade", 5), new OreCostDraft("crystal_adamantite", 3)
            }),
            new ZoneCostDraft("MineZone_AncientRuins", new[]
            {
                new OreCostDraft("magma_basalt", 20), new OreCostDraft("magma_sulfur", 14), new OreCostDraft("magma_hematite", 10),
                new OreCostDraft("magma_obsidian", 6), new OreCostDraft("magma_ruby", 4)
            }),
        };

        foreach (ZoneCostDraft draft in drafts)
        {
            string path = $"{ZonesFolder}/{draft.AssetName}.asset";
            MineZoneSO zone = AssetDatabase.LoadAssetAtPath<MineZoneSO>(path);
            if (zone == null)
            {
                Warn($"광산 에셋을 찾지 못했습니다: {path}");
                continue;
            }

            var so = new SerializedObject(zone);
            bool changed = SetOreCostArray(so, "_unlockOreCost", draft.Cost, path);
            if (changed)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(zone);
            }

            CountAsset(false, changed);
        }
    }

    private static FacilityUpgradeSO[] ReadFacilityArray(SerializedObject so, string field)
    {
        SerializedProperty property = so.FindProperty(field);
        if (property == null || !property.isArray)
        {
            return null;
        }

        var result = new FacilityUpgradeSO[property.arraySize];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = property.GetArrayElementAtIndex(i).objectReferenceValue as FacilityUpgradeSO;
        }

        return result;
    }

    private static void CollectExisting(List<FacilityUpgradeSO> target, string[] paths)
    {
        foreach (string path in paths)
        {
            FacilityUpgradeSO asset = AssetDatabase.LoadAssetAtPath<FacilityUpgradeSO>(path);
            if (asset != null && !target.Contains(asset))
            {
                target.Add(asset);
            }
        }
    }

    private static bool Changed(SerializedObject so, string field, Object value)
    {
        SerializedProperty property = so.FindProperty(field);
        if (property == null)
        {
            Warn($"{so.targetObject.GetType().Name}에 {field} 필드가 없습니다.");
            return false;
        }

        if (property.objectReferenceValue == value)
        {
            return false;
        }

        property.objectReferenceValue = value;
        return true;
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
        if (property == null || Mathf.Approximately(property.floatValue, value))
        {
            return false;
        }

        property.floatValue = value;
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

    private static bool SetStringArray(SerializedObject so, string field, string[] values, string path)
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

    private static bool SetIntArray(SerializedObject so, string field, int[] values, string path)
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

    private static bool SetFloatArray(SerializedObject so, string field, float[] values, string path)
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
                if (!Mathf.Approximately(property.GetArrayElementAtIndex(i).floatValue, values[i]))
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

    private static bool SetOreCostArray(SerializedObject so, string field, OreCostDraft[] values, string path)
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
                SerializedProperty element = property.GetArrayElementAtIndex(i);
                SerializedProperty oreId = element.FindPropertyRelative("OreId");
                SerializedProperty amount = element.FindPropertyRelative("Amount");
                if (oreId == null || amount == null ||
                    oreId.stringValue != values[i].OreId || amount.intValue != values[i].Amount)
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
            SerializedProperty element = property.GetArrayElementAtIndex(i);
            element.FindPropertyRelative("OreId").stringValue = values[i].OreId;
            element.FindPropertyRelative("Amount").intValue = values[i].Amount;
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
        Debug.LogWarning("[MineMineV4Core] " + message);
    }

    private readonly struct OreCostDraft
    {
        public readonly string OreId;
        public readonly int Amount;

        public OreCostDraft(string oreId, int amount)
        {
            OreId = oreId;
            Amount = amount;
        }
    }

    private readonly struct FacilityDraft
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
        public readonly OreCostDraft[] BaseOreCost;

        public FacilityDraft(string assetName, string id, string displayName, FacilityEffectType effectType, int maxLevel,
            float costGrowth, float valuePerLevel, float bonusDropChancePerLevel, int droneBaseDamage, float droneBaseSpeed,
            float droneBaseRadius, string zoneId, OreCostDraft[] baseOreCost)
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

    private readonly struct CostOnlyDraft
    {
        public readonly string AssetName;
        public readonly string ZoneId;
        public readonly float CostGrowth;
        public readonly string DisplayName;
        public readonly OreCostDraft[] BaseOreCost;

        public CostOnlyDraft(string assetName, string zoneId, float costGrowth, string displayName, OreCostDraft[] baseOreCost)
        {
            AssetName = assetName;
            ZoneId = zoneId;
            CostGrowth = costGrowth;
            DisplayName = displayName;
            BaseOreCost = baseOreCost;
        }
    }

    private readonly struct ZoneCostDraft
    {
        public readonly string AssetName;
        public readonly OreCostDraft[] Cost;

        public ZoneCostDraft(string assetName, OreCostDraft[] cost)
        {
            AssetName = assetName;
            Cost = cost;
        }
    }
}
