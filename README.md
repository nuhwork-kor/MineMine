# MineMine

> 좁은 광산의 광석 4개에서 시작해, 허브 업그레이드로 판을 키워 가며 원형 스윕으로 쓸어 담는 **2D 대량 오브젝트 인크리멘털 채굴 게임**
> 신입 Unity 클라이언트 개발자 포트폴리오 · 1인 개발 · 4주 (2026-12-30 ~ 2027-01-30)

| 항목 | 내용 |
| --- | --- |
| 장르 | 대량 오브젝트 인크리멘털 채굴 (Mass-Object Incremental Mining) |
| 플랫폼 · 화면 | Mobile (Android 우선, iOS 확장 고려) · **Landscape** (`LandscapeRight`, 기본 1920×1080) · 픽셀 아트 |
| 엔진 · 렌더 | Unity 6.3 LTS (`6000.3.18f1`) · URP `17.3.0` (2D Renderer) |
| 언어 | C# |
| 입력 | New Input System `1.19.0` 전용 (`activeInputHandler: 1`, `Pointer.current`) |
| 구조 | ScriptableObject 데이터 + 이벤트 기반 MVP + Bootstrap 참조 주입 (전역 싱글톤 없음) |
| 핵심 구현 | `ObjectPool<T>` 풀링 · `OreSpatialGrid` 공간 분할 · 중앙 `Update` 시뮬레이션 · JSON 저장 |
| 인원 | 1인 개발 |
| 현재 상태 | 기능 코드 Week 1~4 구현 완료(MM-01~MM-13 머지) · **Profiler 실측 수치 `[측정 전]`** · 실행 빌드/시연 영상 없음 |

---

## 핵심 게임플레이 루프

```text
10초 런 (원형 스윕 채굴 → 광석 파괴 → 즉시 가방 적립 + 풀링 비행 연출)
  → 한 판 고정 판: 남은 광석 0 = 100% 완주 (총 광석 XP × 1.3 완주 보너스) / 타이머 0 = 런 종료
  → 결과 팝업: [Run Again] / [Auto Run] / [To Hub]
  → 허브(스킬 · 드론 · 연구소 · 도감 · 광산 선택 5탭)에서 강화 → 다음 런
```

- **한 판 고정 판 (리스폰 없음)**: 한 런 동안 깨진 광석은 다시 자라지 않습니다. 남은 광석이 0개가 되면 완주로 처리해 완주 보너스 XP(완주한 런의 총 광석 XP × `MineConfigSO.ClearBonusXpMultiplier`, 기본 1.3)를 추가 지급합니다.
- **오토 런**: 판 초기화 + 타이머 리셋 후 다음 런을 자동 시작합니다. 자동 채굴이 아니며, 자동으로 광석을 부수는 수단은 드론(Crew)과 폭탄(개인 스킬 노드)뿐입니다. `[Leave Mine]`을 누를 때까지 반복합니다.
- **원형 스윕 + 주기 틱**: 누르고 문지르는 동안 원형 커서 반경 안의 모든 광석에 `TickInterval`(기본 0.25초)마다 틱 데미지. 한 틱은 치명타 판정 1회를 공유합니다(`MiningCursorController`).
- **즉시 적립 + 비행 연출**: 광석이 깨지는 순간 `OrePickupService.OreCollected`로 재화·XP가 먼저 적립되고, 풀링된 픽업 뷰가 가방(`_bagTarget`)으로 날아갑니다.
- **모바일 터치 UX**: **Touch Offset** — 켜면 원형 커서를 손가락보다 `TouchOffsetY`(기본 1.2)만큼 위로 띄우고 가이드 라인을 표시합니다. HUD의 `Touch Offset` 버튼으로 토글, `SaveData.isTouchOffsetEnabled`로 저장합니다.
- **카메라**: 채굴 중에는 고정. 맵 확장에 따른 줌아웃은 허브에서만(`GameFlowController.RefreshHubCameraZoom`) 적용되고, 플레이 중 줌은 희귀 광석 클로즈업에서만 일어납니다.
- **광물 도감 / 마스터리 (수동 레벨업)**: 획득량이 임계치(`OreDataSO.MasteryXpPerLevel`)에 도달하면 레벨업 가능 상태만 되고, 자동으로 오르지 않습니다. 도감 탭에서 광산 필터(1~6)로 고른 광산의 광석 6종 중 개별 `레벨업` 또는 `모두 레벨업`을 눌러야 마스터리 레벨이 오르고 광석별 패시브(`MasteryStatType` × `MasteryBonusPerLevel`)가 적용됩니다(`OreMasteryService`).
- **희귀 광석 이벤트**: 런 시작 시 `RareOreEventChancePerRun`(기본 0.01) + 행운 보정 확률로 현재 광산의 `RareEventOres` 중 하나가 등장합니다(`GameFlowController.TrySpawnRareOre`). 아우라 VFX + 임팩트음 + 루프음으로 텔레그래프 후, 일반 채굴로 그 광석을 **파쇄하면** 런이 즉시 일시정지되고(`GameFlowState.PausedForEvent`) 화면 가득 클로즈업으로 전환됩니다. `RareEventTapCount`(기본 5)번 탭하면 잭팟(골드 50 · 보너스 XP 10, `RareEventJackpotHoldSeconds` 0.6초 표시) 후 메인 화면으로 복귀합니다.

