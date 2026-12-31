# 시안 모음 (Tools/Mockups)

게임 화면의 시안(HTML 목업)은 모두 이 폴더에만 만듭니다. 다른 폴더에 새 시안을 만들지 않습니다.

- `index.html`: 시안 목록입니다. 브라우저로 열면 모든 시안을 미리보기로 볼 수 있습니다.
- `build.py`: 목록 페이지와 PDF를 만듭니다. 새 시안을 추가하면 `build.py`의 `CATALOGUE`에도 적습니다.
  - `python Tools/Mockups/build.py all`: `index.html`, `_build/shots/`(스크린숏), `_build/mockups.pdf`
  - `python Tools/Mockups/build.py current`: 지금 게임에 들어간 시안만 모은 `_build/mockups_current.pdf` (제안 단계인 `room_` 시안은 `build.py`의 `NOT_IN_GAME`에 적습니다)
  - `_build/`는 커밋하지 않습니다.

## 분류

| 폴더 | 화면 |
|---|---|
| `01_system` | 디자인 원칙 (색의 역할, 세대별 안내) |
| `02_main` | 메인 화면, 도시 지도, 알림 |
| `03_title` | 시작 화면, 오프닝, 브리핑, 튜토리얼, 도움말 |
| `04_research` | 연구, 시설·연구 통합안 |
| `05_observe` | 관찰 (감시 화면, 관찰 파일, 동선 지도) |
| `06_pages` | 정책, 시민, 시설, 설계도, 기록 |
| `07_events` | 긴급 사건, 주민 장면, 세계연합 지시, 목표, 위기 예보 |
| `08_report` | 월간 결산, 시민 반응, 연말 판정, 결말 |
| `_shared` | 함께 쓰는 CSS·JS(`common.css`, `common.js`, `room.css`)와 그림(`img/`) |

## 파일 이름

`<세대>_<화면>[_v<번호>].html` 형식으로 짓습니다. 세대는 다음과 같습니다.

- `hud2_`: 메인 HUD v2와 페이지 v2 시기 (2026-11-27 ~ 12-18)
- `lux_`: 연구·관찰 화면 고급화 시안 (2026-12-19)
- `room_`: 관제실 (2026-12-21 ~, 지금 방향)

시안 파일은 1920×1080 크기로 만들고, Assets의 그림과 글꼴은 상대 경로(`../../../Assets/...`)로 불러옵니다. 장면이 여러 개인 시안은 `?v=`, `?s=` 같은 주소 뒤 값으로 장면을 고릅니다.

브라우저 시제품(`Tools/Art/proto/city.html`: 3D 모형의 원본, `observe.html`: 블록 관찰 시제품)은 시안이 아니므로 `Tools/Art/proto/`에 그대로 둡니다.
