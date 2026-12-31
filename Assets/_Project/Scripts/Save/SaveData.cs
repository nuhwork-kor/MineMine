using System;
using System.Collections.Generic;

// JsonUtility가 직렬화할 수 있도록 ID별 값은 구조체 리스트로 보관한다.
[Serializable]
public sealed class SaveData
{
    public const int CurrentVersion = 1;
    public const float DefaultSfxVolume = 1f;
    public const float DefaultBgmVolume = 0.7f;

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
    // MM-17 설정. 아래 필드도 기존 저장 파일에 키가 없으면 필드 초기화 기본값이 그대로 유지된다.
    public float sfxVolume = DefaultSfxVolume;
    public float bgmVolume = DefaultBgmVolume;
    public bool isScreenShakeEnabled = true;
    public bool isHapticsEnabled = true;

    // 서비스들이 들고 있는 이 객체 참조를 유지한 채 기본값으로 되돌린다(세이브 초기화).
    public void ResetToDefaults()
    {
        version = CurrentVersion;
        gold = 0;
        oreCounts ??= new List<OreCountEntry>();
        oreCounts.Clear();
        playerLevel = 1;
        playerXp = 0;
        skillPoints = 0;
        skillLevels ??= new List<LevelEntry>();
        skillLevels.Clear();
        droneLevel = 0;
        facilityLevels ??= new List<LevelEntry>();
        facilityLevels.Clear();
        oreMasteryLevels ??= new List<LevelEntry>();
        oreMasteryLevels.Clear();
        selectedZoneId = "";
        unlockedZoneIds ??= new List<string>();
        unlockedZoneIds.Clear();
        isTouchOffsetEnabled = true;
        isSoundEnabled = true;
        sfxVolume = DefaultSfxVolume;
        bgmVolume = DefaultBgmVolume;
        isScreenShakeEnabled = true;
        isHapticsEnabled = true;
    }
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