### 성장 구조 — 두 갈래 재화

| 성장 축 | 획득 | 사용처 |
| --- | --- | --- |
| **골드** (`OreDataSO.Value`) | 광석 파괴 | 허브 Crew(드론) · Lab(행운 · 광석 가치 · 런 시간 연장 · 광산 확장) · 광산 해금 |
| **플레이어 XP → 레벨 → 스킬 포인트** | 광석 파괴 + 100% 완주 보너스 | 허브 Skills(개인 스킬 노드 12개, 폭탄 노드 포함) |

현재 에셋 기준 성장 범위(모두 `ScriptableObject` 에셋 값):

- **동시 스폰 수**: `MineConfig.DefaultOreCount` 4개 + `Facility_spawn_expansion`(스폰량 확장, Lv0~15, 레벨당 +100개) → 1,504개에서 `MineConfig.MaxOreCount` 상한 **1,500개** (MM-17)
- **스폰 영역**: 카메라 가시 영역에서 좌우 광석 1개 두께 여백(`SpawnEdgeMargin` 1)과 상·하 HUD 클리어런스(각 11%)를 뺀 사각형. 스폰 수 × `SpawnAreaPerOre`(4) 면적에 맞춰 필요한 만큼만 카메라를 줌아웃(허브에서만)하고, Mine Expansion의 맵 너비 +1.5/Lv도 함께 반영 — 1,500개에서 16:9 기준 약 133×59 유닛(칸 약 2.3×2.3, 광석 겹침 0)
- **런 시간**: 기본 10초 + `Facility_run_duration`(Run Duration, Lv0~5, 레벨당 +2초) → 최대 20초
- **드론**: `Facility_drone` Lv0~10 (Lv1 고용, 레벨당 데미지 +1 · 속도 +0.25 · 반경 +0.1)
- **행운**: `Facility_luck` Lv0~5, 레벨당 +1%p (희귀 등장 확률에 가산)
- **광석 가치**: `Facility_value_multiplier` Lv0~5, 레벨당 +10%p
- **플레이어 레벨**: `BaseLevelUpXp` 3, 레벨당 요구 XP +2, 레벨업마다 스킬 포인트 1
- **폭탄**: 스킬 노드 `bomb_node` 습득 시 `BombService`가 `BombCooldownSeconds`(3초)마다 스폰 영역 중앙에 반경 2 · 피해 3 폭발

### 허브 (v3 · 광산 캐러셀 + 좌하단 3버튼 + ⚙ 환경설정, MM-17)

> 메인 화면 중앙: 6개 광산을 좌우 스와이프/`◀ ▶`로 순환하는 가로 캐러셀(양옆 peek). 가운데 광산 아래에 이름과 `[입장]`/`[해금: N G]` 버튼. 좌상단: 골드 · 레벨/경험치 바 · 스킬 포인트. 우상단 `⚙ 설정` 팝업: Y축 터치 오프셋 · 전체 사운드 · SFX/BGM 볼륨 · 화면 흔들림 · 진동/햅틱 · 세이브 초기화(2단계 확인). 좌하단 `스킬` · `연구소`(드론 통합) · `도감` 버튼은 오버레이로 열린다(오버레이가 열리면 메인 화면 전용인 `⚙ 설정` 버튼은 숨는다). 모든 설정은 `SettingsService` → `SaveData` JSON으로 저장되며 문구는 한글(MM-16)이다.

| 오버레이 | 내용 | 소비 |
| --- | --- | --- |
| **스킬** | 개인 스킬 노드 12개 (광석 가치, 행운, 채굴 반경, 틱 피해, 공격 속도, 치명타, 폭탄 노드 등) — `_uiPosition`·`_prerequisiteIds` 데이터로 선행 연결선을 그리고 미해금(어두운 회색) → 선행 해금(강조색)으로 점등. 미해금(어두운 배경·흐린 글씨) / 구매 가능(밝은 테두리) / 마스터(완료 색) 상태 표시, 상단 제목 옆 `남은 스킬 포인트: N SP` 배지 (MM-18) | 스킬 포인트 |
| **연구소** | 카테고리 서브 탭 `전체` · `드론` · `채굴` · `행운·희귀` · `광산·시간` + 스크롤 카드 리스트(아이콘 · 이름 · 현재 → 다음 수치 · `강화: N G`) + 구매 배수 `×1` / `×10` / `MAX`. 드론 1종(통합) + 행운 증폭 · 광석 가치 · 런 시간 연장 · 스폰량 확장 (MM-18) | 골드 |
| **도감** | 광물 도감 6×6(광산당 6종) — 상단 발견률 % + 게이지 바, 카드별 원석 능력치(레벨당 % + 현재 누적), 개별 `레벨업`/`모두 레벨업` | — |
| **광산 캐러셀** | 6개 광산 — 테마 색 슬라이드(대표 그림 `MineZoneSO._previewSprite`, 없으면 실루엣), 이름, `[입장]`/`[해금: N G]` | 골드(해금) |

