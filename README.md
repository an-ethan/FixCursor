# FixCursor — 마우스 커서 살리기

> Windows 사용 중 마우스 커서가 갑자기 사라지거나, 투명해지거나, 구석에 갇혔을 때 **단축키 한 번** 또는 **마우스 흔들기**로 즉시 되살리는 가벼운 단일 실행 파일(`.exe`) 트레이 앱입니다.

[![Download Latest Release](https://img.shields.io/badge/Download-FixCursor%20v1.0.0-2563EB?style=for-the-badge&logo=windows)](https://github.com/an-ethan/FixCursor/releases/latest)
[![App Craft Blog](https://img.shields.io/badge/Blog-App%20Craft-06B6D4?style=for-the-badge&logo=blogger)](https://app-craft.blogspot.com/)

<p align="center">
  <img src="assets/screenshot.png" alt="FixCursor 실행 화면" width="420"/>
</p>

---

## 빠른 다운로드 및 실행

1. [**Releases 최신 버전**](https://github.com/an-ethan/FixCursor/releases/latest)에서 `FixCursor.zip` (또는 `FixCursor.exe`)을 다운로드합니다.
2. 별도 설치 없이 **`FixCursor.exe`** 를 바로 실행합니다.
3. 창을 닫아도 작업 표시줄 오른쪽 **시스템 트레이**에서 조용히 대기합니다.

### 커서가 사라졌을 때 되살리는 3가지 방법
- **전역 단축키**: `Ctrl + Alt + M` *(설정 창에서 원하는 키 조합으로 자유롭게 변경 가능)*
- **마우스 흔들기 자동 복구**: 마우스를 좌우로 빠르게 흔들면 자동 복구 *(전체 화면 게임·동영상 앱은 자동 제외)*
- **트레이 메뉴**: 작업 표시줄 트레이 아이콘 우클릭 → **지금 커서 되살리기**

---

## 왜 커서가 다시 살아나나요? (5단계 복구 엔진)

Windows에서 커서가 보이지 않는 주요 원인을 한 번에 해결하도록 순차 실행합니다.

1. **커서 가두기·캡처 해제** (`ReleaseCapture`, `ClipCursor(NULL)`) — 게임이나 프로그램에 갇힌 커서 영역을 즉시 해제합니다.
2. **시스템 커서 강제 리로드** (`SPI_SETCURSORS`) — 깨지거나 투명해진 커서 이미지를 Windows 기본값으로 새로 불러옵니다.
3. **강력 복구 (하드웨어 커서 재초기화)** — GPU 드라이버(NVIDIA/AMD/Intel) 오류로 하드웨어 커서 레이어가 멈춘 경우, DWM 커서 렌더링을 강제로 재초기화합니다.
4. **주 모니터 중앙 이동 + 미세 입력** (`SetCursorPos`, `SendInput`) — 멀티 모니터 구석이나 화면 밖에 빠진 커서를 주 모니터 정중앙으로 불러오고 입력을 깨웁니다.
5. **임시 커서 복구 창 + 위치 핑 효과** — 다른 앱이 숨긴 커서를 기본 화살표로 강제 노출한 뒤, 커서 주변에 원형 레이더 파동을 띄워 한눈에 찾게 합니다.

---

## 주요 기능

- **가벼운 단일 `.exe`**: 별도 런타임 설치 없이 Windows 10/11에서 바로 실행 (Per-Monitor DPI V2 지원)
- **실시간 커서 상태 확인**: 현재 커서 표시/숨김 상태와 좌표를 실시간으로 확인
- **Windows 시작 시 트레이로 자동 실행**: 원클릭 토글로 PC 부팅 시 조용히 백그라운드 대기
- **CLI 실행 옵션**:
  - `FixCursor.exe --tray` : 창 없이 시스템 트레이로 바로 시작
  - `FixCursor.exe --recover-now` : 즉시 1회 커서 복구 및 핑 표시 후 자동 종료

---

## 직접 빌드하기

별도의 SDK 설치 없이 Windows 기본 내장 `.NET Framework 4.x` 컴파일러(`csc.exe`)만으로 빌드됩니다.

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

---

## 개발자 블로그 & 다른 무료 앱

- **App Craft 블로그**: https://app-craft.blogspot.com/
- **함께 쓰면 좋은 앱**: [K-SecRemover — 한국 은행·공공기관 설치형 보안 프로그램 정리기](https://app-craft.blogspot.com/2026/12/k-secremover.html)

## 라이선스

MIT License
