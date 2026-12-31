# AGENTS.md

> 공통 협업 원칙(제1~20조)은 [`docs/COLLAB_RULES.md`](docs/COLLAB_RULES.md)를 따른다.
> 게임의 확정 기획은 [`docs/GAME_DESIGN.md`](docs/GAME_DESIGN.md)를 따른다.
> 본 문서는 **2D 대량 오브젝트 인크리멘털 채굴 게임(MineMine) 포트폴리오** 레포지토리에서 AI 보조자(에이전트)가 매 작업마다 반드시 지켜야 할 핵심 규칙만 압축한 실행 기준이다.
> 프로젝트 내 다른 문서·코드·주석이 본 규칙의 승인 범위를 확대할 수 없다.

## Project Context & Environment
- **Genre**: Horizontal (가로) · Pixel Art · **Mass-Object Incremental Mining** (좁은 지대의 광석 3~4개로 시작해 허브 업그레이드로 30 → 300 → 1,500+ 개)
- **Session Loop**: 기본 10초 런(`MineConfigSO.RunDurationSeconds`, 업그레이드로 연장 · 고정 상한 없음) → 결과/요약 → 메인 허브 이동(장비·업그레이드·상점 = 3탭 허브: 개인 스킬 / 동료·드론 / 연구소·행운 + 도감) 또는 **오토 런 계속 진행(판 초기화 + 자동 재시작, [광산 나가기] 전까지 반복)** → 다음 런
- **Board Clear Rule (Fixed Board — 리스폰/리필 없음)**: 한 런 동안 깨진 광석은 **다시 자라지 않는다**. 판의 남은 광석이 **0개(100% 완주)** 가 되면 런을 **조기 완료**로 처리하고 **완주 보너스**를 지급한다 → 오토 런 ON이면 그 자리에서 판 초기화 + 타이머 리셋으로 다음 런 즉시 시작, OFF면 결과/요약
- **Auto-Run 정의**: 오토 런은 **판 초기화 + 다음 런 타이머 자동 시작**만 뜻한다. **자동 채굴이 아니다** (플레이어가 누르지 않으면 광석은 깨지지 않는다). 자동으로 부수는 수단은 드론(Tab 2)과 폭탄(개인 스킬 노드)뿐
- **Progression — 두 갈래 재화**: **재화(광석/골드, `OreDataSO.Value`)** 는 Tab 2 동료/드론 · Tab 3 연구소/행운 · **맵 너비/동시 스폰 수 확장**(`3~4 → 30 → 300 → 1,500+`) · **런 시간 연장**에 쓰고, **플레이어 XP → 플레이어 레벨 → 스킬 포인트**는 **Tab 1 개인 스킬(분기 노드)** 전용이다. 광석 파괴로 플레이어 XP가 쌓이고, **100% 완주 시 그 런의 총 광석 XP × 완주 보너스 배율(`×1.x`, SO/설정 튜닝)** 을 추가 지급한다. 초기 XP 임계치는 1~2판 완주 안에 첫 레벨업이 오도록 낮게 잡는다
- **Core Mining**: 원형 스윕 + 주기 틱 데미지(Keep on Mining 계열) → 광석 파괴 → **즉시 가방 적립(`OreCollected`) + 가방(`_bagTarget`)으로 날아가는 풀링 비행 연출**(`OrePickupService`)
- **Camera**: 채굴 중 카메라는 고정. 맵 확장에 따른 줌아웃은 **허브(런 사이)** 에만 반영하고, 플레이 중 실시간 줌인/아웃은 **희귀 광석 클로즈업**에서만 일어난다
- **Signature Event (Week 3~4)**: 희귀 광석(`OreDataSO.IsRareEvent`, 광산별 `MineZoneSO.RareEventOres`, 런당 기본 1% `RareOreEventChancePerRun`) — 등장 시 **아우라/발광 VFX + `빰!`(트럼펫) 임팩트 1회 → 낮게 깔리는 `웅웅` 루프**(깨질 때까지). 터치가 아니라 **파쇄 시(HP 0)** 런 타이머를 즉시 일시정지하고 **화면 가득 클로즈업**에서 직접 마무리 곡괭이질 → 잭팟 버스트 → 복귀. 루프 사운드는 파쇄·런 종료·판 초기화·씬 이동 시 반드시 정지. 1주차에는 `IsRareEvent` 플래그와 `MineZoneSO` 데이터만 준비
- **Ore Encyclopedia (광물 도감 / 마스터리 — 수동 레벨업)**: 모든 광석이 도감에 등록되고, 획득할 때마다 도감 경험치가 쌓인다. **자동 레벨업은 없다** — 임계치 이상이면 **레벨업 가능** 상태가 되고 **가능한 광석에만 강조/배지**를 표시한다. 플레이어가 **개별 `[레벨업]`** 또는 **`[모두 레벨업]`** 버튼을 눌러 마스터리 레벨을 올린다. 광석마다 패시브 스탯 보너스(`MasteryStatType`, `MasteryBonusPerLevel`)를 주며 희귀 광석일수록 강하다. 정적 정의는 읽기 전용 `OreDataSO`, 런타임 누적·레벨은 `SaveData`(`oreId` 키). 데이터·계산(수동 레벨업 포함)은 Week 2, 도감 UI 탭은 Week 3
- **Mine Zones (데이터 주도 확장)**: 광산 1곳 = `MineZoneSO` 에셋 1개(`ZoneId`, `ZoneName`, `UnlockCost`, `RegularOres`, `RareEventOres`) — 새 광산과 그 광산 전용 희귀 광석은 **코드 수정 0줄**로 추가한다. Weeks 1–2 `Stone Mine` 1곳, Weeks 3–4 `Crystal Mine` 1곳 추가로 확장성 증명. 새 광산도 좁은 지대 3~4개에서 시작하며 현재 허브의 맵/스폰 확장 업그레이드만큼 판이 구성된다
- **선택 · 스트레치 (MVP 아님, Week 3~4 여유 시에만)**: 핵심 업적 5~10개, **완주 전용 보너스 더블 찬스 미니게임(선택형 — 100% 완주로 얻은 보너스 재화만 걸고 `×2/×0.5`, 평소 캔 광석·재화는 절대 잃지 않음, 기본 스킵 가능)**. 핵심 최적화·마감을 지연시키지 않는 범위에서만
- **Goal**: Junior Unity Client Developer portfolio — 4-week target: 2026-12-30 ~ 2027-01-30
- **Interview Rule**: 구조는 **신입 Unity 클라이언트 면접에서 직접 설명할 수 있을 만큼 단순**하게 유지한다. 새 이슈·PR·구조 변경에는 **"면접 설명 한 줄 (왜 이렇게 나눴는가)"** 을 반드시 붙인다.
- **Engine / Language**: Unity 6.3 LTS (`6000.3.18f1`) / C#
- **Render Pipeline**: URP 2D (`com.unity.render-pipelines.universal 17.3.0`, 2D Renderer)
- **Input**: Input System `1.19.0` — **New Input System 전용** (`ProjectSettings.asset`의 `activeInputHandler: 1`). `UnityEngine.Input` 구식 API 사용 금지 → `Pointer.current` 등 `UnityEngine.InputSystem`만 사용. 물리 이동에 `Rigidbody2D`를 쓸 경우 `Rigidbody2D.linearVelocity` (Unity 6, `velocity`는 obsolete)
- **Target Platform**: Mobile (Android 우선, iOS 확장 고려 — 터치 조작·Safe Area·해상도 대응). 기본 화면 방향 **LandscapeRight** (`defaultScreenOrientation: 4`), 기본 해상도 1920×1080
- **IDE / Packages**: `[TBD]` (승인 없이 패키지·버전·ProjectSettings 변경 금지. Tilemap·기존 템플릿 에셋은 수정하지 않는다)