### 광산(Zone) — 에셋 주도 확장

광산 1곳 = `MineZoneSO` 에셋 1개(`ZoneId`, `ZoneName`, `UnlockCost`, `RegularOres`, `RareEventOres`, `BackgroundColor`). 코드에 광산별 분기 없이 에셋만 늘리면 됩니다.

| 에셋 | ZoneId | 해금 | 일반 광석 | 희귀 광석 |
| --- | --- | --- | --- | --- |
| `MineZone_StoneMine.asset` | `stone_mine` | 0 (기본) | `OreData_Test` (Stone) | `OreData_RareGem` |
| `MineZone_CrystalMine.asset` | `crystal_mine` | 50 골드 | `OreData_Test` (Stone) | `OreData_RareGem` |

> 두 광산 모두 아직 같은 플레이스홀더 광석 데이터를 참조합니다(아트·광석 데이터 교체 예정). 광산을 선택·해금하면 그 광산의 `BackgroundColor`가 메인 카메라 배경에 적용되고, 선택 상태와 해금 목록은 `SaveData`에 저장됩니다.

---

## 아키텍처

패턴 하나로 전체를 고정하지 않고 **역할마다 가장 단순한 방식**을 골랐습니다. 모든 런타임 서비스는 `GameBootstrap.Start()`가 만들고 참조를 주입하며, 전역 싱글톤은 없습니다.

```mermaid
flowchart LR
    subgraph MINING["채굴 시뮬레이션"]
        CUR["MiningCursorController"]
        SIM["OreSimulationManager"]
        GRID["OreSpatialGrid"]
        POOL["OrePoolService"]
        DRONE["DroneController"]
        BOMB["BombService"]
    end

    subgraph FLOWG["런 흐름"]
        FLOW["GameFlowController"]
    end

    subgraph PROGG["성장 · 저장"]
        WALLET["WalletService"]
        PROG["PlayerProgressService"]
        MASTERY["OreMasteryService"]
        UP["UpgradeService"]
        SAVE["SaveData / JsonSaveService"]
        SET["SettingsService"]
    end

    subgraph FXD["연출 · 이벤트"]
        PICK["OrePickupService"]
        RARE["RareEventController"]
        AUDIO["AudioService"]
        FEEL["GameFeelService"]
    end

    subgraph UIG["UI (MVP)"]
        HUD["HudView / HudPresenter"]
        HUB["HubView / HubPresenter"]
        ENC["EncyclopediaView / EncyclopediaPresenter"]
        RAREUI["RareEventView / RareEventPresenter"]
        RESULT["ResultPopupView"]
    end

    CUR -->|"ApplyDamageInCircle"| SIM
    DRONE -->|"ApplyDamageInCircle"| SIM
    BOMB -->|"ApplyDamageInCircle"| SIM
    SIM --> GRID
    SIM --> POOL
    SIM -->|"OreBroken"| FLOW
    SIM -->|"OreBroken"| PICK
    PICK -->|"OreCollected"| WALLET
    PICK -->|"OreCollected"| PROG
    FLOW -->|"BeginCloseUp"| RARE
    RARE -->|"SetPausedForRareEvent"| FLOW
    RARE -->|"CloseUpStarted / JackpotAwarded"| RAREUI
    RARE --> AUDIO
    RARE --> FEEL
    FLOW -->|"RunEnded"| RESULT
    FLOW -->|"StateChanged"| FEEL
    WALLET --> SAVE
    PROG --> SAVE
    MASTERY --> SAVE
    UP --> SAVE
    SET --> SAVE
    SET -->|"SetSoundEnabled"| AUDIO
    HUD --> FLOW
    HUB --> UP
    ENC --> MASTERY
    RESULT --> FLOW
```

### 역할별 설계

