# MineMine

> 화면 가득 쏟아진 **100 → 500 → 1,500+ 개의 픽셀 광석**을 원형 스윕으로 쓸어 담는 대량 오브젝트 인크리멘털 채굴 게임
> 신입 Unity 클라이언트 개발자 포트폴리오 — 최적화 4기둥을 Profiler Before/After로 증명합니다
> 기간: 2026-12-30 ~ 2027-01-30 (4주)

## 개요

| 항목 | 내용 |
| --- | --- |
| 장르 | **대량 오브젝트 인크리멘털 채굴 (Mass-Object Incremental Mining)** — 화면에 광석 100 → 500 → 1,500+ 개 |
| 화면 · 아트 | **가로(Landscape) · 픽셀 아트(Pixel Art)** |
| 플랫폼 | Mobile (Android 우선, iOS 확장 고려) — 터치 조작 · Safe Area · 해상도 대응 |
| 기간 | 2026-12-30 ~ 2027-01-30 (4주) |
| 목표 | 취업 포트폴리오용 완성작 — 신입 면접에서 구조를 직접 설명할 수 있는 단순한 설계 + 측정된 최적화 결과 |

## 개발 환경

| 구분 | 내용 |
| --- | --- |
| Engine | Unity 6.3 LTS (`6000.3.18f1`) |
| Render | Universal Render Pipeline (URP) `17.3.0` — 2D Renderer |
| Language | C# |
| Input | Input System `1.19.0` (New Input System 전용, `activeInputHandler: 1` → `Pointer.current`만 사용) |
| 화면 방향 | LandscapeRight (`defaultScreenOrientation: 4`), 기본 해상도 1920×1080 |

## 핵심 루프

```text
10초 기본 런 (원형 스윕 채굴 → 광석 파괴 → 풀링 픽업 자석 흡입, 업그레이드로 연장)
  → 결과 / 요약 → 종료 시 허브 이동 또는 계속 채굴 → 업그레이드 → 다음 런
```

- **런 종료 시 2가지 선택지**: ① **메인 허브로 이동** — 장비·업그레이드·상점이 있는 메인 화면(3탭 허브)으로 돌아가 강화 후 다음 런 시작. ② **광산 계속 진행(Free Mine 모드)** — 타이머가 끝나도 **[광산 나가기]** 를 누르기 전까지 광석이 계속 생성·파괴되며 보상이 누적됩니다.

- **원형 스윕 + 주기 틱 데미지** (Keep on Mining 계열): 누르고 문지르는 동안 원형 커서 반경 안 모든 광석에 `TickInterval`마다 틱 데미지. 광석이 깨지면 풀링된 픽업이 튀어나와 커서(수집기)로 자석처럼 빨려 들어옵니다.
- **모바일 터치 UX**: `MineConfigSO`에 `minMiningRadius` 노출(매직 넘버 없음). **Touch Offset 토글** — 설정 메뉴 ON/OFF(기본 ON), 켜면 원형 커서를 손가락보다 위로 띄워 광석·이펙트·데미지 숫자 가림을 방지하고, 터치점과 커서를 잇는 얇은 가이드 라인을 표시. JSON `SaveData.isTouchOffsetEnabled`로 영속화.
- **시그니처 희귀 광석 이벤트 (Week 3~4)**: 런당 기본 1% 확률(`MineConfigSO.RareOreEventChancePerRun`, `Range(0~1)` Inspector 튜닝)로 등장하는 거대 희귀 광석(`OreDataSO.IsRareEvent`)에 닿으면 일반 채굴·타이머를 멈추고 **광석을 화면 가득 보여 주는 클로즈업 연출**로 전환 → 직접 곡괭이 연타(균열·히트스톱·흔들림·스파크) → 잭팟 버스트 → 메인 스윕 화면 복귀. 1주차에는 데이터 모델의 `IsRareEvent` 플래그만 준비합니다.

### 3탭 허브 / 강화 시스템

런이 끝난 뒤 **[메인 허브로 이동]** 을 고르면 오는 **메인 화면**(장비 · 업그레이드 · 상점). 상단 탭 3개로 전환합니다.

