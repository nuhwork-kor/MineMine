# v5 연쇄 스킬 도트 VFX (`Assets/_Project/Art/Sprites/FX/Skills/`)

`MineMine` v5 곡괭이 연쇄 스킬(Proc Chain) 6종 — **균열 강타 · 연쇄 번개 · 파편 폭발 · 관통 광선 · 자동 낙석 · 공명 소용돌이** — 에 1:1 대응하는 가로 스트립 픽셀 VFX와 재활용 폭발 링입니다.
원본 제작 문서(`downloads/minemine-v5-skill-vfx/README.md`)의 임포트 설정·애니메이션·재활용 가이드만 레포용으로 요약했습니다. **코드 변경은 없습니다** — `.meta`는 Unity가 PC에서 자동 생성합니다.

## 1. 파일 목록

| 파일 | 규격 | 프레임 | 대응 스킬 · 내용 | 권장 재생 |
|---|---|---|---|---|
| `vfx_crack_ring.png` | 256×64 RGBA (4F × 64×64) | 4 | **균열 강타** — 금빛 충격파 링 + 갈색 균열 6방향이 갈라졌다 식어 사라짐 | 16 fps · 0.25초 1회 |
| `vfx_lightning_bolt.png` | 256×32 RGBA (4F × 64×32) | 4 | **연쇄 번개** — 가로로 꺾인 하늘색/백열 번개 줄기 4변형(갈래 2개씩). A→B 연결용 타일/스트레치 | 16 fps · 0.25초 루프(또는 타격당 랜덤 1F 후 0.1~0.2초) |
| `vfx_shard_burst.png` | 256×64 RGBA (4F × 64×64) | 4 | **파편 폭발** — 섬광 → 불꽃 폭발 + 암석 파편 8개 → 잔불·잔파편 소멸 | 16 fps · 0.25초 1회 |
| `vfx_crystal_beam.png` | 128×32 RGBA (2F × 64×32) | 2 | **관통 광선** — 시안/민트 수정 레이저 빔(백열 코어 + 수정 쐐기 4 + 스파클) | 10 fps · 0.2초 루프(지속 0.15~0.3초) |
| `vfx_meteor.png` | 128×64 RGBA (2F × 64×64) | 2 | **자동 낙석** — 불타는 마그마 암석(오른쪽 아래로 낙하) + 왼쪽 위 꼬리 불꽃 2프레임 | 10 fps · 0.2초 루프(낙하 동안) |
| `vfx_vortex.png` | 256×64 RGBA (4F × 64×64) | 4 | **공명 소용돌이** — 청록/보라/하늘 나선 팔 3 + 룬 6 + 점선 룬 링. 프레임당 90° 회전(4F=360°), 중심 비움 | 12 fps · 0.333초/회전(1.5초 지속 = 4.5회전) |
| `vfx_explosion_ring.png` | 128×128 RGBA (단일 프레임) | 1 | **재활용 폭발 링**(v4.6 `bomb_ring_pixel.png` 복사본) — 파편 폭발·자동 낙석 착탄용 | 스케일·알파 페이드로 연출(아래 4절) |

- 6종 모두 **가로 스트립**(왼쪽→오른쪽으로 프레임 0,1,2…)이며 피벗은 **Center (0.5, 0.5)** 기준입니다(64×64는 중심 (32,32), 64×32는 중심선 y=16).
- 안티앨리어싱 0(계단 alpha), 공통 외곽선 `#2E1B10`(불꽃 외곽 `#3B1A0E`), 6종 모두 모서리 4곳 alpha 0·프레임 밖 잘림 없음.

## 2. Unity 임포트 설정 (6개 PNG 공통)

- Texture Type: **Sprite (2D and UI)**
- Sprite Mode: **Multiple** → 슬라이스: `Grid By Cell Count` = `C: 4, R: 1` (crack / lightning / shard / vortex) 또는 `C: 2, R: 1` (beam / meteor), Pivot **Center**
- **Pixels Per Unit: 64** (64px = 1타일, 프레임 1장 = 1타일)
- **Filter Mode: Point (no filter)**
- **Compression: None**
- Generate Mip Maps: **Off** · Alpha Is Transparency: **On** · Wrap Mode: **Clamp** (타일로 이어 붙일 때만 lightning / beam은 Repeat 가능)
- sRGB (Color Texture): On · Non-Power of 2: None
- `vfx_explosion_ring.png`: Sprite Mode **Single**, 같은 PPU 64 / Point / Compression None (128px = 지름 2타일).

## 3. 애니메이션 · 배치 메모

