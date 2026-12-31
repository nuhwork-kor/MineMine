# MineMine Profiler 측정 가이드 (MM-14)

> **이 문서의 목적**: 사용자 PC의 Unity `6000.3.18f1` Profiler로 광석 수 **100 / 500 / 1,000** 조건의 성능을 측정해 `README.md`의 성능 표를 **실측값으로만** 채우기 위한 절차입니다.
> **규칙**: 측정하지 않은 수치는 어떤 표에도 적지 않습니다. 측정 전 칸은 `[측정 전]`으로 둡니다. 이 문서의 예상값은 없습니다.

현재 코드에는 스트레스 테스트 토글(`100 / 500 / 1,500` · Optimization ON/OFF)이 없습니다. 그래서 **런타임 코드를 추가하지 않고**, `MineConfig`·`OreData_Test` 에셋 값을 Inspector에서 **임시로** 바꿔 N을 만든 뒤 측정하고, 측정이 끝나면 반드시 원래 값으로 되돌립니다(7절).

---

## 1. 측정 항목 정의

| 기록 항목 | Profiler에서 읽는 곳 | 의미 |
| --- | --- | --- |
| **CPU Main Thread (ms)** | `CPU Usage` 모듈 → 선택한 프레임의 `Main Thread` 시간 | 그 프레임의 메인 스레드 작업 시간. 표에는 ms를 그대로 기록 |
| **FPS (환산)** | 계산: `1000 ÷ CPU Main Thread ms` | 참고용 환산값(ms를 우선 기록). 표에는 "환산"임을 밝힘 |
| **GC Alloc / frame (B)** | 선택한 프레임의 `GC Alloc` 합계 (`GC.Alloc` 마커) | 그 프레임의 관리 힙 할당 바이트 |
| **SetPass Calls** | `Rendering` 모듈의 `SetPass Calls Count` (또는 Game 뷰 `Stats`의 SetPass Calls로 교차 확인) | 셰이더 패스 전환 횟수 |
| **Draw Calls (Batches)** | `Rendering` 모듈의 `Draw Calls Count` (또는 Game 뷰 `Stats`의 Batches) | 드로우콜 수 |
| **`OreSimulationManager.Update` (ms)** | `CPU Usage` → `Hierarchy` 뷰의 `OreSimulationManager:Update()` 행 | 중앙 시뮬레이션 루프의 비용 (선택 기록 항목) |

---

## 2. 고정 조건 (모든 N에서 동일하게)

- **Editor**: Unity `6000.3.18f1`, Play 모드 (Development Build 아님)
- **Scene**: `Assets/_Project/Scenes/Game.unity`
- **Game 뷰**: `1920×1080` (16:9) 고정. Free Aspect로 두지 않음
- **Profiler**: `Window → Analysis → Profiler`, **Deep Profile OFF** (Profiler 툴바의 Deep Profile 체크 해제)
- **세이브**: 새 세이브 상태로 측정합니다. 기존 세이브에 드론·폭탄·스킬·시설 강화가 있으면 매 프레임 비용이 달라지므로, 세이브 파일을 백업한 뒤 지우고 시작합니다.
  - 파일명: `minemine_save.json` (`Application.persistentDataPath` 아래, `DefaultCompany/MineMine` 폴더)
  - Windows: `%USERPROFILE%\AppData\LocalLow\DefaultCompany\MineMine\minemine_save.json`
  - macOS: `~/Library/Application Support/DefaultCompany/MineMine/minemine_save.json`
  - Linux: `~/.config/unity3d/DefaultCompany/MineMine/minemine_save.json`
- **환경 고정**: 노트북 전원 연결·성능 모드, 다른 무거운 앱 종료, Unity 임포트·컴파일이 끝난 뒤 측정
- **기록 구간**: `Enter Mine`으로 런을 시작한 뒤 **약 2~3초 워밍업** → 그 다음 **300프레임** 구간에서 대표 프레임을 읽습니다(60 FPS면 5초, 30 FPS면 10초). 런이 중간에 끝나면 안 되므로 3절처럼 `Run Duration Seconds`를 임시로 60으로 둡니다.
- **표본**: 300프레임 구간의 가운데 부근에서 대표 프레임 1개를 읽고, 값이 흔들리면 구간의 시작·가운데·끝 3프레임을 읽어 **중앙값**을 기록합니다. 표에는 어느 방식을 썼는지 한 줄로 남깁니다.

---

## 3. 현재 코드의 한계와 우회 (반드시 읽기)