| 탭 | 이름 | 내용 |
| --- | --- | --- |
| 1 | **개인 스킬 (Skill Tree)** | 분기형 노드 스킬 트리 12~15개, MVP는 한 화면 고정 레이아웃(팬/줌 없음) — 채굴 반경, 틱 데미지, 공격 속도, 치명타, 자석 범위 |
| 2 | **동료 / 드론 (Crew / Drones)** | 자동 채굴 드론 해금 + 수/속도 강화. MVP는 3주차에 드론 1종 — 광석과 같은 `ObjectPool<T>`·중앙 `Update` 매니저 공유 |
| 3 | **연구소 / 행운 (Lab / Luck)** | 광물 행운(희귀 광석 스폰 확률 보정), 가치 배율, 런 제한 시간 연장 |

### 최적화 4기둥 + 스트레스 테스트 토글

| # | 기둥 | 내용 |
| --- | --- | --- |
| 1 | `UnityEngine.Pool.ObjectPool<T>` | 광석(`OreView`)·픽업·데미지 팝업·드론 등 반복 오브젝트 전부 풀링 (`OrePoolService`) |
| 2 | 중앙 일괄 `Update` 매니저 | `OreSimulationManager` 하나가 활성 광석 리스트를 순회 — 광석마다 `Update()` 없음 (`OreView`에 `Update` 없음) |
| 3 | 2D 공간 분할 버킷 (`OreSpatialGrid`) | 원형 범위 판정을 전체 O(N) 스캔 대신 셀 버킷 조회로. `QueryCircle(center, radius, resultBuffer)` 호출당 List 할당 0 |
| 4 | Sprite Atlas 배칭 + Zero-GC UI | 픽셀 아트 스프라이트 Atlas로 드로우 콜 배칭. UI 텍스트는 값 변경 시에만 갱신해 GC Alloc 0 |

- **포트폴리오 데모용 스트레스 테스트 토글 (4주차)**: `100 / 500 / 1,500` 오브젝트 전환 + `Optimization ON/OFF` 토글로 Profiler Before/After를 라이브 캡처.

### 픽셀 아트 스프라이트 표준

| 대상 | 해상도 | 설정 | 비고 |
| --- | --- | --- | --- |
| 일반 광석 · 픽업 · 파편 | **32×32 px** | **PPU 32 · Point (no filter) · Compression None** | 단일 Sprite Atlas(`512×512` ~ `1024×1024`)로 묶어 1,500+ 개에서도 배칭·드로우 콜 부담 최소 |
| 화면 가득 희귀 광석 클로즈업 | **128×128 px** (또는 **256×256 px**) | 전용 스프라이트(클로즈업 때만 로드) · Point (no filter) · Compression None | 메인 게임플레이 Atlas를 키우지 않고 화면 가득에서도 선명 |

## 문서

- 게임 기획서(GDD): [`docs/GAME_DESIGN.md`](docs/GAME_DESIGN.md)
- AI 보조자(에이전트) 작업 기준: [`AGENTS.md`](AGENTS.md)
- 게임 개발 공동 작업 규칙 20조: [`docs/COLLAB_RULES.md`](docs/COLLAB_RULES.md)

## 아키텍처 한눈에 보기

패턴 하나로 전체를 고정하지 않고, **역할마다 가장 단순한 방식**을 골랐습니다.

| 역할 | 방식 | 왜 |
| --- | --- | --- |
| 데이터·밸런싱 | `ScriptableObject` (`OreDataSO`, `MineConfigSO`, `SkillNodeSO`, `FacilityUpgradeSO`) | 수치를 코드 수정 없이 에셋에서 조정. SO는 읽기 전용 설정으로만 사용하고 런타임 체력·위치는 `OreInstance`에 둔다 |
| 광석 런타임·시뮬레이션 | 순수 C# + 중앙 매니저 (`OreInstance`, `OreSpatialGrid`, `OreSimulationManager`) | `OreView`는 표시만, `Update()`는 매니저 하나만 — 1,500개에서도 개별 Update·전체 스캔 없음 |
| 오브젝트 풀링 | `UnityEngine.Pool.ObjectPool<T>` (`OrePoolService`) | 광석·픽업·데미지 팝업을 재사용해 Instantiate/Destroy 스파이크와 GC 제거 |
| UI | MVP (`HudView/Presenter`, `HubTabView/Presenter`, `SettingsView/Presenter`) | View는 표시·입력 전달만, Presenter가 이벤트를 구독해 상태를 갱신 |
| 시스템 간 알림 | C# `event` | 강한 결합 없이 광석 파괴·획득·타이머를 전달, `OnDestroy`/`Dispose`에서 구독 해제 |
| 공용 서비스 | Bootstrap 참조 주입 | 전역 싱글톤 없이 `GameBootstrap` 한 곳에서 연결 |
| 저장 | JSON 파일 (`JsonSaveService`, `SettingsService`) | `Application.persistentDataPath`에 버전 있는 `SaveData` DTO 저장(`isTouchOffsetEnabled` 포함), 깨진 파일은 기본값으로 처리 |