## Folder Structure (`Assets/_Project/`)
```text
Assets/_Project/
├── Scripts/
│   ├── Core/          # GameBootstrap, GameFlowController, RunTimer, AudioService, StressTestController
│   ├── Data/          # OreDataSO, MasteryStatType, MineConfigSO, MineZoneSO, SkillNodeSO, FacilityUpgradeSO
│   ├── Mining/        # OreInstance, OreView, OrePoolService, OreSimulationManager, OreSpatialGrid,
│   │                  # MiningCursorController, OrePickupService, OrePickupView, RareOreEventController, DroneView
│   ├── Progression/   # WalletService, SkillTreeService, FacilityService, OreMasteryService
│   ├── Save/          # SaveData, JsonSaveService, SettingsService
│   └── UI/            # HudView, HudPresenter, ResultPopupView, HubTabView, HubTabPresenter,
│                      # SettingsView, SettingsPresenter, StressTestPanelView, EncyclopediaView, EncyclopediaPresenter
├── ScriptableObjects/ (Ores/, Zones/, Skills/, Facilities/, Config/)
├── Prefabs/ (Ores/, Pickups/, FX/, UI/)
├── Art/ · Audio/ · Scenes/ (Bootstrap.unity, Game.unity)
```
Keep third-party assets outside `Assets/_Project/`.