| 역할 | 방식 | 실제 스크립트 | 왜 |
| --- | --- | --- | --- |
| 데이터 · 밸런싱 | `ScriptableObject` (읽기 전용 설정) | `OreDataSO`, `MineConfigSO`, `MineZoneSO`, `SkillNodeSO`, `FacilityUpgradeSO`, `MasteryStatType` | 수치를 코드 수정 없이 에셋에서 조정. 런타임 HP·위치는 `OreInstance`, 재화·레벨·수집량은 `SaveData`에 둔다 |
| 광석 시뮬레이션 | 순수 C# + 중앙 매니저 | `OreInstance`, `OreSpatialGrid`, `OreSimulationManager` | `OreView`는 표시만(자체 `Update()` 없음), 틱·하이라이트·자동 채굴은 매니저 하나가 순회 |
| 오브젝트 풀링 | `UnityEngine.Pool.ObjectPool<T>` | `OrePoolService`(광석), `OrePickupService`(픽업), `GameFeelService`(파티클) · `DroneController`는 내부 `Stack<DroneView>` 재사용 | 런타임 루프에서 `Instantiate`/`Destroy`를 피한다 |
| 입력 | New Input System | `MiningCursorController` | `Pointer.current`만 사용, 판정은 물리 콜라이더가 아닌 `OreSpatialGrid.QueryCircle` 거리 제곱 비교 |
| 런 흐름 | 상태 머신 | `GameFlowController` (`GameFlowState`: Hub / Running / Result / PausedForEvent) | 타이머·완주 판정·오토 런·광산 선택·일시정지를 한 곳에서 관리 |
| 성장 · 경제 | 서비스 클래스 | `WalletService`, `PlayerProgressService`, `OreMasteryService`, `UpgradeService`, `EffectiveStats` | 재화·XP·마스터리·강화 레벨을 각각 분리하고, `UpgradeService.GetEffectiveStats()`가 런 시작 시 한 번 합산 |
| 저장 · 설정 | JSON DTO | `SaveData`, `JsonSaveService`, `SettingsService` | `Application.persistentDataPath/minemine_save.json`에 버전(`SaveData.CurrentVersion = 1`) 저장, 손상·누락 파일은 기본값으로 복구 |
| 연출 · 피드백 | 이벤트 구독 | `OrePickupService`, `GameFeelService`(히트스톱·셰이크·파티클), `AudioService`(1회성/루프 소스 분리) | 시뮬레이션 코드가 연출을 모르게 이벤트(`OreBroken`, `StateChanged`, `RunEnded`)로만 연결 |
| 희귀 이벤트 | 상태 머신 | `RareEventController` (Idle / Telegraph / CloseUp / Jackpot) | 아우라 1개를 재사용하고, 클로즈업 동안 런 흐름을 일시정지 |
| UI | MVP | `HudView`·`HudPresenter`, `HubView`·`HubPresenter`, `EncyclopediaView`·`EncyclopediaPresenter`, `RareEventView`·`RareEventPresenter`, `ResultPopupView` | View는 표시·입력 전달만, Presenter가 이벤트를 구독해 갱신. `ResultPopupView`는 팝업 1개라 Presenter 없이 View가 직접 구독 |
| 조립 | Bootstrap 참조 주입 | `GameBootstrap` | 생성·주입·이벤트 구독·저장 시점(런 종료, 레벨업, 강화, 설정 변경, 앱 일시정지/종료)을 한 곳에서 관리 |
| 에디터 세팅 | 1클릭 메뉴 툴 | `MineMineV4AllInOneSetupTool` (`MineMine → Setup v4 (All-in-One)`) | 씬·SO·UI·프리팹·아트 임포트·9-slice 스킨을 반복 실행해도 중복 없이 한 번에 구성 |

### 실제 폴더 · 스크립트 맵

`Assets/_Project/` 기준 (v4 UI·통합 툴 반영 요약 — 전체 목록은 폴더 참고):

```text
Assets/_Project/
├── Scripts/
│   ├── Audio/          AudioService
│   ├── Core/           GameBootstrap, GameFlowController (+ GameFlowState, RunResult)
│   ├── Data/           OreDataSO, MineConfigSO, MineZoneSO, SkillNodeSO, FacilityUpgradeSO, MasteryStatType
│   ├── Feedback/       GameFeelService
│   ├── Mining/         OreInstance, OreView, OrePoolService, OreSimulationManager, OreSpatialGrid,
│   │                   MiningCursorController, OrePickupService, OrePickupView, DroneController, BombService
│   ├── Progression/    EffectiveStats, WalletService, PlayerProgressService, OreMasteryService, UpgradeService
│   ├── RareEvent/      RareEventController
│   ├── Save/           SaveData (+ OreCountEntry, LevelEntry), JsonSaveService, SettingsService
│   └── UI/             HudView, HudPresenter, HubView (+ HubTab), HubPresenter, PickaxeView, PickaxePresenter,
│                       EncyclopediaView, EncyclopediaPresenter, RareEventView, RareEventPresenter, ResultPopupView,
│                       SettingsView, SettingsPresenter, LabCardView, UiSkin
├── Editor/             MineMineV4AllInOneSetupTool (1클릭 통합 툴: MineMine → Setup v4 (All-in-One))
├── ScriptableObjects/
│   ├── Config/         MineConfig.asset
│   ├── Zones/          MineZone_StoneMine.asset, MineZone_CrystalMine.asset
│   ├── Ores/           OreData_Test.asset (Stone), OreData_RareGem.asset (Rare Gem)
│   ├── Skills/         SkillNode_*.asset 12개 (bomb_node 포함)
│   └── Facilities/     Facility_drone, Facility_luck, Facility_value_multiplier,
│                       Facility_run_duration, Facility_spawn_expansion
├── Prefabs/
│   ├── Ores/           Ore.prefab
│   └── Pickups/        Pickup.prefab
├── Art/
│   ├── Placeholder/    Ores/ (32×32 png 6장), FX/ (시트 2장), Rare/ (클로즈업 2장)
│   └── Sprites/Temp/   TempOreSquare.png, TempCursorRing.png
├── Audio/Placeholder/  SFX 10개 (CC0 플레이스홀더 — 출처는 docs/CREDITS.md)
└── Scenes/             Game.unity
```

