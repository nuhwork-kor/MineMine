# MineMine

> 좁은 광산의 **광석 3~4개**에서 시작해 허브 업그레이드로 **30 → 300 → 1,500+ 개**로 불어나는 픽셀 광석을 원형 스윕으로 쓸어 담는 대량 오브젝트 인크리멘털 채굴 게임
> 신입 Unity 클라이언트 개발자 포트폴리오 — 최적화 4기둥을 Profiler Before/After로 증명합니다
> 기간: 2026-12-30 ~ 2027-01-30 (4주)

## 개요

| 항목 | 내용 |
| --- | --- |
| 장르 | **대량 오브젝트 인크리멘털 채굴 (Mass-Object Incremental Mining)** — 광석 3~4개(좁은 시작 지대) → 30 → 300 → 1,500+ 개 |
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
10초 기본 런 (원형 스윕 채굴 → 광석 파괴 → 즉시 가방 적립 + 가방 비행 연출, 업그레이드로 연장)
  → 한 판 고정 판: 남은 광석 0 = 100% 완주(완주 보너스) / 타이머 0 = 런 종료
  → 결과 / 요약 → 허브 이동 또는 오토 런(판 초기화 + 자동 재시작) → 강화 → 다음 런
```

- **한 판 고정 판 (리스폰 없음)**: 한 런 동안 깨진 광석은 **다시 자라지 않습니다**. 판의 **남은 광석이 0개(100% 완주)** 가 되면 런을 **조기 완료**로 처리하고 **완주 보너스**를 지급합니다 — 오토 런이 켜져 있으면 곧바로 판 초기화 + 타이머 리셋으로 다음 런을 시작하고, 꺼져 있으면 결과/요약을 띄웁니다.
- **런 타이머 (확장형)**: 기본 `MineConfigSO.RunDurationSeconds` = **10초**. 업그레이드로 **고정 상한 없이** 계속 연장하며, 후반 비용 곡선을 가파르게 올려 짧은 런 템포를 보호합니다.
- **런 종료 시 2가지 선택지**: ① **메인 허브로 이동** — 장비·업그레이드·상점이 있는 메인 화면(3탭 허브)으로 돌아가 강화 후 다음 런 시작. ② **오토 런 계속 진행(판 초기화 + 자동 재시작)** — 런 보상을 정산한 뒤 판을 초기화(활성 광석 풀 반환 → 현재 광산 `MineZoneSO.RegularOres`로 재스폰)하고 타이머를 `RunDurationSeconds`(기본 10초) 전체로 리셋해 다음 런을 곧바로 자동 시작합니다. **[광산 나가기]** 를 누를 때까지 반복됩니다. (구 "Free Mine 모드"는 폐기)
- **오토 런은 자동 채굴이 아닙니다**: 오토 런은 **판 초기화 + 다음 런 타이머 자동 시작**만 뜻합니다. 플레이어가 누르고 문지르지 않으면 광석은 깨지지 않으며, 자동으로 부수는 수단은 **드론(Tab 2)** 과 **폭탄(개인 스킬 노드)** 뿐입니다.
- **엣지 케이스**: 10초 타이머가 0이 되는 순간 희귀 광석이 깨져 클로즈업 이벤트가 시작되면 런 타이머를 즉시 일시정지하고, 이벤트가 끝날 때까지 판 초기화(오토 런 재시작)를 보류합니다. 판의 마지막 광석이 희귀 광석이었다면 클로즈업·잭팟 정산 후 완주 정산으로 이어집니다.

- **원형 스윕 + 주기 틱 데미지** (Keep on Mining 계열): 누르고 문지르는 동안 원형 커서 반경 안 모든 광석에 `TickInterval`마다 틱 데미지. 광석이 깨지면 **그 즉시 가방에 적립**되고(`OreCollected`), 풀링된 픽업이 가방(`_bagTarget`)을 향해 날아가는 연출이 재생됩니다.
- **모바일 터치 UX**: `MineConfigSO`에 `minMiningRadius` 노출(매직 넘버 없음). **Touch Offset 토글** — 설정 메뉴 ON/OFF(기본 ON), 켜면 원형 커서를 손가락보다 위로 띄워 광석·이펙트·데미지 숫자 가림을 방지하고, 터치점과 커서를 잇는 얇은 가이드 라인을 표시. JSON `SaveData.isTouchOffsetEnabled`로 영속화.
- **카메라**: 채굴 중 카메라는 고정입니다. 맵 확장에 따른 줌아웃은 **허브(런 사이)** 에만 반영하고, 플레이 중 실시간 줌인/아웃은 **희귀 광석 클로즈업**에서만 일어납니다.
- **광물 도감 / 마스터리 (수동 레벨업)**: 모든 광석이 도감에 등록되고, 획득할 때마다 도감 경험치(수집량)가 쌓입니다. **자동 레벨업은 하지 않고**, 임계치 이상 모이면 **레벨업 가능 상태**가 되어 그 광석에만 강조/배지가 표시됩니다. 플레이어가 직접 **개별 `[레벨업]`** 또는 **`[모두 레벨업]`** 을 눌러 마스터리 레벨을 올리면 광석별 패시브 스탯 보너스(`MasteryStatType`·`MasteryBonusPerLevel`)가 적용됩니다(희귀 광석일수록 강함). 정적 정의는 읽기 전용 `OreDataSO`, 런타임 누적·레벨은 `SaveData`(`oreId` 키). 데이터·계산은 Week 2, 도감 UI 탭은 Week 3.
- **광산(Zone) — `MineZoneSO` 데이터 주도 확장**: 광산 1곳 = `MineZoneSO` 에셋 1개(`ZoneId`, `ZoneName`, `UnlockCost`, `RegularOres`, `RareEventOres`). 새 광산과 그 광산 전용 희귀 광석을 **코드 수정 0줄**로 추가합니다 — Weeks 1–2 `Stone Mine`, Weeks 3–4 `Crystal Mine`.
- **시그니처 희귀 광석 이벤트 (Week 3~4)**: 런당 기본 1% 확률(`MineConfigSO.RareOreEventChancePerRun`, `Range(0~1)` Inspector 튜닝)로 등장하는 거대 희귀 광석(`OreDataSO.IsRareEvent`, 현재 광산의 `MineZoneSO.RareEventOres`에서만)은 **아우라/발광 VFX + `빰!` 임팩트 사운드 → 낮게 깔리는 `웅웅` 루프 사운드**(깨질 때까지)로 존재감을 드러냅니다. 일반 채굴로 **희귀 광석을 깨면** 타이머가 즉시 일시정지되고 **화면 가득 클로즈업**으로 전환 → 직접 마무리 곡괭이질(균열·히트스톱·흔들림·스파크) → 잭팟 버스트 → 메인 스윕 화면 복귀. 루프 사운드는 파쇄·런 종료·판 초기화·씬 이동 시 반드시 정지합니다. 1주차에는 데이터 모델의 `IsRareEvent` 플래그와 `MineZoneSO` 데이터만 준비합니다.

### 성장 구조 — 두 갈래 재화

| 성장 축 | 획득 | 사용처 |
| --- | --- | --- |
| **재화 (광석/골드)** | 광석 파괴 (`OreDataSO.Value`) | Tab 2 동료/드론 · Tab 3 연구소/행운 · **맵 너비/동시 스폰 수 확장** · **런 시간 연장** |
| **플레이어 XP → 레벨 → 스킬 포인트** | 광석 파괴로 적립. **100% 완주 시 그 런 총 광석 XP × 완주 보너스 배율(`×1.x`, SO/설정 튜닝)** 추가 지급 | **Tab 1 개인 스킬(분기 노드)** 전용 |

- 초기 레벨업 요구 XP는 낮게 잡아 **1~2판 완주 안에 첫 스킬 포인트**가 나오게 합니다.
- 허브에서 **맵 너비/크기와 동시 스폰 수**를 업그레이드하면 판이 `3~4 → 30 → 300 → 1,500+`로 커집니다. (시연용 `100/500/1,500` 스트레스 테스트 토글은 이 성장 경로와 별개)

### 3탭 허브 / 강화 시스템

런이 끝난 뒤 **[메인 허브로 이동]** 을 고르면 오는 **메인 화면**(장비 · 업그레이드 · 상점). 상단 탭 3개로 전환합니다.

| 탭 | 이름 | 내용 | 소비 |
| --- | --- | --- | --- |
| 1 | **개인 스킬 (Skill Tree)** | 분기형 노드 스킬 트리 12~15개, MVP는 한 화면 고정 레이아웃(팬/줌 없음) — 채굴 반경, 틱 데미지, 공격 속도, 치명타, 자석 범위 + **폭탄(Bomb) 노드**(원형 폭발 피해, `OreSpatialGrid.QueryCircle` 재사용) | 스킬 포인트 |
| 2 | **동료 / 드론 (Crew / Drones)** | MVP는 3주차에 **드론 1종** — 느린 속도·낮은 데미지·좁은 범위로 시작해 **개수/속도/데미지/범위**를 업그레이드로 강화. 광석과 같은 `ObjectPool<T>`·중앙 `Update` 매니저 공유 | 재화(광석/골드) |
| 3 | **연구소 / 행운 (Lab / Luck)** | 광물 행운(희귀 광석 스폰 확률 보정), 가치 배율, 런 제한 시간 연장(고정 상한 없음) | 재화(광석/골드) |

- **광물 도감(마스터리)** 은 Week 2에 데이터·계산(수동 레벨업 포함), Week 3에 3탭 허브 옆 **4번째 탭**(또는 허브 하위 뷰)으로 완성합니다 — 3탭 허브 구성은 유지.

### 최적화 4기둥 + 스트레스 테스트 토글

| # | 기둥 | 내용 |
| --- | --- | --- |
| 1 | `UnityEngine.Pool.ObjectPool<T>` | 광석(`OreView`)·픽업·데미지 팝업·드론 등 반복 오브젝트 전부 풀링 (`OrePoolService`) |
| 2 | 중앙 일괄 `Update` 매니저 | `OreSimulationManager` 하나가 활성 광석 리스트를 순회 — 광석마다 `Update()` 없음 (`OreView`에 `Update` 없음) |
| 3 | 2D 공간 분할 버킷 (`OreSpatialGrid`) | 원형 범위 판정을 전체 O(N) 스캔 대신 셀 버킷 조회로. `QueryCircle(center, radius, resultBuffer)` 호출당 List 할당 0 (폭탄 노드도 재사용) |
| 4 | Sprite Atlas 배칭 + Zero-GC UI | 픽셀 아트 스프라이트 Atlas로 드로우 콜 배칭. UI 텍스트는 값 변경 시에만 갱신해 GC Alloc 0 |

- **포트폴리오 데모용 스트레스 테스트 토글 (4주차, 정상 성장 경로와 분리)**: `100 / 500 / 1,500` 오브젝트 전환 + `Optimization ON/OFF` 토글로 Profiler Before/After를 라이브 캡처.

### 픽셀 아트 스프라이트 표준

| 대상 | 해상도 | 설정 | 비고 |
| --- | --- | --- | --- |
| 일반 광석 · 픽업 · 파편 | **32×32 px** | **PPU 32 · Point (no filter) · Compression None** | 단일 Sprite Atlas(`512×512` ~ `1024×1024`)로 묶어 1,500+ 개에서도 배칭·드로우 콜 부담 최소 |
| 화면 가득 희귀 광석 클로즈업 | **128×128 px** (또는 **256×256 px**) | 전용 스프라이트(클로즈업 때만 로드) · Point (no filter) · Compression None | 메인 게임플레이 Atlas를 키우지 않고 화면 가득에서도 선명 |

### 선택 · 스트레치 (MVP 아님 — Week 3~4 여유 시에만)

- **핵심 업적 5~10개** (예: 첫 100% 완주, 첫 희귀 광석 파괴, 누적 광석 1,000개 파괴)
- **완주 전용 보너스 더블 찬스 미니게임(선택형)** — 100% 완주로 얻은 **보너스 재화만** 걸고 `×2 / ×0.5` 도전. 평소 캔 광석·재화는 절대 잃지 않으며, 원할 때만 누르는 선택지(기본 스킵 가능)라 빠른 오토 런 흐름을 끊지 않습니다. 핵심 최적화·마감을 지연시키지 않는 범위에서만 진행합니다.

## 문서

- 게임 기획서(GDD): [`docs/GAME_DESIGN.md`](docs/GAME_DESIGN.md)
- AI 보조자(에이전트) 작업 기준: [`AGENTS.md`](AGENTS.md)
- 게임 개발 공동 작업 규칙 20조: [`docs/COLLAB_RULES.md`](docs/COLLAB_RULES.md)

## 아키텍처 한눈에 보기

패턴 하나로 전체를 고정하지 않고, **역할마다 가장 단순한 방식**을 골랐습니다.

| 역할 | 방식 | 왜 |
| --- | --- | --- |
| 데이터·밸런싱 | `ScriptableObject` (`OreDataSO`, `MineConfigSO`, `MineZoneSO`, `SkillNodeSO`, `FacilityUpgradeSO`) | 수치를 코드 수정 없이 에셋에서 조정. SO는 읽기 전용 설정으로만 사용하고 런타임 체력·위치는 `OreInstance`에, 재화·플레이어 XP·도감 수집량·레벨은 `SaveData`에 둔다. 광산 1곳 = `MineZoneSO` 에셋 1개 — 새 광산·전용 희귀 광석을 코드 수정 0줄로 추가 |
| 광석 런타임·시뮬레이션 | 순수 C# + 중앙 매니저 (`OreInstance`, `OreSpatialGrid`, `OreSimulationManager`) | `OreView`는 표시만, `Update()`는 매니저 하나만 — 1,500개에서도 개별 Update·전체 스캔 없음 |
| 오브젝트 풀링 | `UnityEngine.Pool.ObjectPool<T>` (`OrePoolService`) | 광석·픽업·데미지 팝업을 재사용해 Instantiate/Destroy 스파이크와 GC 제거 |
| UI | MVP (`HudView/Presenter`, `HubTabView/Presenter`, `SettingsView/Presenter`) | View는 표시·입력 전달만, Presenter가 이벤트를 구독해 상태를 갱신 |
| 시스템 간 알림 | C# `event` | 강한 결합 없이 광석 파괴·획득·타이머를 전달, `OnDestroy`/`Dispose`에서 구독 해제 |
| 공용 서비스 | Bootstrap 참조 주입 | 전역 싱글톤 없이 `GameBootstrap` 한 곳에서 연결 |
| 저장 | JSON 파일 (`JsonSaveService`, `SettingsService`) | `Application.persistentDataPath`에 버전 있는 `SaveData` DTO 저장(보유 광석·골드, 플레이어 XP·레벨·스킬 포인트, 강화 레벨, 도감 수집량·마스터리 레벨(`oreId` 키), `isTouchOffsetEnabled` 포함), 깨진 파일은 기본값으로 처리 |

### 폴더 구조

```text
Assets/_Project/
├── Scripts/
│   ├── Core/          GameBootstrap, GameFlowController, RunTimer, AudioService, StressTestController
│   ├── Data/          OreDataSO, MasteryStatType, MineConfigSO, MineZoneSO, SkillNodeSO, FacilityUpgradeSO
│   ├── Mining/        OreInstance, OreView, OrePoolService, OreSimulationManager, OreSpatialGrid,
│   │                  MiningCursorController, OrePickupService, OrePickupView, RareOreEventController, DroneView
│   ├── Progression/   WalletService, SkillTreeService, FacilityService, OreMasteryService (+ 플레이어 레벨/스킬 포인트 담당 서비스는 Week 2 구현 시 확정)
│   ├── Save/          SaveData, JsonSaveService, SettingsService
│   └── UI/            HudView, HudPresenter, ResultPopupView, HubTabView, HubTabPresenter,
│                      SettingsView, SettingsPresenter, StressTestPanelView, EncyclopediaView, EncyclopediaPresenter
├── ScriptableObjects/ (Ores/, Zones/, Skills/, Facilities/, Config/)
├── Prefabs/ (Ores/, Pickups/, FX/, UI/)
├── Art/ · Audio/ · Scenes/ (Bootstrap.unity, Game.unity)
```

## 4주 로드맵

| 주차 | 기간 | 마일스톤 | 핵심 산출물 |
| --- | --- | --- | --- |
| Week 1 | 2026-12-30 ~ 2027-01-05 | 세팅 · 코어 데이터/풀 · 중앙 Update·공간 분할 · 원형 스윕 채굴 | `OreDataSO`(IsRareEvent · 도감 마스터리 메타데이터 포함), `MineConfigSO`, `MineZoneSO`(Stone Mine), `OrePoolService`, `OreSimulationManager`, `OreSpatialGrid`, `MiningCursorController`, `OrePickupService` (이슈 `MM-01` ~ `MM-03`) |
| Week 2 | 2027-01-06 ~ 2027-01-12 | 런 루프 · 성장 축 · 3탭 허브 · 저장/설정 | 10초 기본 런 타이머(업그레이드로 연장·상한 없음) + 결과/요약 · **한 판 고정 판·100% 완주 완주 보너스** · 런 종료 분기(허브 이동 / **오토 런 = 판 초기화 + 자동 재시작**) · **플레이어 XP·레벨·스킬 포인트**(완주 시 총 광석 XP × `×1.x`) · **맵 너비/동시 스폰 수 확장**(`3~4 → 30 → 300 → 1,500+`) · **광물 도감 데이터·계산(수동 레벨업)**, `SkillNodeSO`(폭탄 노드 포함)·`FacilityUpgradeSO`, `SettingsService`(터치 오프셋 토글)·`JsonSaveService`, HUD/허브 UI |
| Week 3 | 2027-01-13 ~ 2027-01-19 | 동료/드론 · 희귀 광석 이벤트 · 연출/밸런싱 | 자동 채굴 드론 1종(느림·약함·좁음 → 업그레이드로 개수/속도/데미지/범위, 같은 `ObjectPool<T>`·중앙 `Update`), `RareOreEventController` — **아우라 VFX + `빰!`→`웅웅` 루프 텔레그래프**, **파쇄 시** 화면 가득 클로즈업 마무리 곡괭이질 → 잭팟 버스트(광산별 전용 희귀 광석), **광물 도감 UI 탭(개별/모두 레벨업·가능 시 강조 배지)**, **Crystal Mine(Zone 2) 데이터 추가 — 코드 수정 0줄 확장 증명**, 히트스톱·셰이크·파티클·SFX, 픽셀 아트·Sprite Atlas |
| Week 4 | 2027-01-20 ~ 2027-01-30 | 프로파일링 · 빌드 · 시연 · 문서 마무리 | 스트레스 테스트 토글(`100/500/1,500` · Optimization ON/OFF), Profiler Before/After 수치, 실행 빌드, 30~60초 시연 영상, README(성능 표·트러블슈팅) · *(여유 시 선택 스트레치: 업적 5~10개, 완주 전용 더블 찬스 미니게임)* |

### 진행 상태

- [x] **Week 1** — 저장소 초기 세팅 및 협업·기획 문서 (`AGENTS.md`, `docs/COLLAB_RULES.md`, `docs/GAME_DESIGN.md`, `README.md`)
- [ ] **Week 1** — 코어 데이터·풀 → 중앙 Update·공간 분할 → 원형 스윕 채굴 *(진행 중: 이슈 `MM-01` ~ `MM-03`)*
- [ ] **Week 2** — 런 루프 · 성장 축 · 3탭 허브 · 저장/설정
- [ ] **Week 3** — 동료/드론 · 희귀 광석 이벤트 · 연출/밸런싱
- [ ] **Week 4** — 프로파일링 · 빌드 · 시연 · 문서 마무리
