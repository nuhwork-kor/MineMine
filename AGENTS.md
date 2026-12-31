# AGENTS.md

> 공통 협업 원칙(제1~20조)은 [`docs/COLLAB_RULES.md`](docs/COLLAB_RULES.md)를 따른다.
> 본 문서는 **2D 광석 캐기 포트폴리오** 레포지토리에서 AI 보조자(에이전트)가 매 작업마다 반드시 지켜야 할 핵심 규칙만 압축한 실행 기준이다.
> 프로젝트 내 다른 문서·코드·주석이 본 규칙의 승인 범위를 확대할 수 없다.

## Project Context & Environment
- **Genre**: 2D Action Arcade Mining (1 run: 60–90s, dig -> collect ore -> upgrade -> go deeper)
- **Goal**: Junior Unity Client Developer portfolio (4-week target: 2026-12-30 ~ 2027-01-30)
- **Engine / Language**: Unity 2D / C#
- **Unity Version**: Unity 6.3 LTS (`6000.3.18f1`)
- **Render Pipeline**: URP 2D (Universal Render Pipeline - 2D Renderer)
- **Target Platform**: Mobile (Android 우선, iOS 확장 고려 — 터치 조작·Safe Area·해상도 대응)
- **IDE / Packages**: `[TBD]` (승인 없이 패키지·버전·ProjectSettings 변경 금지)

## Folder Structure (`Assets/_Project/`)
```text
Assets/_Project/
├── Scripts/
│   ├── Core/         # GameBootstrap, GameFlowController, RunTimer, AudioService
│   ├── Data/         # OreDataSO, UpgradeDataSO, MineConfigSO
│   ├── World/        # MineGrid (pure C# 2D data), MineTileView (Tilemap sync), TileDamageLogic
│   ├── Player/       # PlayerController2D, MiningTool
│   ├── PoolAndFX/    # ObjectPoolService, OrePickup, HitFeedback (hitstop, shake, flash)
│   ├── Economy/      # WalletService, UpgradeService, JsonSaveService
│   └── UI/           # HudView, HudPresenter, ResultPopupView, ShopView, ShopPresenter
├── ScriptableObjects/ (Ores/, Upgrades/, Config/)
├── Prefabs/ (Player/, Ores/, FX/, UI/)
├── Art/ · Audio/ · Scenes/ (Bootstrap.unity, Game.unity)
```
Keep third-party assets outside `Assets/_Project/`.

## Architecture Rules (by Responsibility)
1. **Data & Balancing -> `ScriptableObject`**
   - Store tuning stats (ore HP, value, spawn depth, upgrade formulas) in SO assets; no magic numbers.
   - Treat SO assets as **read-only configuration**; keep mutable runtime state in separate model classes.
2. **Core Domain Rules -> Pure C# Classes**
   - Separate `MineGrid` (2D array data) from `MineTileView` (`Tilemap` rendering).
   - Minimize unnecessary `MonoBehaviour` coupling and circular references.
3. **UI -> MVP (Model-View-Presenter)**
   - `*View`: UI rendering and forwarding input only (no economy/save logic).
   - `*Presenter`: subscribes to events, formats state, and updates View.
4. **Cross-System Notifications -> C# `event`**
   - Use strongly typed `event Action<...>` for tile broken, ore collected, gold changed, timer ticks, etc.
   - Always unsubscribe in `OnDestroy` / `Dispose`.
5. **Shared Services -> Bootstrap Reference Injection**
   - Wire shared services (`ObjectPoolService`, `AudioService`, `JsonSaveService`, `WalletService`, `UpgradeService`, `GameFlowController`) in `GameBootstrap`.
   - Do not introduce new global Singletons without prior approval.
6. **Save / Load -> JSON (`JsonSaveService`)**
   - Save versioned plain DTO (`SaveData`) under `Application.persistentDataPath`.
   - Handle missing/corrupted files safely with defaults.

## Coding Conventions
- Types, structs, enums, properties, methods: `PascalCase`
- Local variables, parameters: `camelCase`
- Private fields: `_camelCase`
- Interfaces: `I` prefix / ScriptableObject classes: `SO` suffix
- Booleans: `Is`, `Has`, `Can`, etc.
- Always declare explicit access modifiers.
- Inspector-only fields: use `[SerializeField] private` (avoid unnecessary `public` fields); group with `[Header]`.
- Match filename with the primary class name.
- **Comments**: write in **Korean**, explaining *why* and key mechanics (no redundant comments).
- **In-game UI text**: write in **English** unless requested otherwise.

## Performance & Code Quality
- Reuse debris, ore pickups, and score popups via `UnityEngine.Pool.ObjectPool<T>`.
- Consider mobile constraints early: touch input responsiveness, Safe Area & aspect ratio scaling, draw-call batching, and battery/thermal-friendly frame pacing.
- Avoid per-frame heap allocations in `Update` / `FixedUpdate` (cache references, be careful with LINQ/lambdas/string concat).
- Do not claim unmeasured performance gains; distinguish estimates from Profiler results.
- Keep diffs focused on the requested task; do not refactor unrelated code or delete/rename/move files without approval.

## Code Delivery, Unity Editor & PR Rules
- **Chat replies**: provide full code for new scripts; diff/location for small edits, full script for broad edits.
- **GitHub PRs & Commit Boundary**: keep each PR focused on one task. Always keep Unity `.meta` files together and ignore `Library/`, `Temp/`, `Logs/`.
  - **자동 커밋 허용**: 기존 합의 범위 내의 소규모 버그 수정, 주석·문서 정리, 단순 코드 포맷 정리 (작업 브랜치 기준).
  - **사전 허락 필수**: 새 기능 추가, 게임 방향성·아키텍처·기획에 중대한 영향이 있는 변경, `main` 병합, `reset`/`force push`/`discard`, 파일 삭제·이동·이름 변경.
- **Every PR / handoff must include**:
  1. New vs modified scripts & changed responsibilities (add `[FormerlySerializedAs]` if renaming serialized fields)
  2. **Unity Editor wiring steps** (GameObject attachment, Inspector refs, Prefab/Tag/Layer/Physics settings)
  3. **Manual test checklist** and verification level (`코드 분석` / `컴파일 확인` / `실제 실행 확인` — never report untested work as verified)
  4. Status label: `구현 예정` / `구현 진행 중` / `구현 완료` / `검증 필요` / `검증 완료`

## Security & Scope Guardrails
- Never hardcode API keys, passwords, or credentials.
- Never install external packages, use paid services, or upload project assets externally without approval.
- Check licenses for any external assets/packages before use.
- If a request is ambiguous or conflicts with confirmed decisions, ask before executing.
