using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public sealed class JsonSaveService
{
    public string FilePath { get; }

    public JsonSaveService(string fileName = "minemine_save.json")
    {
        FilePath = Path.Combine(Application.persistentDataPath, fileName);
    }

    public SaveData Load()
    {
        try
        {
            string json = File.ReadAllText(FilePath);
            // 누락된 설정은 기본값을 유지하되 버전이 빠진 파일은 정상 저장으로 간주하지 않는다.
            var data = new SaveData { version = 0 };
            JsonUtility.FromJsonOverwrite(json, data);
            if (data.version <= 0 || data.version > SaveData.CurrentVersion)
            {
                Debug.LogWarning($"저장 버전({data.version})을 지원하지 않아 기본값으로 시작합니다.");
                return new SaveData();
            }

            Sanitize(data);
            return data;
        }
        catch (FileNotFoundException)
        {
            return new SaveData();
        }
        catch (DirectoryNotFoundException)
        {
            return new SaveData();
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"저장 파일을 읽지 못해 기본값으로 시작합니다. {exception.Message}");
            return new SaveData();
        }
    }

    public void Save(SaveData data)
    {
        try
        {
            string json = JsonUtility.ToJson(data, true);
            File.WriteAllText(FilePath, json);
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"저장 파일을 쓰지 못했습니다. {exception.Message}");
        }
    }

    private static void Sanitize(SaveData data)
    {
        int loadedVersion = data.version;
        data.playerLevel = Mathf.Max(1, data.playerLevel);
        data.gold = Mathf.Max(0, data.gold);
        data.playerXp = Mathf.Max(0, data.playerXp);
        data.skillPoints = Mathf.Max(0, data.skillPoints);
        data.droneLevel = Mathf.Max(0, data.droneLevel);
        // 볼륨 슬라이더 범위(0~1)를 벗어난 값이 저장 파일에 있어도 안전하게 보정한다.
        data.sfxVolume = Mathf.Clamp01(data.sfxVolume);
        data.bgmVolume = Mathf.Clamp01(data.bgmVolume);

        data.oreCounts = SanitizeOres(data.oreCounts);
        data.oreInventory = SanitizeOres(data.oreInventory);

        data.skillLevels = SanitizeLevels(data.skillLevels);
        data.facilityLevels = SanitizeLevels(data.facilityLevels);
        data.oreMasteryLevels = SanitizeLevels(data.oreMasteryLevels);
        data.unlockedZoneIds ??= new List<string>();

        if (loadedVersion < 2)
        {
            MigrateToV2(data);
        }

        if (loadedVersion < 3)
        {
            MigrateToV3(data);
        }

        data.pickaxeStage = Mathf.Clamp(data.pickaxeStage, 0, PickaxeDataSO.StageCount - 1);
        data.pickaxeSubLevel = Mathf.Clamp(data.pickaxeSubLevel < 1 ? 1 : data.pickaxeSubLevel, 1,
            PickaxeDataSO.GetMaxSubLevelForStage(data.pickaxeStage));
        data.pickaxeLevel = data.pickaxeStage + 1;

        data.version = SaveData.CurrentVersion;
    }

    // v2(곡괭이 Lv 1~30) → v3(30단계 × 서브레벨) 1회 마이그레이션.
    // 기존 레벨은 같은 순서의 단계(StageIndex = level - 1)의 Lv 1로 옮겨 외형·티어 위치를 그대로 보존한다.
    // 예: v2 Lv 8 → 8단계 곡괭이 Lv 1. (최대 Lv 30 → 30단계 곡괭이 Lv 1, 이후 서브레벨로 계속 성장)
    private static void MigrateToV3(SaveData data)
    {
        int legacyLevel = Mathf.Clamp(data.pickaxeLevel < 1 ? 1 : data.pickaxeLevel, 1, PickaxeDataSO.StageCount);
        data.pickaxeStage = legacyLevel - 1;
        data.pickaxeSubLevel = 1;
        data.pickaxeLevel = legacyLevel;
    }

    // v1(골드 경제) → v2(원석 직결 경제) 1회 마이그레이션.
    // - 보유 원석이 없던 저장은 누적 수집 수를 그대로 보유 원석의 출발점으로 삼는다(이미 캔 원석을 잃지 않게).
    // - 골드는 더 이상 쓰지 않으므로 0으로 정리한다(필드 자체는 JSON 호환용으로 남긴다).
    // - 단일 드론 레벨(droneLevel)은 공격력 강화 레벨로 옮기고, 드론을 갖고 있던 저장은 드론 수 1을 보장한다.
    private static void MigrateToV2(SaveData data)
    {
        for (int i = 0; i < data.oreCounts.Count; i++)
        {
            OreCountEntry collected = data.oreCounts[i];
            if (string.IsNullOrEmpty(collected.oreId) || collected.count <= 0)
            {
                continue;
            }

            int index = FindOreIndex(data.oreInventory, collected.oreId);
            if (index < 0)
            {
                data.oreInventory.Add(new OreCountEntry { oreId = collected.oreId, count = collected.count });
            }
            else if (data.oreInventory[index].count < collected.count)
            {
                OreCountEntry entry = data.oreInventory[index];
                entry.count = collected.count;
                data.oreInventory[index] = entry;
            }
        }

        if (data.droneLevel > 0)
        {
            if (FindLevelIndex(data.facilityLevels, "drone_damage") < 0)
            {
                data.facilityLevels.Add(new LevelEntry { id = "drone_damage", level = data.droneLevel });
            }

            if (FindLevelIndex(data.facilityLevels, "drone_count") < 0)
            {
                data.facilityLevels.Add(new LevelEntry { id = "drone_count", level = 1 });
            }
        }

        data.droneLevel = 0;
        data.gold = 0;
    }

    private static List<OreCountEntry> SanitizeOres(List<OreCountEntry> ores)
    {
        ores ??= new List<OreCountEntry>();
        for (int i = 0; i < ores.Count; i++)
        {
            OreCountEntry entry = ores[i];
            entry.count = Mathf.Max(0, entry.count);
            ores[i] = entry;
        }

        return ores;
    }

    private static List<LevelEntry> SanitizeLevels(List<LevelEntry> levels)
    {
        levels ??= new List<LevelEntry>();
        for (int i = 0; i < levels.Count; i++)
        {
            LevelEntry entry = levels[i];
            entry.level = Mathf.Max(0, entry.level);
            levels[i] = entry;
        }

        return levels;
    }

    private static int FindOreIndex(List<OreCountEntry> ores, string oreId)
    {
        for (int i = 0; i < ores.Count; i++)
        {
            if (ores[i].oreId == oreId)
            {
                return i;
            }
        }

        return -1;
    }

    private static int FindLevelIndex(List<LevelEntry> levels, string id)
    {
        for (int i = 0; i < levels.Count; i++)
        {
            if (levels[i].id == id)
            {
                return i;
            }
        }

        return -1;
    }
}
