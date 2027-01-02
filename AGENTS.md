# AGENTS.md

> 공통 협업 원칙(제1~20조)은 [`docs/COLLAB_RULES.md`](docs/COLLAB_RULES.md), 확정 기획은 [`docs/GAME_DESIGN.md`](docs/GAME_DESIGN.md)을 따른다.
> 이 문서는 에이전트가 매 작업마다 지킬 최소 실행 기준만 담는다. 다른 문서·코드·주석이 승인 범위를 넓힐 수 없다.

## 프로젝트 · 환경
- **무엇**: 2D 대량 오브젝트 인크리멘털 채굴 게임(MineMine) — 신입 Unity 클라이언트 포트폴리오(2026-12-30 ~ 2027-01-30). 면접에서 "왜 이렇게 나눴는지" 한 줄로 설명할 만큼 단순하게 유지하고, 새 이슈·PR·구조 변경에는 **면접 설명 한 줄**을 붙인다.
- **루프**: 기본 10초 런(`MineConfigSO.RunDurationSeconds`, 업그레이드로 연장, 고정 상한 없음) → 파괴 즉시 적립 + 가방으로 날아가는 연출 → 판의 광석 0개(100% 완주)면 조기 완료 + 완주 보너스 XP → 결과 → 허브(스킬 / 연구소·드론 / 도감) 또는 오토 런(판 초기화 + 자동 재시작, **[광산 나가기] 전까지 반복, 자동 채굴 아님**). 깨진 광석은 한 런 동안 다시 자라지 않는다.
- **두 갈래 성장**: 재화(골드)는 연구소·드론·스폰량·런 시간 업그레이드와 광산 해금에, 플레이어 XP → 레벨 → 스킬 포인트는 개인 스킬 12노드(`PrerequisiteIds` 선행)에만 쓴다. 도감 마스터리는 자동 레벨업 없이 플레이어가 `[레벨업]`/`[모두 레벨업]`을 누를 때만 오른다.
- **희귀 이벤트**: 런당 기본 1%(`RareOreEventChancePerRun`, `IsRareEvent` 광석) → 아우라·`빰!` 1회 → `웅웅` 루프 → **깨지는 순간** 타이머 일시정지 + 클로즈업 마무리 → 잭팟. 루프 사운드는 파쇄·런 종료·판 초기화·씬 이동 시 정지.
- **환경**: Unity 6.3 LTS `6000.3.18f1` · C# · URP 2D(`com.unity.render-pipelines.universal 17.3.0`) · Input System `1.19.0` — **New Input System 전용**(`activeInputHandler: 1`): `UnityEngine.Input` 금지, `Pointer.current`만 사용, `Rigidbody2D`는 `linearVelocity` · Android 우선 모바일, **가로(LandscapeRight) 1920×1080** · 레거시 uGUI(`UnityEngine.UI.Text`/`Image`/`Button`)만 사용(TMP 없음). 패키지·버전·`Packages/`·`ProjectSettings/`는 승인 없이 변경 금지.

## 폴더 지도 (`Assets/_Project/`)
```text
Scripts/
├── Core/        GameBootstrap(조립·주입·저장 시점), GameFlowController(run 상태 머신·오토런·광산 선택)
├── Data/        OreDataSO, MineConfigSO, MineZoneSO, SkillNodeSO, FacilityUpgradeSO, MasteryStatType
├── Mining/      OreInstance, OreView, OrePoolService, OreSimulationManager, OreSpatialGrid,
│                MiningCursorController, OrePickupService, OrePickupView, DroneController, BombService, SpawnAreaCalculator
├── Progression/ WalletService, PlayerProgressService, OreMasteryService, UpgradeService, EffectiveStats
├── Save/        SaveData, JsonSaveService, SettingsService
├── RareEvent/   RareEventController   ·   Feedback/ GameFeelService, HapticsService   ·   Audio/ AudioService
└── UI/          HudView|HudPresenter, HubView|HubPresenter, PickaxeView|PickaxePresenter, LabCardView, UiSkin,
                 EncyclopediaView|EncyclopediaPresenter, RareEventView|RareEventPresenter, SettingsView|SettingsPresenter, ResultPopupView
Editor/          MineMineV4AllInOneSetupTool (1클릭 통합 툴: MineMine → Setup v4 (All-in-One))
ScriptableObjects/  Config/ · Zones/ · Ores/ · Skills/ · Facilities/
Prefabs/ Ores · Pickups · FX    Art/ Placeholder(임시) · Sprites/Temp    Audio/Placeholder    Scenes/Game.unity
```
전체 파일·에디터 툴 실행 순서는 `README.md`를 본다. 서드파티 에셋은 `Assets/_Project/` 밖에 둔다.

