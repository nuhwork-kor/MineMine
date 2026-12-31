# MineMine

> 2D 액션 아케이드 채굴 게임 — 제한 시간 안에 땅을 파고 광석을 캐는 모바일 게임
> 신입 Unity 클라이언트 개발자 포트폴리오 (2026-12-30 ~ 2027-01-30)

## 개요

| 항목 | 내용 |
| --- | --- |
| 장르 | 2D Action Arcade Mining (1판 60~90초: 파기 → 광석 획득 → 강화 → 더 깊이) |
| 플랫폼 | Mobile (Android 우선, iOS 확장 고려) — 터치 조작 · Safe Area · 해상도 대응 |
| 기간 | 2026-12-30 ~ 2027-01-30 (4주) |
| 목표 | 취업 포트폴리오용 완성작 — 핵심 구조를 직접 설명할 수 있는 수준의 설계 |

## 개발 환경

| 구분 | 내용 |
| --- | --- |
| Engine | Unity 6.3 LTS (`6000.3.18f1`) |
| Render | Universal Render Pipeline (URP) 17.3.0 — 2D Renderer |
| Language | C# |
| Input | Input System 1.19.0 (New Input System 전용, `activeInputHandler: 1`) |
| Tilemap | Unity 2D Tilemap 1.0.0 |

## 아키텍처 한눈에 보기

패턴 하나로 전체를 고정하지 않고, **역할마다 가장 단순한 방식**을 골랐습니다.

| 역할 | 방식 | 왜 |
| --- | --- | --- |
| 데이터·밸런싱 | `ScriptableObject` | 수치를 코드 수정 없이 에셋에서 조정. SO는 읽기 전용 설정으로만 사용하고 런타임 상태는 별도 모델에 둔다 |
| 핵심 규칙 | 순수 C# 클래스 | `MineGrid`(2D 배열 데이터)와 `MineTileView`(Tilemap 렌더링) 분리 → 씬 없이 규칙을 테스트하고 재사용 |
| UI | MVP | View는 표시·입력 전달만, Presenter가 이벤트를 구독해 상태를 갱신 |
| 시스템 간 알림 | C# `event` | 강한 결합 없이 타일 파괴·골드 변화·타이머를 전달, `OnDestroy`/`Dispose`에서 구독 해제 |
| 공용 서비스 | Bootstrap 참조 주입 | 전역 싱글톤 없이 `GameBootstrap` 한 곳에서 연결 |
| 저장 | JSON 파일 | `Application.persistentDataPath`에 버전 있는 `SaveData` DTO 저장, 깨진 파일은 기본값으로 처리 |

- AI 보조자(에이전트) 작업 기준: [`AGENTS.md`](AGENTS.md)
- 게임 개발 공동 작업 규칙 20조: [`docs/COLLAB_RULES.md`](docs/COLLAB_RULES.md)

### 폴더 구조

```text
Assets/_Project/
├── Scripts/
│   ├── Core/       GameBootstrap, GameFlowController, RunTimer, AudioService
│   ├── Data/       OreDataSO, UpgradeDataSO, MineConfigSO
│   ├── World/      MineGrid (순수 C#), MineTileView, TileDamageLogic
│   ├── Player/     PlayerController2D, MiningTool
│   ├── PoolAndFX/  ObjectPoolService, OrePickup, HitFeedback
│   ├── Economy/    WalletService, UpgradeService, JsonSaveService
│   └── UI/         HudView, HudPresenter, ResultPopupView, ShopView, ShopPresenter
├── ScriptableObjects/ (Ores/, Upgrades/, Config/)
├── Prefabs/ (Player/, Ores/, FX/, UI/)
├── Art/ · Audio/ · Scenes/
```

## 4주 로드맵

| 주차 | 기간 | 마일스톤 | 핵심 산출물 |
| --- | --- | --- | --- |
| Week 1 | 2026-12-30 ~ 2027-01-05 | 프로젝트 세팅 · 코어 루프 · 타일 파괴 | `MineGrid`, `MineTileView`, `TileDamageLogic`, `PlayerController2D`, `MiningTool` |
| Week 2 | 2027-01-06 ~ 2027-01-12 | 데이터화 · 강화 · 풀링 | 광석 SO 4~5종, 깊이별 확률 생성, 골드·강화 3종, `ObjectPool<T>` |
| Week 3 | 2027-01-13 ~ 2027-01-19 | 타격감 · UI · 밸런싱 | 히트스톱 · 카메라 셰이크 · 피격 플래시 · 파티클 · SFX, HUD/결과/상점 UI |
| Week 4 | 2027-01-20 ~ 2027-01-30 | 빌드 · 시연 · 문서 마무리 | 실행 빌드, 30~60초 시연 영상, README(성능 개선 · 트러블슈팅) |

### 진행 상태

- [x] **Week 1** — 저장소 초기 세팅 및 협업 문서 (`AGENTS.md`, `docs/COLLAB_RULES.md`, `README.md`)
- [ ] **Week 1** — 코어 루프 · 타일 파괴 구현 *(진행 중: 이슈 `MM-01` ~ `MM-03`)*
- [ ] **Week 2** — 데이터화 · 강화 · 풀링
- [ ] **Week 3** — 타격감 · UI · 밸런싱
- [ ] **Week 4** — 빌드 · 시연 · 문서 마무리