1. **스트레스 토글·Optimization OFF 경로가 없습니다** → Before/After(ON/OFF) 비교는 지금 측정할 수 없습니다. 이 가이드는 **현재 코드(최적화 경로만 존재)의 N별 절대 수치**를 측정합니다.
2. **정상 성장 상한은 54개**입니다 — `MineConfig.DefaultOreCount` 4 + `Facility_spawn_expansion`(Mine Expansion Lv0~5, 레벨당 +10). 그래서 100 / 500 / 1,000은 `MineConfig`를 임시로 바꿔 만듭니다.
3. **한 판 고정 판(리스폰 없음)** 이라 채굴하면 N이 줄어듭니다 → "채굴 중" 측정은 `OreData_Test`의 `Max Hp`를 임시로 크게(99999) 두어 측정 구간 동안 N이 유지되게 합니다. 이 조건은 파괴·풀 반환 churn과 `OreBroken` 이벤트 비용을 **포함하지 않습니다**(표의 비고에 명시).
4. **희귀 광석 이벤트 차단**: `Rare Ore Event Chance Per Run`을 0으로 두어 클로즈업이 끼어들지 않게 합니다.
5. **카메라**: 스폰 영역이 커지면 허브 진입 시 `GameFlowController.RefreshHubCameraZoom`이 자동으로 줌아웃합니다(별도 조작 불필요). 아래 스폰 크기는 기본과 같은 밀도(광석 1개당 약 3.75 world unit²)이고, `OreSpatialGrid`(셀 크기 2, 64칸 순환 = 축당 128 world unit) 범위 안입니다.

### N별 임시 설정 — `Assets/_Project/ScriptableObjects/Config/MineConfig.asset` (Inspector)

| Inspector 항목 | 필드 | 원래 값 | N = 100 | N = 500 | N = 1,000 |
| --- | --- | --- | --- | --- | --- |
| Default Ore Count | `_defaultOreCount` | **4** | 100 | 500 | 1000 |
| Spawn Area Width | `_spawnAreaWidth` | **5** | 26 | 58 | 82 |
| Spawn Area Height | `_spawnAreaHeight` | **3** | 14 | 32 | 46 |
| Run Duration Seconds | `_runDurationSeconds` | **10** | 60 | 60 | 60 |
| Rare Ore Event Chance Per Run | `_rareOreEventChancePerRun` | **0.01** | 0 | 0 | 0 |
| Base Tick Damage | `_baseTickDamage` | 1 | 1 (그대로) | 1 (그대로) | 1 (그대로) |

### "채굴 중" 측정용 — `Assets/_Project/ScriptableObjects/Ores/OreData_Test.asset` (Inspector)

| Inspector 항목 | 필드 | 원래 값 | 측정 중 임시 값 |
| --- | --- | --- | --- |
| Max Hp | `_maxHp` | **3** | 99999 |

> 유휴(입력 없음) 조건만 측정할 때는 `OreData_Test`를 바꾸지 않아도 됩니다. 채굴 중 조건에서만 99999로 바꿉니다.
> 광석 수가 맞게 스폰됐는지는 런 시작 직후 HUD의 남은/전체 광석 표시(예: `100 / 100`)로 확인합니다.

---

## 4. 측정 절차 (N마다 반복)

1. **Play 모드 종료 상태**에서 `MineConfig.asset`을 Inspector로 열고 3절 표의 N 값(100부터)으로 수정합니다.
2. **새 세이브 준비**: Play를 한 번도 하지 않았거나, 이전에 플레이했다면 `minemine_save.json`을 백업하고 삭제합니다. `Setup Week 1~3`·아트 툴은 이 측정에서 다시 실행하지 않아도 됩니다(이미 `Game.unity`에 배선돼 있음).
3. `Game.unity`를 열고 Game 뷰를 **1920×1080**으로 고정합니다.
4. `Window → Analysis → Profiler`를 열고 **Deep Profile OFF** 확인 → Profiler의 **Clear(기록 지우기)** 로 이전 기록을 비웁니다.
5. **Play** → 허브에서 `Enter Mine` → 런 시작.
   - **유휴 조건**: 마우스를 누르지 않고 2~3초 워밍업 → 300프레임 이상 기록될 때까지 대기.
   - **채굴 중 조건**: 먼저 2절의 `OreData_Test` `_maxHp`를 99999로 바꾼 뒤 Play → `Enter Mine` → 2~3초 워밍업 → Game 뷰 안에서 마우스 왼쪽 버튼을 **누른 채** 원을 그리며 계속 문지릅니다(광석이 깨지지 않으므로 N 유지).
6. 300프레임 구간(워밍업 이후)이 Profiler에 기록되면 Play를 정지합니다.
7. Profiler에서 대표 프레임을 골라 5절 방식으로 값을 읽어 결과 표(6절)에 적습니다.
8. 같은 N에서 유휴/채굴 중을 각각 측정한 뒤, 다음 N으로 넘어가 1~7을 반복합니다.
9. 모든 N 측정이 끝나면 **7절 원복**을 반드시 수행합니다.

선택: 캡처를 증거로 남기려면 Profiler 창의 저장(Save)으로 `.data`를, 화면 캡처를 이미지로 남깁니다. 파일을 커밋할지는 사용자가 정합니다.

---

## 5. Profiler에서 값 읽는 법

> Unity 6.x Profiler UI 기준입니다. 세부 표기는 마이너 버전에 따라 조금 다를 수 있으니, 화면에 보이는 같은 의미의 열/행을 찾아 읽습니다.

1. **CPU Main Thread (ms)**
   - `CPU Usage` 모듈 차트(위쪽)에서 대표 프레임 하나를 클릭합니다.
   - 아래 Details 패널을 `Hierarchy` 뷰로 바꾸고 `Main Thread`의 전체 시간(Total ms)을 읽습니다.