## 확정 아키텍처 (역할별 하이브리드)
- **데이터 = ScriptableObject(읽기 전용)**: 밸런스 수치는 SO에 두고 코드 매직 넘버 금지. **SO에 런타임 상태(HP·위치·쿨다운·수집량·레벨)를 쓰지 않는다** — `OreInstance`·`SaveData`에 둔다. 광산·광석 확장은 에셋 추가만으로 되게 하고 zone별 `if` 분기를 넣지 않는다.
- **시뮬레이션 = 순수 C# + 중앙 매니저**: `OreSimulationManager`의 단일 `Update()`가 활성 광석을 틱·정리하고 드론·폭탄(`ApplyDamageInCircle`)도 여기서 돈다. **`OreView` 등 뷰에 개별 `Update()` 금지.** 원형 판정은 물리 콜라이더가 아니라 `OreSpatialGrid.QueryCircle(center, radius, 재사용버퍼)` 거리 제곱 비교(호출마다 List 새 할당 금지).
- **풀링 = `ObjectPool<T>`**: 광석·픽업·파티클·데미지 팝업·드론은 풀에서 꺼내 상태 초기화 후 재사용. 런타임 루프에서 `Instantiate`/`Destroy` 금지.
- **알림 = C# `event`**: 강한 타입 이벤트(`OreBroken`, `OreCollected`, `UpgradeChanged`, `StateChanged`, `RunEnded` …). 구독은 `OnDestroy`/`Dispose`에서 반드시 해제.
- **조립 = `GameBootstrap` 참조 주입**: 서비스를 만들고 연결하며 저장 시점(런 종료, 마스터리 레벨업, 강화·광산 선택 변경, 설정 변경, 앱 일시정지/종료)을 한 곳에서 관리한다. **새 Singleton·서비스 로케이터 금지.**
- **저장 = JSON**: `Application.persistentDataPath/minemine_save.json`에 버전 있는 `SaveData`(현재 v1)를 `JsonSaveService`로 저장, 손상·누락 파일은 기본값으로 복구. `Dictionary`는 `JsonUtility`로 직렬화되지 않으므로 ID별 값은 구조체 리스트(`LevelEntry`, `OreCountEntry`)로 둔다. 설정 접근은 `SettingsService` 한 곳.
- **UI = MVP**: `*View`는 표시·입력 전달만, `*Presenter`가 이벤트 구독·포맷·갱신. 텍스트는 값이 바뀔 때만 갱신하고 **1프레임 GC 금지**(매 프레임 문자열 보간/`ToString`/LINQ/람다 캡처 금지). `ResultPopupView`처럼 팝업 1개는 View가 직접 구독.
- **성능 4기둥**: 풀링 / 중앙 Update / `OreSpatialGrid`(루프 중 컬렉션 직접 삭제 금지, 별도 버퍼에 모아 처리) / 값 변경 시점 UI 갱신. `Time.deltaTime`·`Camera.main`·`GetComponent`는 매 프레임 부르지 않는다. 측정하지 않은 성능 개선을 주장하지 않는다(`docs/PROFILING_GUIDE.md`).

## 절대 가드레일
- **Git 경계**: `main` 직접 커밋·푸시·머지 금지(작업 브랜치 + PR만, `main` 병합은 사용자 승인 후). **사전 허락 필수**: 새 기능 추가, 게임 방향성·아키텍처·기획 변경, 파일 삭제·이동·이름 변경, `main` 병합, `reset`/`force push`/`discard`, `Assets/`(씬·URP·InputActions)·`Packages/`·`ProjectSettings/` 수정. 기존 합의 범위의 소규모 버그 수정·주석·문서·포맷 정리는 작업 브랜치에서 자동 커밋 가능. PR 하나에는 한 작업만.
- **`.meta`**: 직접 만들거나 고치지 않는다(Unity가 PC에서 생성). 이름·이동 변경 시 `.meta`도 함께 취급하고, `.meta` 없는 새 스크립트는 그대로 둔다.
- **직렬화 필드 이름을 바꾸면 `[FormerlySerializedAs]`**를 붙인다.
- **임시 에셋은 교체 가능하게**: `Art/Placeholder/`, `Art/Sprites/Temp/`, `Audio/Placeholder/`는 CC0 플레이스홀더(출처 `docs/CREDITS.md`). 경로·이름을 코드에 하드코딩하거나 임시 에셋 전용 분기를 넣지 말고 SO/Inspector 참조로 연결해 나중에 교체만 하면 되게 둔다. 외부 에셋·패키지는 라이선스 확인 + 승인.

