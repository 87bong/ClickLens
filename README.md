# ClickLens

[한국어](#한국어) | [English](#english)

All-in-one **portable Windows utility (~300KB single EXE)** for presentations, lectures, screen recording, and blogging — mouse highlighter, screen annotation, ad-free capture editor, auto-clicker/macro, and floating shortcut cheat sheet.

---

## 한국어

발표, 강의, 블로그 작성을 위한 **Windows 무설치 올인원 마우스 & 캡처 도구**입니다.  
추가 라이브러리 없이 **단일 EXE 파일 하나(약 300KB, ZIP 약 130KB)**로 동작합니다.

- **최신 다운로드 & 사용 가이드 (블로그):** [ClickLens 공식 안내 글](https://blog.naver.com/10hsb04/224535565643)
- **GitHub Releases (자동 빌드 ZIP):** [최신 릴리즈 다운로드](https://github.com/87bong/ClickLens/releases/latest)
- **만든이 블로그:** [bONg 블로그](https://blog.naver.com/10hsb04)

### 미리보기

| 캡처 결과창 & 최근 캡처 목록 | 반투명 단축키 치트시트 |
|---|---|
| ![ClickLens Capture Result Editor](assets/preview_editor.png) | ![ClickLens Floating Cheat Sheet](assets/preview_cheatsheet.png) |

### 주요 기능

- **마우스 / 발표 효과**
  - 커서 강조 (채운 원 / 테두리 원, 색상·투명도·크기 조절)
  - 클릭 효과 (좌/우/휠 클릭 시 퍼지는 원)
  - 스포트라이트 (커서 주변만 밝게, 나머지 어둡게)
  - 키 입력 표시 (누른 단축키 및 타이핑 화면 표시, 마우스 클릭 포함 옵션)
  - 돋보기 (`Ctrl + 마우스 휠`로 배율 조절)
- **화면에 그리기**
  - 펜, 형광펜, 사각형, 원, 화살표, 글자, ①②③ 번호, 모자이크, 화이트보드/칠판
  - `Ctrl+Z` 되돌리기 / `Ctrl+Y` 다시실행, 그리기 화면에서 `S` 키로 영역을 바로 선택해 캡처
- **블로그용 캡처 & 광고 없는 캡처 결과창 (v1.1.0+)**
  - 영역 / 현재 창 / 전체 화면 캡처 (커서 강조 효과 & 마우스 포인터 함께 찍기 기본 ON, 설정에서 개별 ON/OFF)
  - **캡처 결과창 & 최근 캡처 목록** (최대 10~100장 메모리 보관, 종료/재부팅 시 자동 비움)
  - 목록에서 이전 캡처를 선택해 **재편집 · 원클릭 복사 · 모두 저장 / 모두 삭제**
  - 편집 도구: 펜, 형광펜, 직선, 화살표, 사각형, 원, ①②③ 번호, 텍스트, 모자이크, **자르기, 지우개(개별 삭제)**
  - **캡처별 독립 이전(`Ctrl+Z`) / 다시(`Ctrl+Y`) / 초기화** 지원
  - 클립보드 자동 복사, PNG/JPG 저장, 가로 크기 자동 리사이즈, 캡처 지연, 워터마크 자동 삽입
  - 설정 → 캡처에서 `캡처 후 동작` (결과창 열기 / 바로 저장+복사) 선택 가능
- **자동 클릭 & 매크로**
  - 좌/우/가운데 버튼, 단일/더블 클릭, 간격·반복 횟수·고정 좌표 지정
  - 마우스·키보드 동작 기록/재생, `.clmacro` 파일 저장 및 불러오기 (`Esc`로 즉시 중지)
- **반투명 단축키 치트시트 & 편의 기능 (v1.2.0)**
  - 화면에 자주 쓰는 단축키를 반투명 카드로 표시 (기본 켜짐, `×` 버튼·트레이·설정·`Ctrl+Alt+/`로 토글)
  - `설정 → 단축키` 변경 실시간 반영, 표시 항목 체크/해제, 순서 변경(▲/▼), 다크/라이트 테마, 불투명도(30~98%), 클릭 통과, 항목 클릭 실행, 드래그 이동, 한 줄 접기, 캡처 시 자동 숨김
  - 설정 창 닫기(X) 시 **트레이로 최소화 / 완전히 종료 / 매번 물어보기** 선택
  - 포터블 설정 저장 (`exe` 옆 `ClickLens.ini`, 쓰기 불가 시 `%AppData%\ClickLens`)
  - 시작 시 및 6시간마다 새 버전 자동 확인 (`version.json`) → 알림창 및 다운로드 페이지 연결

### 기본 단축키

| 기능 | 단축키 | 기능 | 단축키 |
|---|---|---|---|
| 커서 강조 | `Ctrl+Alt+H` | 화면에 그리기 | `Ctrl+Alt+D` |
| 클릭 효과 | `Ctrl+Alt+C` | 영역 캡처 | `Ctrl+Alt+A` |
| 스포트라이트 | `Ctrl+Alt+S` | 현재 창 캡처 | `Ctrl+Alt+W` |
| 키 입력 표시 | `Ctrl+Alt+K` | 전체 화면 캡처 | `Ctrl+Alt+F` |
| 돋보기 (`Ctrl+휠` 배율) | `Ctrl+Alt+M` | 캡처 결과창 (최근 목록) | `Ctrl+Alt+V` |
| 자동 클릭 시작/중지 | `Ctrl+Alt+X` | 매크로 기록 | `Ctrl+Alt+R` |
| 매크로 재생 | `Ctrl+Alt+P` | 치트시트 표시/숨김 | `Ctrl+Alt+/` |

- 자동 클릭과 매크로는 **`Esc`** 키로 언제든 즉시 중지할 수 있습니다.
- 모든 단축키는 **설정 → 단축키**에서 바꿀 수 있습니다.

### 실행 환경 및 안내

- **지원 환경:** Windows 10 / 11 (`.NET Framework 4.8` 기본 탑재, 별도 설치 불필요)
- **실행 방법:** ZIP 압축을 푼 뒤 `ClickLens.exe`를 실행하면 됩니다.
- **Windows SmartScreen 경고 안내:** 코드 서명이 없는 개인 제작 프로그램이므로 처음 실행 시 *"Windows의 PC 보호"* 창이 뜰 수 있습니다. **추가 정보 → 실행**을 누르면 정상 실행됩니다.

### 직접 빌드하기

Visual Studio / Build Tools의 Roslyn `csc.exe`가 설치되어 있으면 아래 명령으로 빌드할 수 있습니다.

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

빌드가 완료되면 `dist\ClickLens.exe`와 `dist\ClickLens_v버전.zip`이 생성됩니다.

---

## English

**ClickLens** is a lightweight, zero-dependency, ad-free **portable Windows utility (~300KB single EXE)** that combines mouse presentation effects, screen annotation, an editor-ready screenshot tool with recent capture history, an auto-clicker/macro recorder, and a customizable floating shortcut cheat sheet.

> **Note:** The application UI is currently in Korean.

- **Download Latest Release (ZIP):** [GitHub Releases](https://github.com/87bong/ClickLens/releases/latest)
- **Official Guide & Updates (Korean Blog):** [bONg Blog](https://blog.naver.com/10hsb04/224535565643)

### Key Features

- **Mouse & Presentation Effects**
  - Cursor highlighter (filled circle or ring with custom color, opacity, and radius)
  - Click ripples (distinct colors for left, right, and middle clicks)
  - Spotlight mode (dim screen, illuminate cursor area)
  - Live keystroke & mouse-click overlay display
  - Screen magnifier (`Ctrl + Mouse Wheel` to zoom)
- **On-Screen Drawing & Annotation**
  - Pen, highlighter, rectangle, ellipse, arrow, text, auto-increment numbered badges, pixelate/mosaic blur, whiteboard/blackboard mode
  - `Ctrl+Z` undo / `Ctrl+Y` redo, press `S` to immediately capture a region from the annotated screen
- **Screenshot & Ad-Free Capture Result Window**
  - Region, active window, and full-screen capture (includes cursor highlight & pointer by default; toggleable independently)
  - In-memory **Recent Captures List** (10–100 items, automatically cleared on exit/reboot)
  - Per-capture independent Undo (`Ctrl+Z`), Redo (`Ctrl+Y`), and Reset history
  - Annotation tools: pen, highlighter, line, arrow, rectangle, ellipse, numbered badge, text, mosaic, crop, and individual-shape eraser
  - Clipboard auto-copy, PNG/JPG export, max-width auto-resize, capture delay, and custom text watermark
- **Auto-Clicker & Macro Recorder**
  - Left/right/middle click, single/double click, interval, repeat count, and fixed-coordinate clicking
  - Record and replay mouse/keyboard actions with speed scaling, `.clmacro` save/load, and instant `Esc` stop
- **Floating Translucent Shortcut Cheat Sheet**
  - Always-on-top, non-activating translucent overlay synced in real time with customized hotkeys
  - Dark & light themes, adjustable opacity (30–98%), click-through mode, show/hide & reorder items, live active status dots, drag-to-move, collapse to one line, and auto-hide during captures
- **Portable & Auto-Updating**
  - Stores settings in `ClickLens.ini` next to the EXE (falls back to `%AppData%\ClickLens` if read-only)
  - Built-in update check on startup and every 6 hours via `version.json`

### Default Shortcuts

| Feature | Shortcut | Feature | Shortcut |
|---|---|---|---|
| Cursor Highlight | `Ctrl+Alt+H` | Screen Drawing | `Ctrl+Alt+D` |
| Click Effect | `Ctrl+Alt+C` | Region Capture | `Ctrl+Alt+A` |
| Spotlight | `Ctrl+Alt+S` | Active Window Capture | `Ctrl+Alt+W` |
| Keystroke Display | `Ctrl+Alt+K` | Full-Screen Capture | `Ctrl+Alt+F` |
| Magnifier (`Ctrl+Wheel`) | `Ctrl+Alt+M` | Capture Result Window | `Ctrl+Alt+V` |
| Auto-Clicker Toggle | `Ctrl+Alt+X` | Macro Record | `Ctrl+Alt+R` |
| Macro Play / Stop | `Ctrl+Alt+P` | Cheat Sheet Toggle | `Ctrl+Alt+/` |

Press **`Esc`** anytime to immediately stop an active auto-clicker or macro. All shortcuts can be customized in settings.

### Requirements & Build

- **OS:** Windows 10 / 11 (`.NET Framework 4.8` pre-installed, no additional runtime needed)
- **SmartScreen:** Because the binary is unsigned, Windows may display *"Windows protected your PC"* on first launch — click **More info → Run anyway**.
- **Build from Source** (requires Visual Studio / Build Tools with Roslyn `csc.exe`):

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Outputs `dist\ClickLens.exe` and `dist\ClickLens_v<version>.zip`.