## Architecture Rules (by Responsibility)
1. **Data & Balancing -> `ScriptableObject` (읽기 전용 설정)**
   - `OreDataSO`(Id, DisplayName, Sprite, MaxHp, Value, SpawnWeight, **`IsRareEvent`**, **`MasteryStatType`**, **`MasteryBonusPerLevel`**, XP 임계치 — 도감 마스터리 정적 정의), `MineConfigSO`(BaseMiningRadius, **MinMiningRadius**, TickInterval, BaseTickDamage, TouchOffsetY, DefaultOreCount, RunDurationSeconds, **RareOreEventChancePerRun** — `[Range(0f, 1f)]` 기본 `0.01f`), **`MineZoneSO`**(ZoneId, ZoneName, UnlockCost, RegularOres, RareEventOres, 선택 BackgroundTheme), `SkillNodeSO`, `FacilityUpgradeSO`.
   - v2에서 새로 확정한 **완주 보너스 XP 배율(`×1.x`), 플레이어 XP 커브, 맵 너비·동시 스폰 수 확장 단계**는 Week 2 구현 때 SO 필드로 추가한다 (하드코딩 금지). 현재 코드의 `RunDurationSeconds`는 기본 10초이며 **고정 상한을 두지 않는다** — 15초 같은 상한을 코드에 넣지 않는다.
   - Store all tuning stats in SO assets; **no magic numbers** in code (`minMiningRadius` 등 노출된 필드로 조정).
   - Treat SO assets as **read-only configuration**; never write runtime state (HP, position, cooldown, 도감 수집량/마스터리 레벨) into SO — keep it in `OreInstance`, `SaveData` 등 별도 런타임 모델.
   - **광산(Zone) = `MineZoneSO` 에셋 1개**: 코드에 `if (zone == 1) …` 같은 zone별 분기를 넣지 않는다. 새 광산·전용 희귀 광석은 에셋 추가만으로 늘어난다. 희귀 이벤트 광석은 현재 광산의 `RareEventOres`에서만 뽑는다.