## 반복된 실수만 (실제로 겪은 것만 추가)
- **Unity/C# 컴파일러 없음**: 이 환경에는 Unity·C# 컴파일러가 없다. 확인하지 못했으면 검증 수준을 `코드 분석`으로 적고 **확인했다고 쓰지 않는다**. PR 본문에 사용자가 PC에서 할 Unity 단계(에디터 툴 실행 포함)와 수동 테스트 체크리스트를 적는다.
- **`using System;`이 있는 파일의 `Random`은 모호** → `using Random = UnityEngine.Random;`.
- **`LegacyRuntime.ttf`에는 한글이 없다**: 한글 UI Text는 `Assets/_Project/Fonts/`의 OFL 한글 폰트(Pretendard/Noto Sans KR)를 연결한다. 폰트가 없으면 폴백 + 경고하고 한글이 □로 깨진다고 알린다(레포에 폰트 바이너리는 커밋하지 않음).
- **고빈도 저장 금지**: 광석 1개 수집마다 `SaveAll`을 부르지 않는다(과거 `MasteryChanged += SaveAll` 핫스팟). 저장은 `MasteryLevelUp`, `UpgradeChanged`, `RunEnded`, 설정 변경, 일시정지/종료처럼 드문 시점에만. ×10·MAX 강화처럼 반복 호출하는 경로는 호출마다 이벤트·저장이 반복되지 않는지 확인한다.
- **`MineConfig.asset` 직렬화 값 확인**: 코드의 필드 기본값은 에셋에 이미 저장된 값(예: 과거 `_defaultOreCount: 100`)을 덮어쓰지 못한다. 밸런스 기본값·변경 확인은 `Assets/_Project/ScriptableObjects/Config/MineConfig.asset`의 실제 YAML 값으로 판단한다.
- **`InputSystemUIInputModule` 필수**: `activeInputHandler: 1`이라 옛 `StandaloneInputModule`은 UI 클릭이 동작하지 않는다.

## 작업 지시 · PR · 코드 규칙
- **지시 원칙**: 수순(1→2→3)을 마이크로 지정하지 말고 **목표 · 가드레일 · 완료 기준**만 주고 맡긴다. **PR 검수는 "괜찮은가"가 아니라 "Unity에서 어디서 깨지는지 증명해" 시선**으로 한다.
- **PR/핸드오프/이슈 필수 항목**: ① 신규 vs 수정 스크립트와 책임 변화 ② Unity Editor 배선 단계 ③ 수동 테스트 체크리스트 + 검증 수준(`코드 분석`/`컴파일 확인`/`실제 실행 확인`) ④ 상태 라벨(`구현 예정`/`구현 진행 중`/`구현 완료`/`검증 필요`/`검증 완료`) ⑤ 면접 설명 한 줄. 확인하지 못한 일은 확인했다고 쓰지 않는다.
- **코드**: `[SerializeField] private` + `[Header]`, 접근 제한자 명시, 파일명 = 주 클래스명, 주석은 한국어(왜·메커니즘만), 허브·업그레이드·도감·광산 선택 UI는 한글, 그 밖의 인게임 UI(HUD·결과·희귀 이벤트)는 영어. `Id`·SO `_id`·필드명 등 코드/저장 식별자는 세이브 호환을 위해 영어 유지. 나머지 컨벤션은 `docs/COLLAB_RULES.md` 제8조.
- **보안/범위**: API 키·비밀번호 하드코딩 금지, 승인 없는 외부 업로드·유료 서비스·패키지 설치 금지. 요청이 모호하거나 `docs/GAME_DESIGN.md`의 확정과 충돌하면 실행 전에 묻는다.
