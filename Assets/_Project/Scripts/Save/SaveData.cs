using System;
using System.Collections.Generic;

// JsonUtility가 직렬화할 수 있도록 ID별 값은 구조체 리스트로 보관한다.
[Serializable]
public sealed class SaveData
{
    // v2: 골드 폐지 → oreInventory(보유 원석) · pickaxeLevel(곡괭이 Lv 1~30) 추가.
    // v3(v4.1): 곡괭이 30단계 + 서브레벨 구조 → pickaxeStage(0~29) · pickaxeSubLevel(1~10) 추가, v2 pickaxeLevel은 자동 이관.
    public const int CurrentVersion = 3;
    public const float DefaultSfxVolume = 1f;
    public const float DefaultBgmVolume = 0.7f;

    public int version = CurrentVersion;
    // 기존 저장 파일과의 JSON 파싱 호환용. v4부터 골드는 적립·소비하지 않는다(JsonSaveService가 마이그레이션).
    public int gold;
    // 도감 누적 수집 수(마스터리 경험치).
    public List<OreCountEntry> oreCounts = new();
    // 보유 원석(강화·진화·광산 해금에 실제로 쓰이는 재고).
    public List<OreCountEntry> oreInventory = new();
    // v2 이하 저장 파일 호환용(값 이관은 JsonSaveService.MigrateToV3). v3부터 pickaxeStage/pickaxeSubLevel을 쓴다.
    public int pickaxeLevel = 1;
    // v4.1: 0~29 단계 인덱스(1~30단계 곡괭이)와 단계 안 서브레벨(1..MaxSubLevel).
    public int pickaxeStage;
    public int pickaxeSubLevel = 1;
    public int playerLevel = 1;
    public int playerXp;
    public int skillPoints;
    public List<LevelEntry> skillLevels = new();
    // v3 이하 드론 단일 강화 레벨. 마이그레이션 후에는 쓰지 않는다(파싱 호환용 유지).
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
        oreInventory ??= new List<OreCountEntry>();
        oreInventory.Clear();
        pickaxeLevel = 1;
        pickaxeStage = 0;
        pickaxeSubLevel = 1;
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