2. **GC Alloc / frame (B)**
   - 같은 프레임의 `Hierarchy` 뷰에서 `GC Alloc` 열의 Main Thread 합계를 읽습니다. 값이 크면 `GC.Alloc` 마커를 펼쳐 원인을 확인합니다(참고용 메모).
3. **`OreSimulationManager.Update` (ms)**
   - `Hierarchy` 뷰에서 `OreSimulationManager:Update()` 행(스크립트 마커)의 시간을 읽습니다.
4. **SetPass Calls · Draw Calls (Batches)**
   - Profiler 창의 모듈 선택(Profiler Modules)에서 `Rendering` 모듈을 추가합니다.
   - 같은 프레임의 `SetPass Calls Count`, `Draw Calls Count`를 읽습니다.
   - 교차 확인: Game 뷰 툴바의 `Stats` 오버레이에 보이는 SetPass Calls / Batches와 비슷한지 봅니다(둘이 다르면 Profiler 값을 기록하고 차이를 메모).
5. **FPS (환산)**
   - `1000 ÷ CPU Main Thread ms`로 계산해 기록합니다(예: 4.00 ms → 250 FPS 환산). Game 뷰 `Stats`의 FPS는 참고만 합니다.

### (선택) 300프레임 평균·중앙값이 필요하면

Unity 공식 **Profile Analyzer** 패키지를 설치하면(Window → Package Manager → Unity Registry → Profile Analyzer, 현재 `Packages/manifest.json`에는 없음) 캡처를 불러와 300프레임 구간의 Frame Summary(Mean/Median)와 Frame GC Allocation Summary를 바로 볼 수 있습니다. 설치·사용 여부는 선택이며, 사용했다면 결과 표 비고에 "Profile Analyzer 300프레임 평균"처럼 적어 단일 프레임 기록과 구분합니다.

---

## 6. 결과 표 템플릿 (복사해서 채우기)

`README.md`의 성능 표와 같은 형식입니다. **실측한 칸만** 채우고 나머지는 `[측정 전]`으로 둡니다.

```markdown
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
**기록 방식**: [측정 전 — 예: 대표 프레임 1개(워밍업 후 300프레임 구간 중앙) / 3프레임 중앙값 / Profile Analyzer 300프레임 평균]
**비고**: [측정 전 — 예: 채굴 중 조건은 OreData_Test Max Hp 99999로 N 고정(파괴 churn 미포함)]
```

### 측정 로그 (선택)

| 날짜 · 시각 | N | 조건 | 대표 프레임 번호 | 메모 |
| --- | --- | --- | --- | --- |
| [측정 전] | | | | |

---

## 7. 원복 체크리스트 (측정 후 필수)

- [ ] `MineConfig.asset` → `Default Ore Count` = **4**, `Run Duration Seconds` = **10**, `Rare Ore Event Chance Per Run` = **0.01**, `Spawn Area Width` = **5**, `Spawn Area Height` = **3**
- [ ] `OreData_Test.asset` → `Max Hp` = **3** (채굴 중 측정을 했다면)
- [ ] 백업한 `minemine_save.json`을 원래대로 되돌리거나, 측정용 새 세이브를 그대로 둘지 정리
- [ ] Unity에서 `File → Save Project` 후 터미널에서 변경이 남지 않았는지 확인:
  ```bash
  git status --short
  git diff -- Assets/_Project/ScriptableObjects
  ```
  위 출력이 비어 있어야 정상입니다. 실수로 값이 남았다면:
  ```bash
  git checkout -- Assets/_Project/ScriptableObjects/Config/MineConfig.asset Assets/_Project/ScriptableObjects/Ores/OreData_Test.asset
  ```
- [ ] 임시 값은 절대 커밋하지 않습니다. 커밋에는 `README.md`의 실측 수치(과 해당 캡처를 남기기로 했다면 그 파일)만 포함합니다.

---

## 8. 한계와 주의 (README에도 같은 내용을 적습니다)

- **Before/After 비교 불가**: Optimization OFF 경로·스트레스 토글이 없어 현재는 ON 경로의 절대 수치만 측정합니다. 토글 구현 후에는 그 경로로 다시 측정합니다.
- **"채굴 중" 조건의 범위**: `Max Hp` 99999로 N을 고정하므로 틱 데미지·하이라이트 갱신·`QueryCircle`·`OreDamaged` 이벤트는 측정되지만, 광석 파괴·풀 반환·`OreBroken` 이벤트는 포함되지 않습니다.
- **Editor 수치**: Editor Profiler는 Editor 오버헤드를 포함하므로 빌드·실기기 절대 수치가 아닙니다. 같은 조건끼리의 추세 비교용으로 읽습니다.
- **Sprite Atlas 미구현**: 배칭·SetPass Calls는 예상하지 말고 측정 결과만 기록합니다.
- **수치 날조 금지**: 측정하지 않은 칸은 `[측정 전]`으로 유지합니다. 예상값·추정값을 실측처럼 쓰지 않습니다.