### 폴더 구조

```text
Assets/_Project/
├── Scripts/
│   ├── Core/          GameBootstrap, GameFlowController, RunTimer, AudioService, StressTestController
│   ├── Data/          OreDataSO, MineConfigSO, SkillNodeSO, FacilityUpgradeSO
│   ├── Mining/        OreInstance, OreView, OrePoolService, OreSimulationManager, OreSpatialGrid,
│   │                  MiningCursorController, OrePickupService, OrePickupView, RareOreEventController, DroneView
│   ├── Progression/   WalletService, SkillTreeService, FacilityService
│   ├── Save/          SaveData, JsonSaveService, SettingsService
│   └── UI/            HudView, HudPresenter, ResultPopupView, HubTabView, HubTabPresenter,
│                      SettingsView, SettingsPresenter, StressTestPanelView
├── ScriptableObjects/ (Ores/, Skills/, Facilities/, Config/)
├── Prefabs/ (Ores/, Pickups/, FX/, UI/)
├── Art/ · Audio/ · Scenes/ (Bootstrap.unity, Game.unity)
```

## 4주 로드맵

| 주차 | 기간 | 마일스톤 | 핵심 산출물 |
| --- | --- | --- | --- |
| Week 1 | 2026-12-30 ~ 2027-01-05 | 세팅 · 코어 데이터/풀 · 중앙 Update·공간 분할 · 원형 스윕 채굴 | `OreDataSO`(IsRareEvent 포함), `MineConfigSO`, `OrePoolService`, `OreSimulationManager`, `OreSpatialGrid`, `MiningCursorController`, `OrePickupService` (이슈 `MM-01` ~ `MM-03`) |
| Week 2 | 2027-01-06 ~ 2027-01-12 | 런 루프 · 3탭 허브 · 저장/설정 | 10초 기본 런 타이머(업그레이드로 연장)·결과/요약·런 종료 분기(허브 이동 / 계속 채굴), 3탭 허브(개인 스킬 트리 12~15노드, 연구소/행운), `SkillNodeSO`·`FacilityUpgradeSO`, `SettingsService`(터치 오프셋 토글)·`JsonSaveService`, HUD/허브 UI |
| Week 3 | 2027-01-13 ~ 2027-01-19 | 동료/드론 · 희귀 광석 이벤트 · 연출/밸런싱 | 자동 채굴 드론 1종(같은 `ObjectPool<T>`·중앙 `Update`), `RareOreEventController` — **광석을 화면 가득 보여 주는 클로즈업**에서 직접 곡괭이 연타 → 잭팟 버스트, 히트스톱·셰이크·파티클·SFX, 픽셀 아트·Sprite Atlas |
| Week 4 | 2027-01-20 ~ 2027-01-30 | 프로파일링 · 빌드 · 시연 · 문서 마무리 | 스트레스 테스트 토글(`100/500/1,500` · Optimization ON/OFF), Profiler Before/After 수치, 실행 빌드, 30~60초 시연 영상, README(성능 표·트러블슈팅) |

### 진행 상태

- [x] **Week 1** — 저장소 초기 세팅 및 협업·기획 문서 (`AGENTS.md`, `docs/COLLAB_RULES.md`, `docs/GAME_DESIGN.md`, `README.md`)
- [ ] **Week 1** — 코어 데이터·풀 → 중앙 Update·공간 분할 → 원형 스윕 채굴 *(진행 중: 이슈 `MM-01` ~ `MM-03`)*
- [ ] **Week 2** — 런 루프 · 3탭 허브 · 저장/설정
- [ ] **Week 3** — 동료/드론 · 희귀 광석 이벤트 · 연출/밸런싱
- [ ] **Week 4** — 프로파일링 · 빌드 · 시연 · 문서 마무리