---

## 핵심 기술 포인트

### 최적화 4기둥 — 구현된 것과 아직 없는 것

| # | 기둥 | 상태 | 실제 코드 근거 |
| --- | --- | --- | --- |
| 1 | **오브젝트 풀링** | 구현됨 | `OrePoolService`가 `ObjectPool<OreView>` 생성(`defaultCapacity = DefaultOreCount`, `maxSize = 0` → 무제한). `OrePickupService._pool`은 `ObjectPool<OrePickupView>`를 한 판 광석 수만큼 미리 대여·반환해 첫 틱 스파이크를 막음. `GameFeelService._pool`은 `ObjectPool<ParticleSystem>`, `DroneController._pool`은 `Stack<DroneView>` |
| 2 | **중앙 일괄 `Update`** | 구현됨 | `OreSimulationManager.Update()` 하나가 피격 하이라이트 틱 → `_droneController.Tick` → `_bombService.Tick` 순으로 처리. `OreView`, `OrePickupView`, `HudView`에는 `Update()`가 없음 (입력·타이머·연출·픽업 비행·희귀 이벤트용 `Update()`는 각각 1개씩만 존재하며 광석 수에 비례해 늘지 않음) |
| 3 | **공간 분할 + 재사용 버퍼** | 구현됨 | `OreSpatialGrid`: 셀 크기 2, 64×64 고정 버킷을 비트 마스크(`x & 63`)로 순환. `QueryCircle(center, radius, resultBuffer)`가 호출자의 버퍼 `_queryBuffer`를 비우고 채움(조회 중 할당 없음). `SpawnOre`에서 `_queryBuffer`·`_brokenBuffer` Capacity를 활성 리스트 Capacity 이상으로 미리 확보. `ReleaseBrokenOre`는 swap-and-pop으로 O(1) 제거하며 `_activeIndices`를 갱신 |
| 4 | **이벤트 시점 UI 갱신 + 풀링 연출** | 구현됨 | UI View들에 `Update()` 없음. `GameFlowController.PublishDisplayedSeconds`가 표시 초가 바뀔 때만 `RunTimerTicked` 발행. `HudPresenter`·`HubPresenter`·`EncyclopediaPresenter`가 이벤트 구독으로만 텍스트 갱신. `OrePickupService.Update`는 남은 픽업을 리스트 앞으로 압축(`RemoveRange`)해 순회 중 삭제를 피함 |
| — | **Sprite Atlas 배칭** | **미구현 (예정)** | 현재는 플레이스홀더 PNG를 개별 임포트. `.spriteatlas` 에셋 없음 — 실제 아트 교체 시 도입 예정 |
| — | **스트레스 테스트 토글** (`100 / 500 / 1,500` · Optimization ON/OFF) | **미구현 (예정)** | 토글 UI·OFF 경로 없음. 현재는 `docs/PROFILING_GUIDE.md`대로 `MineConfig` 값을 임시 조정해 100 / 500 / 1,000을 측정 |

> GC Alloc 0을 포함한 어떤 성능 수치도 아직 실측하지 않았습니다. 측정 전에는 수치를 주장하지 않습니다.

### 추가 설계 포인트

- **swap-and-pop 이후에도 안전한 드론 타깃 추적** — `ReleaseBrokenOre`가 마지막 광석을 빈 슬롯으로 옮기므로 `_activeOres`의 순서(인덱스)는 수시로 바뀝니다. `DroneController.Tick`은 목표가 없거나 `!drone.Target.IsAlive`일 때만 다시 찾고, `OreSimulationManager.TryFindNearestOre(position, claimedOres, out target)`가 다른 드론이 노리지 않은 가장 가까운 살아 있는 광석을 고릅니다(`_claimedTargets`는 `DroneCount`만큼 Capacity 예약). 인덱스가 아닌 `OreInstance` 참조와 `IsAlive`로 판단하므로 swap-and-pop과 풀 재사용 뒤에도 이미 깨진 광석을 쫓지 않습니다.
- **희귀 이벤트 일시정지 순서** — `GameFlowController`는 `[DefaultExecutionOrder(100)]`입니다. 같은 프레임에 커서·드론·폭탄 피해(기본 순서)가 먼저 희귀 광석을 파쇄하면 `BeginCloseUp` → `SetPausedForRareEvent(true)`로 상태가 `PausedForEvent`가 되고, 뒤에 실행되는 `GameFlowController.Update`는 `State != Running`이라 타이머를 줄이지 않습니다. 그래서 타이머가 0이 되는 프레임에 희귀 광석이 깨져도 클로즈업이 먼저 열립니다. `ApplyDamageInCircle`은 한 틱에 함께 깨진 일반 광석을 먼저 정산한 뒤 희귀 광석을 마지막에 `ReleaseBrokenOre`하고, `DroneController.Tick`은 일시정지가 걸리면 같은 프레임의 남은 드론을 멈춥니다. 판 완주 정산은 `_pendingBoardClear`로 다음 `Update`로 미뤄 순회 중 리스트가 바뀌지 않게 합니다.
- **분리된 Audio / GameFeel 생명주기** — `AudioService`는 1회성 소스(`_oneShotSource`)와 루프 소스(`_loopSource`)를 나눠 `StopRareLoop()`이 파괴음·잭팟을 끊지 않게 했고, `PlayHit`은 `HitMinInterval`(0.04초, unscaled)로 스팸을 막으며 `OnDisable`/`OnDestroy`에서 루프를 정지합니다. `GameBootstrap.HandleRunEnded`는 `StopRareLoop()` 후 `GameFeelService.StopAll()`을 호출하고, `GameFeelService`는 `GameFlowController.StateChanged`를 구독해 `Running`이 아니면 히트스톱 복원(`Time.timeScale` 원복)·셰이크 정지·파티클 반환을 수행합니다. 사운드 설정은 `SaveData.isSoundEnabled`(기본 `true`) → `SettingsService.Initialize(_cursor, _audioService)`가 시작 시 1회 적용 → `SetSoundEnabled` 변경 시 `AudioService.SetSoundEnabled` 전달과 `SoundEnabledChanged` 발행 → `GameBootstrap`이 즉시 저장하는 한 방향 흐름입니다.

