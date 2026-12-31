using System;
using System.Collections.Generic;

// JsonUtility가 직렬화할 수 있도록 ID별 값은 구조체 리스트로 보관한다.
[Serializable]
public sealed class SaveData
{
    public const int CurrentVersion = 1;

    public int version = CurrentVersion;
    public int gold;
    public List<OreCountEntry> oreCounts = new();
    public int playerLevel = 1;
    public int playerXp;
    public int skillPoints;
    public List<LevelEntry> skillLevels = new();
    public int droneLevel;
    public List<LevelEntry> facilityLevels = new();
    public List<LevelEntry> oreMasteryLevels = new();
    public string selectedZoneId = "";
    public List<string> unlockedZoneIds = new();
    public bool isTouchOffsetEnabled = true;
    // 기존 저장 파일에는 이 키가 없으므로 기본값 true로 사운드를 켜 둔 상태를 유지한다.
    public bool isSoundEnabled = true;
}

[Serializable]
public struct OreCountEntry
{
    public string oreId;
    public int count;
}

[Serializable]
public struct LevelEntry
{
    public string id;
    public int level;
}