| 클립 | 프레임 | Samples(fps) | Loop Time |
|---|---|---|---|
| `Vfx_CrackRing` | 0→1→2→3 | 16 | Off (0.25초 1회) |
| `Vfx_LightningBolt` | 0→1→2→3 (또는 랜덤 1장 고정) | 16 | On (연결 유지 중) |
| `Vfx_ShardBurst` | 0→1→2→3 | 16 | Off (0.25초 1회) |
| `Vfx_CrystalBeam` | 0→1 | 10 | On (지속 시간만큼) |
| `Vfx_Meteor` | 0→1 | 10 | On (낙하 동안) |
| `Vfx_Vortex` | 0→1→2→3 | 12 | On (1회전 0.333초) |

- SpriteRenderer: 머티리얼 `Sprites-Default`(Alpha Blend). 계단 반투명이 있으므로 **Alpha Blend** 사용(Alpha Test 금지). Sorting Order는 광석/타일보다 높게.
- `vfx_lightning_bolt.png` / `vfx_crystal_beam.png`는 **타일/스트레치 전용**입니다. 4프레임 모두 좌우 끝(x=0, x=63) 알파 프로파일이 같아 이어 붙여도 끊김이 없습니다. `Draw Mode = Tiled`(Tile Mode Continuous) 또는 `Simple` + `localScale.x = 타일 길이`, `Pixels Per Unit Multiplier = 1`.
- `vfx_crack_ring.png`: 타격 지점(광석 중심)에 1회 재생, `flipX/Y` 방향 변형, 스킬 반경에 맞춰 `localScale` 1.0~1.5.
- `vfx_vortex.png`: 중심 r<5.5px는 완전 투명(아래 광석 보임), 반지름 약 30px까지 그림 → 1.5~2타일 반경이면 `localScale` 1.5~2.0. 소용돌이 반경 내 광석들 중심에 배치.
- **`vfx_meteor.png` 오프셋**: 진행 방향은 오른쪽 아래(0.55, 0.835)이고, 운석 **본체 중심은 프레임 중심 (32, 32)에서 (+8, +9)px** 오른쪽 아래(프레임 좌표 (40, 41)px, PPU 64에서 월드 **+0.125, +0.141타일**)입니다. 착탄 지점을 맞추려면 이 offset만큼 보정하거나 본체 중심 기준으로 계산하세요. 왼쪽 아래로 떨어뜨리려면 `flipX`.
- `vfx_crystal_beam.png`: 타격 지점에서 관통 방향으로 배치, 길이는 스트레치/타일, `flipY` 상하 반전 가능.
- 프레임 전환은 `Update()`에서 직접 넘기지 말고 `PickaxeSkillService` 중앙 Tick에서 재생 시간만 누적해 Animator/`SpriteRenderer` 교체 또는 풀링 FX 오브젝트의 재생 시간으로 관리하는 방향에 맞춥니다.

## 4. `vfx_explosion_ring.png` · `sfx_bomb_explode.ogg` 재활용 가이드 (중복 제작 없음)

재활용 자산은 v4.6 폭탄 에셋(`downloads/minemine-bomb-v46/`)의 복사본이며 원본은 수정하지 않았습니다.

| 자산 | 레포 경로 | 규격 | 쓰는 곳 |
|---|---|---|---|
| 폭발 링 | `Assets/_Project/Art/Sprites/FX/Skills/vfx_explosion_ring.png` | 128×128 RGBA, PPU 64 → 지름 2타일, 중심 r38px 투명, alpha 9단계 | 파편 폭발, 자동 낙석 착탄 연출 |
| 폭발음 | `Assets/_Project/Audio/Placeholder/sfx_bomb_explode.ogg` | 0.584초, 44.1kHz 모노 OGG Vorbis (**CC0**, Luke.RUSTLTD) | 파편 폭발, 자동 낙석 착탄음 (`PlayOneShot`) |

- **파편 폭발(`vfx_shard_burst.png`)**: F0 섬광 순간 같은 위치에 `vfx_explosion_ring.png` 1회 스폰 → 0.25초 동안 `localScale` 1.4 → 1.8로 키우며 alpha 1 → 0 페이드아웃, `sfx_bomb_explode.ogg` 1회 재생. 폭발 피해 반경이 1.5타일보다 넓을 때 특히 유용.
- **자동 낙석(`vfx_meteor.png`)**: 착탄 프레임에 그 위치(운석 본체 offset (+8, +9)px 보정 후)에 `vfx_explosion_ring.png` 스폰 → 0.2초 동안 `localScale` 1.0 → 1.5 펼침 + `sfx_bomb_explode.ogg`. 낙석 AoE 반지름(타일)에 맞춰 링 `localScale = 원하는 지름(타일) / 2` (PPU 64, 128px = 2타일 기준).
- `sfx_bomb_explode.ogg` 임포트: Load Type Decompress On Load, Compression Vorbis, 모노. 짧은 원샷이라 `AudioSource.PlayOneShot`에 바로 사용 가능.
- 출처: `Luke.RUSTLTD (OpenGameArt, CC0)` — https://opengameart.org/content/bombexplosion8bit (자세한 크레딧은 `docs/CREDITS.md` 1-F).