---

## 성능 측정 (Profiler)

> **아래 표의 모든 칸은 `[측정 전]`입니다. 사용자 PC에서 실측한 값만 채웁니다.**
> 측정 절차·임시 설정·원복 방법·결과 표 템플릿은 [`docs/PROFILING_GUIDE.md`](docs/PROFILING_GUIDE.md)에 있습니다.

**측정 조건**: Unity `6000.3.18f1` Editor Play 모드 · Game 뷰 1920×1080 · `Game.unity` · Deep Profile OFF · 워밍업 후 300프레임 구간의 대표 프레임 · 새 세이브(드론·폭탄·스킬 없음) · `MineConfig` 임시 조정으로 N 생성(측정 후 원복).

| 광석 수 N | 조건 | CPU Main Thread (ms) | FPS (환산 = 1000 ÷ ms) | GC Alloc / frame (B) | SetPass Calls | Draw Calls (Batches) | `OreSimulationManager.Update` (ms) |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 100 | 유휴 (스폰 직후, 입력 없음) | [측정 전] | [측정 전] | [측정 전] | [측정 전] | [측정 전] | [측정 전] |
| 100 | 채굴 중 (원형 스윕) | [측정 전] | [측정 전] | [측정 전] | [측정 전] | [측정 전] | [측정 전] |
| 500 | 유휴 (스폰 직후, 입력 없음) | [측정 전] | [측정 전] | [측정 전] | [측정 전] | [측정 전] | [측정 전] |
| 500 | 채굴 중 (원형 스윕) | [측정 전] | [측정 전] | [측정 전] | [측정 전] | [측정 전] | [측정 전] |
| 1,000 | 유휴 (스폰 직후, 입력 없음) | [측정 전] | [측정 전] | [측정 전] | [측정 전] | [측정 전] | [측정 전] |
| 1,000 | 채굴 중 (원형 스윕) | [측정 전] | [측정 전] | [측정 전] | [측정 전] | [측정 전] | [측정 전] |

**측정 환경**: OS [측정 전] · CPU [측정 전] · GPU [측정 전] · RAM [측정 전] · Unity 6000.3.18f1 · Editor Play 모드 · Game 뷰 1920×1080

**현재 코드의 측정 한계 (정직하게)**:

- **Before/After(Optimization ON/OFF) 비교는 아직 측정할 수 없습니다.** 비교용 OFF 경로와 스트레스 테스트 토글(`100 / 500 / 1,500`)이 미구현이므로, 위 표는 현재 코드(최적화 경로만 존재)의 N별 절대 수치입니다.
- 정상 성장 경로의 현재 상한은 **1,500개**(`DefaultOreCount` 4 + 스폰량 확장 Lv15 × 100, `MineConfig.MaxOreCount` 상한)라 100 / 500 / 1,000은 `MineConfig`의 `Default Ore Count`를 임시로 바꿔 만듭니다.
- "채굴 중" 조건은 광석 HP를 임시로 크게 두어 측정 구간 동안 N을 고정하므로, 파괴·풀 반환 churn과 `OreBroken` 이벤트 비용은 포함하지 않습니다.
- Editor Profiler 수치는 Editor 오버헤드를 포함하므로 빌드/실기기 절대 수치가 아니라 같은 조건끼리의 추세 비교용으로 읽어야 합니다.

---

## 진행 상태 · 다음 단계

### 구현 현황