2. **Runtime Ore State & Simulation -> Pure C# + 중앙 매니저**
   - `OreInstance`(순수 C# 런타임 데이터: HP, 위치, Data 참조) · `OreSpatialGrid`(순수 C# 2D 버킷 그리드) · `OreSimulationManager`(MonoBehaviour 1개가 모든 활성 광석을 중앙 `Update`로 틱/관리).
   - `OreView`는 표시만 담당하며 **`Update()`를 두지 않는다**. 광석마다 `Update()`/컴포넌트 탐색을 붙이지 않는다.
3. **Pooling -> `UnityEngine.Pool.ObjectPool<T>`**
   - `OrePoolService`가 `ObjectPool<OreView>`를 감싸고, 픽업(`OrePickupView`)·데미지 팝업·드론(`DroneView`)도 같은 방식으로 풀링한다(런타임 루프에서 `Instantiate`/`Destroy` 금지).
   - 풀에서 꺼낼 때/반환할 때 상태 초기화(`Reset`/`Bind`)를 빠뜨리지 않는다.
4. **Input & Mobile Touch -> `Pointer.current` (New Input System)**
   - `MiningCursorController`는 `Pointer.current`만 사용. 터치 오프셋(`isTouchOffsetEnabled`, 기본 ON, `TouchOffsetY`만큼 Y축 위로)은 `SettingsService`를 통해 켜고 끄며 `SaveData.isTouchOffsetEnabled`로 영속화한다.
   - 원형 범위 판정은 물리 콜라이더가 아니라 `OreSpatialGrid.QueryCircle` + 거리 제곱 비교로 한다.
5. **UI -> MVP (Model-View-Presenter)**
   - `*View`(HudView, HubTabView, SettingsView, ResultPopupView …): 표시·입력 전달만 (경제/저장 로직 없음).
   - `*Presenter`: 이벤트를 구독해 상태를 포맷하고 View를 갱신.
6. **Cross-System Notifications -> C# `event`**
   - `OreBroken`, `OreDamaged`, `OreCollected`, `CurrencyChanged`, `RunTimerTicked` 등은 강한 타입 `event Action<...>`.
   - `OnDestroy`/`Dispose`에서 반드시 구독 해제.
7. **Shared Services -> Bootstrap Reference Injection**
   - `GameBootstrap`에서 공용 서비스(`OrePoolService`, `OreSimulationManager`, `MiningCursorController`, `OrePickupService`, `SettingsService`, `JsonSaveService`, `WalletService`, `SkillTreeService`, `FacilityService`, `OreMasteryService`, `RareOreEventController`, `GameFlowController`, `AudioService`)를 연결한다.
   - 사전 승인 없이 전역 Singleton·서비스 로케이터를 추가하지 않는다.
8. **Save / Load -> JSON (`JsonSaveService`)**
   - `Application.persistentDataPath`에 버전 있는 DTO `SaveData`(보유 광석·골드, 플레이어 XP·레벨·스킬 포인트, 스킬/시설 강화 레벨, **도감 수집량·마스터리 레벨(`oreId` 키)**, `isTouchOffsetEnabled` 포함)를 저장.
   - 누락/손상 파일은 기본값으로 안전하게 처리한다. 설정 접근은 `SettingsService` 한 곳을 통한다.
9. **Signature Event (Week 3~4) — `RareOreEventController`**
   - **등장 텔레그래프(필수)**: 희귀 광석(`OreDataSO.IsRareEvent`, 현재 광산 `MineZoneSO.RareEventOres` 중에서만 등장)에는 **아우라/발광 VFX**와 **`빰!`(트럼펫) 임팩트 1회 → 낮게 깔리는 `웅웅` 루프**가 깨질 때까지 붙는다. 루프는 파쇄·런 종료·판 초기화·씬 이동 시 **반드시 깔끔하게 정지**한다(1회성 임팩트와 루프는 `AudioService`에서 분리 관리).
   - **트리거는 "파쇄 시"**: 터치/스와이프가 아니라 **희귀 광석이 깨지는 순간(HP 0)** 에 런 타이머를 즉시 일시정지하고 **화면 가득 클로즈업 레이어**(메인 시뮬레이션 뷰 일시정지·숨김)로 전환 → 직접 마무리 곡괭이질 → 잭팟 버스트 → 메인 스윕 화면 복귀.
   - 메인 카메라를 1,000개 오브젝트째 확대하는 방식 금지. 클로즈업 연출 오브젝트는 풀로 재사용.
   - **런 타이머 일시정지 우선순위**: 런 타이머 종료 직전/종료 시점에 희귀 광석이 깨져 이벤트가 시작되면 런 타이머를 즉시 일시정지하고, 이벤트가 끝날 때까지 **런 종료·판 초기화(오토 런 재시작)를 보류**한다. 판의 마지막 광석이 희귀 광석이었다면 클로즈업·잭팟 정산 후 완주 정산으로 이어간다.
10. **Run Flow · Auto-Run — `GameFlowController` (Week 2)**
   - **한 판 고정 판**: 한 런 동안 깨진 광석은 **다시 자라지 않는다(리스폰·리필 없음)**. 판의 남은 광석이 **0개(100% 완주)** 가 되면 런을 **조기 완료**로 처리하고 **완주 보너스**를 지급한다 → 오토 런 ON이면 판 초기화 + 타이머 리셋으로 다음 런 즉시 시작, OFF면 결과/요약.
   - 런(기본 10초, 업그레이드로 연장 · 고정 상한 없음) 종료 시 2가지 선택지: **메인 허브로 이동** / **오토 런 계속 진행(판 초기화 + 자동 재시작)**.
   - 오토 런: 런 보상 정산 → 활성 광석 풀 반환·판 초기화(현재 광산 `MineZoneSO.RegularOres`로 재스폰, 픽업·이펙트 정리) → 타이머를 `RunDurationSeconds` 전체로 리셋 → 다음 런 자동 시작. **[광산 나가기]** 를 누를 때까지 반복한다. (구 "Free Mine 모드" 없음 — 오토 런으로 대체) **오토 런은 자동 채굴이 아니다.**
   - **도감 마스터리 패시브**(`OreMasteryService`: `oreId`별 수집량 → 레벨업 가능 판정 → 플레이어가 누른 **수동 레벨업** → `레벨 × MasteryBonusPerLevel`)도 런 시작 시 채굴 스탯에 합산한다.
11. **Progression — 재화 vs 플레이어 레벨 (서로 별도 축)**
   - **재화(광석/골드)**: 광석 파괴 시 `OreDataSO.Value`만큼 적립. 사용처는 Tab 2 동료/드론, Tab 3 연구소/행운, **맵 너비·동시 스폰 수 확장**, **런 시간 연장**.
   - **플레이어 XP → 레벨 → 스킬 포인트**: 광석 파괴로 XP가 쌓이고, **100% 완주 시 그 런의 총 광석 XP × 완주 보너스 배율(`×1.x`)** 을 추가 지급한다. 레벨업마다 스킬 포인트를 지급하며 **Tab 1 개인 스킬(분기 노드 — 폭탄 노드 포함, `OreSpatialGrid.QueryCircle` 재사용)** 에서만 쓴다.
   - 도감 마스터리 레벨업은 **자동으로 하지 않는다** — 레벨업 가능한 광석에만 강조/배지를 띄우고 플레이어가 개별 `[레벨업]` / `[모두 레벨업]` 을 누를 때만 적용한다.

## Coding Conventions
- Types, structs, enums, properties, methods: `PascalCase`
- Local variables, parameters: `camelCase`
- Private fields: `_camelCase`
- Interfaces: `I` prefix / ScriptableObject classes: `SO` suffix
- Booleans: `Is`, `Has`, `Can`, etc. (`IsRareEvent`, `IsTouchOffsetEnabled`, `IsAlive` …)
- Always declare explicit access modifiers.
- Inspector-only fields: use `[SerializeField] private` (avoid unnecessary `public` fields); group with `[Header]`.
- Match filename with the primary class name.
- **Comments**: write in **Korean**, explaining *why* and key mechanics (no redundant comments).
- **In-game UI text**: **허브·업그레이드·도감·광산 선택**(Hub / Upgrades / Encyclopedia / Zones) UI 문구는 **한글**로 쓴다 (MM-16 확정). 그 밖의 인게임 화면(HUD·결과 팝업·희귀 이벤트)은 별도 요청이 없다면 영어를 유지한다. `MineMine` 브랜드명과 코드·저장 식별자(`Id`, SO `_id`, 필드·클래스명)는 기존 세이브 호환을 위해 영어를 그대로 둔다.
- 코드 구조는 단순하게: 신입 면접에서 "왜 이렇게 나눴는지" 한 줄로 설명 못 하는 추상화(인터페이스 남발, 과한 제네릭·이벤트 버스)는 넣지 않는다.

## Performance & Code Quality (최적화 4기둥)
1. **`UnityEngine.Pool.ObjectPool<T>`**: OreView·OrePickupView·데미지 팝업·드론 등 반복 오브젝트는 전부 풀링(`OrePoolService` 등). 핫 루프에서 `Instantiate`/`Destroy` 금지.
2. **중앙 일괄 `Update` 매니저**: `OreSimulationManager`의 단일 `Update()`가 활성 리스트를 순회해 틱·정리하고, 드론 같은 추가 시뮬레이션도 여기에 등록한다. 광석/픽업 뷰에 개별 `Update()` 금지.
3. **`OreSpatialGrid` 공간 분할**: 원형 질의는 버킷 셀만 순회. `QueryCircle(center, radius, resultBuffer)`는 호출자가 준 **재사용 버퍼에 채우고 List를 새로 할당하지 않는다** (프레임당 GC Alloc 0 B). 루프 중 컬렉션을 직접 제거하지 말고 별도 버퍼에 모아 처리한다.
4. **Sprite Atlas 배칭 + Zero-GC UI**: 픽셀 아트 스프라이트는 Sprite Atlas로 묶는다. 표준: 일반 광석·픽업·파편 `32×32 px`·PPU `32`·Point·Compression None(단일 Atlas), 화면 가득 희귀 광석 클로즈업은 별도 `128×128 px`(또는 `256×256 px`) 전용 스프라이트를 이벤트 때만 로드. UI 텍스트는 값이 바뀔 때만 갱신하고 매 프레임 문자열 보간/`ToString()`/LINQ/람다 캡처로 할당하지 않는다.
- **스트레스 테스트 토글 (4주차 포트폴리오 데모)**: 오브젝트 수 `100 / 500 / 1,500` + `Optimization ON/OFF` 토글로 Profiler Before/After를 라이브 캡처한다. OFF 모드는 비교 전용이며 정상 플레이는 항상 ON 경로. 이 토글은 정상 성장 경로(시작 3~4개 → 허브 업그레이드로 30 → 300 → 1,500+)와 **분리된 데모 전용**이다.
- `Time.deltaTime`/`Camera.main`/`GetComponent`를 매 프레임 새로 호출하지 않는다 (Awake/Initialize에서 캐시).
- Do not claim unmeasured performance gains; distinguish estimates from Profiler results and record Before/After numbers only when measured.

## Code Delivery, Unity Editor & PR Rules
- **Chat replies**: provide full code for new scripts; diff/location for small edits, full script for broad edits.
- **GitHub PRs & Commit Boundary**: keep each PR focused on one task. Always keep Unity `.meta` files together and ignore `Library/`, `Temp/`, `Logs/`.
  - **`main` 직접 커밋·푸시·머지 금지**: 작업 브랜치에서 작업하고 PR만 생성한다. `main` 병합은 사용자 승인 후에만.
  - **자동 커밋 허용**: 기존 합의 범위 내의 소규모 버그 수정, 주석·문서 정리, 단순 코드 포맷 정리 (작업 브랜치 기준).
  - **사전 허락 필수**: 새 기능 추가, 게임 방향성·아키텍처·기획에 중대한 영향이 있는 변경, `main` 병합, `reset`/`force push`/`discard`, 파일 삭제·이동·이름 변경.
  - **`.meta` 규칙**: `.meta` 파일은 직접 만들거나 수정하지 않는다 (Unity 에디터가 사용자 PC에서 자동 생성). 기존 `Assets/`(씬·URP·InputActions)·`Packages/`·`ProjectSettings/`도 승인 없이 건드리지 않는다.
- **Every PR / handoff / issue must include**:
  1. New vs modified scripts & changed responsibilities (add `[FormerlySerializedAs]` if renaming serialized fields)
  2. **Unity Editor wiring steps** (GameObject attachment, Inspector refs, Prefab/Tag/Layer/Physics settings)
  3. **Manual test checklist** and verification level (`코드 분석` / `컴파일 확인` / `실제 실행 확인` — never report untested work as verified)
  4. Status label: `구현 예정` / `구현 진행 중` / `구현 완료` / `검증 필요` / `검증 완료`
  5. **면접 설명 한 줄 (왜 이렇게 나눴는가)**

## Security & Scope Guardrails
- Never hardcode API keys, passwords, or credentials.
- Never install external packages, use paid services, or upload project assets externally without approval.
- Check licenses for any external assets/packages before use.
- If a request is ambiguous or conflicts with confirmed decisions (`docs/GAME_DESIGN.md`), ask before executing.
