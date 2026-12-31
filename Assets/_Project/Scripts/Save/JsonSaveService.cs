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
        data.playerLevel = Mathf.Max(1, data.playerLevel);
        data.gold = Mathf.Max(0, data.gold);
        data.playerXp = Mathf.Max(0, data.playerXp);
        data.skillPoints = Mathf.Max(0, data.skillPoints);
        data.droneLevel = Mathf.Max(0, data.droneLevel);
        // 볼륨 슬라이더 범위(0~1)를 벗어난 값이 저장 파일에 있어도 안전하게 보정한다.
        data.sfxVolume = Mathf.Clamp01(data.sfxVolume);
        data.bgmVolume = Mathf.Clamp01(data.bgmVolume);

        data.oreCounts ??= new List<OreCountEntry>();
        for (int i = 0; i < data.oreCounts.Count; i++)
        {
            OreCountEntry entry = data.oreCounts[i];
            entry.count = Mathf.Max(0, entry.count);
            data.oreCounts[i] = entry;
        }

        data.skillLevels = SanitizeLevels(data.skillLevels);
        data.facilityLevels = SanitizeLevels(data.facilityLevels);
        data.oreMasteryLevels = SanitizeLevels(data.oreMasteryLevels);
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
}