| 주차 | 내용 | 상태 |
| --- | --- | --- |
| Week 1 | 코어 데이터·풀, 중앙 Update·공간 분할, 원형 스윕 채굴 (`MM-01`~`MM-03`), 1주차 세팅 툴 | 코드 구현·머지 완료 |
| Week 2 | 재화·레벨·저장·설정, 10초 런 흐름·HUD·정산, 수동 도감 마스터리, 허브·도감 UI (`MM-04`~`MM-07`) | 코드 구현·머지 완료 |
| Week 3 | 드론·폭탄·치명타, 광산 2곳·허브 카메라 줌아웃, 희귀 광석 이벤트, Audio·타격감, 플레이스홀더 아트·VFX 툴 (`MM-08`~`MM-12`) | 코드 구현·머지 완료 |
| Week 4 | 사운드 ON/OFF 저장·광산별 배경 틴트 (`MM-13`), README 개편·Profiler 가이드 (`MM-14`) | 코드/문서 완료 |

**구현됨 (코드가 저장소에 있음)**: 위 Week 1~4 기능 전부 — 38개 런타임 스크립트, 에디터 세팅 툴 6개, `Game.unity`, SO 에셋(스킬 12 · 시설 5 · 설정 1 등; 6개 광산·광물 36종은 `Setup Week 4 Content` 실행 시 생성), 프리팹, CC0 플레이스홀더 아트·사운드.

**미구현 / 추후 (코드에 없음 — 과장하지 않기 위해 명시)**:

- **Sprite Atlas 배칭** — Atlas 에셋 없음
- **스트레스 테스트 토글** (`100 / 500 / 1,500` · Optimization ON/OFF) — 없음
- **Profiler 실측 수치** — 위 성능 표 전부 `[측정 전]`
- **실행 빌드 · 시연 영상 · 배포 링크(Google Drive 등)** — 아직 없음
- 선택 스트레치(업적, 완주 전용 더블 찬스 미니게임) — 미착수

### 검증 상태 (정직하게)

- **PC Unity 확인 범위**: `main` `6bc6369`에서 컴파일 에러 0과 허브 UI(Skills / Crew / Lab / Encyclopedia 탭) 렌더링을 확인했습니다(2027-01-01 00:02~00:06 KST).
- **아직 확인하지 않은 것**: 그 이후 커밋(`bfc5271` 아트 `.meta`, PR #29 `MM-13`)의 컴파일·Play, Week 3 희귀 이벤트·오디오·타격감·`Setup Week 3`·`Apply Placeholder Art & VFX` 툴 실행, 광산 선택·해금·사운드/배경색 저장 복원, Profiler 실측.
- 각 이슈의 수동 체크리스트는 이슈 본문에 있습니다.

### 다음 단계

1. **PC Unity에서 최신 `main` Play 검증** — `Setup Week 3` → `Apply Placeholder Art & VFX` 실행 후 희귀 이벤트, 오디오/타격감, 사운드 저장·광산 배경색, 광산 해금·선택 복원 확인
2. **Profiler 실측** — [`docs/PROFILING_GUIDE.md`](docs/PROFILING_GUIDE.md)대로 100 / 500 / 1,000 측정 후 이 README의 성능 표 채우기
3. **아트 교체** — 플레이스홀더 → 실제 픽셀 아트, Sprite Atlas 도입
4. **스트레스 테스트 토글 구현** — `100 / 500 / 1,500` × Optimization ON/OFF로 Before/After 캡처
5. **빌드 · 시연** — 실행 빌드, 30~60초 시연 영상, 배포 링크(Google Drive 등)

---

## 빠른 시작 (Quick Setup)

Unity `6000.3.18f1`에서 프로젝트를 열고 `Assets/_Project/Scenes/Game.unity`를 엽니다. 씬과 에셋은 저장소에 커밋돼 있고, 처음 클론했거나 배선을 다시 구성할 때는 **Play 모드를 끈 상태**에서 아래 메뉴를 한 번 실행합니다(여러 번 실행해도 같은 경로의 에셋·같은 이름의 오브젝트를 갱신해 중복이 생기지 않습니다).

| 순서 | 메뉴 | 하는 일 |
| --- | --- | --- |
| 1 | `MineMine → Setup v4 (All-in-One)` | **전체 구성을 한 번에**: 확정 아트 126장(광석 72 · 바닥 6 · 입구 6 · 곡괭이 30 · UI 12) 임포트 설정과 9-slice(rect·border) · 월드(카메라 · 광석/시뮬레이션/픽업/커서 · 오디오/타격감/드론/폭탄/희귀 이벤트 · 프리팹) · 데이터(`PickaxeData` 30단계×서브레벨 총 189레벨 · 광석 36종(도감 능력치) · 광산 6곳 · 드론 8종 + 일반 시설 4종 · 스킬 12개 · `MineConfig`) · **v4 UI 전체**(메인 캐러셀 · 곡괭이 창 · 스킬 트리 · 연구소 좌/우 + 고정 상세 패널 · 도감 6×6 그리드 · HUD · 중앙 일시정지 팝업 · 결과 · 희귀 이벤트 · 환경설정) · 9-slice 스킨/아이콘 8종 · `InputSystemUIInputModule` 배선 |

- 예전 1~9번 툴(Week1~V4Core)은 이 통합 툴이 모든 기능을 대체하도록 정리해 **삭제**했습니다. 기존 씬은 `GameCanvas`를 v4 레이아웃으로 새로 구성하고, 월드 오브젝트·ScriptableObject 에셋은 이름·경로 기준으로 재사용·갱신합니다.
- 기존 저장 파일은 첫 로드 때 v2로 자동 마이그레이션됩니다(누적 수집 수 → 보유 원석, `droneLevel` → `drone_damage`, 골드 0).
- 한글 폰트는 `Assets/_Project/Fonts/`에 OFL 폰트(예: Pretendard 또는 Noto Sans KR) `.ttf`/`.otf` 1개를 넣고 툴을 실행하면 모든 UI Text에 자동 연결됩니다. 폰트가 없으면 `LegacyRuntime.ttf`로 폴백하며 Console 경고가 나고 한글이 □로 보일 수 있습니다(레포에 폰트 바이너리는 커밋하지 않음 — [`docs/CREDITS.md`](docs/CREDITS.md) 참고).

실행 후 `Game.unity`에서 Play를 누르면 허브에서 시작합니다. 캐러셀 가운데 광산의 `[입장]`으로 런을 시작하고, 런 중에는 우상단 `일시정지` 버튼 → 중앙 일시정지 팝업의 `[이어하기] · [재도전] · [환경설정] · [광산 나가기]`를 사용합니다. 저장 파일은 `Application.persistentDataPath/minemine_save.json`입니다.

### v4 UI 레이아웃 요약

| 화면 | 구성 |
| --- | --- |
| **메인 화면** | 광산 캐러셀(정면 입구 6장 + 바닥 배경, 좌우 스와이프/`◀ ▶`, 잠긴 광산은 자물쇠 · 미해금 방향은 캐러셀 폭 1/3까지 저항 후 복귀) · 하단 4버튼(`곡괭이 · 스킬 · 연구소 · 도감`, 아이콘) · 우상단 `⚙ 설정`(오버레이가 열리면 숨김) · 좌상단 상태 바(보유 원석 · 레벨/XP · 스킬 포인트) |
| **곡괭이** (`PickaxeView`/`PickaxePresenter`) | 한 곡괭이(1~30단계) 안에서 서브레벨 Lv 1..Max(3→10)을 올리고, 최대 레벨에서 `ui_button_evolve` 스킨 + `[진화!]`로 다음 단계 곡괭이(외형 변경)로 진화 / 좌측 현재 곡괭이 + 능력치·특성, 우측 필요 원석 최대 5줄, 하단 `[레벨업]`/`[진화!]`/`MAX` |
| **스킬** | 기존 스킬 트리(선행 연결선 · 상태 색 · `남은 스킬 포인트: N SP` 배지 · 제목 잘림 수정) 유지 |
| **연구소** | 좌측 드론 8종 카드 / 우측 일반 연구(시간·스폰·행운 등) + 다음 잠긴 광산 해금 카드 1개 / 고정 상세 패널에 필요 원석(최대 5줄) + 효과 변화 + `[강화]`/`[해금]`. 확인 팝업·`×1/×10/MAX` 없음. 해금 후 연구소를 닫으면 캐러셀 이동 + 펄스 연출(`ZoneUnlockedPendingReveal`) |
| **도감** (`EncyclopediaView`/`EncyclopediaPresenter`) | 6열 × 6행 카드 그리드 — 원석(`*_gem`) 이미지 + 이름 + 레벨 + 진행 게이지(현재/필요), 가득 차면 `[레벨업!]`(오버플로 다중 레벨업) + 하단 `[모두 레벨업]` |
| **런 중 HUD · 일시정지** | 좌하단 가방 아이콘(`BagTarget`, 목록 텍스트 없음 — 파쇄 원석이 UI 가방으로 날아가 쏙 들어감) · 우상단 일시정지(`icon_pause`)와 그 바로 좌측 Auto Run · 중앙 일시정지 팝업(`ui_panel_frame`, 이번 런 진행률 한 줄 + `[이어하기] · [재도전] · [환경설정] · [광산 나가기]`) |

- **UI 스킨 키트**: `ui_panel_frame` · `ui_button_primary`/`secondary`/`evolve` · `icon_*` 8종을 공용 헬퍼 `Scripts/UI/UiSkin.cs`로 일괄 연결합니다(9-slice `content_rect`/`border` 좌표는 `UiSkin.cs` 주석과 통합 툴의 `NineSliceDrafts` 표에 있음).

---

## 문서

- 게임 기획서 (GDD): [`docs/GAME_DESIGN.md`](docs/GAME_DESIGN.md)
- Profiler 측정 가이드: [`docs/PROFILING_GUIDE.md`](docs/PROFILING_GUIDE.md)
- AI 보조자(에이전트) 작업 기준: [`AGENTS.md`](AGENTS.md)
- 게임 개발 공동 작업 규칙 20조: [`docs/COLLAB_RULES.md`](docs/COLLAB_RULES.md)
- 에셋 출처 · 라이선스: [`docs/CREDITS.md`](docs/CREDITS.md)
