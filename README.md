# FixCursor - 마우스 커서 살리기 (v1.1.1)

Windows 사용 중 마우스 커서가 갑자기 사라지거나 투명해졌을 때, **단축키 한 번** 또는 **마우스 흔들기**로 바로 복구하는 가벼운 무설치(`.exe`) 트레이 유틸리티입니다.

[![공식 블로그에서 다운로드](https://img.shields.io/badge/Download-공식%20블로그에서%20다운로드-0067C0?style=flat-square)](https://app-craft.blogspot.com/2026/12/blog-post_23.html)
[![App Craft 블로그](https://img.shields.io/badge/More%20Apps-App%20Craft-475569?style=flat-square)](https://app-craft.blogspot.com/)

<p align="center">
  <img src="assets/screenshot.png" alt="FixCursor v1.1.0 실행 화면" width="420"/>
</p>

---

## 다운로드 및 사용 방법

최신 버전 다운로드는 **App Craft 공식 블로그** 배포 글에서 받으실 수 있습니다.

1. [**공식 블로그 배포 페이지(FixCursor)**](https://app-craft.blogspot.com/2026/12/blog-post_23.html)에서 최신 `FixCursor.zip`을 다운로드합니다.
2. 압축을 푼 뒤 별도 설치 없이 **`FixCursor.exe`** 를 실행합니다.
3. 창을 닫아도 작업 표시줄 오른쪽 시스템 트레이에서 계속 대기합니다.

### 커서가 사라졌을 때 복구하는 방법
- **전역 단축키**: `Ctrl + Alt + M` (설정 창에서 원하는 조합이나 `F1`~`F12`로 변경 가능)
- **마우스 흔들기 자동 복구**: 마우스를 좌우로 빠르게 흔들면 자동 복구 (전체 화면 게임·영상 앱은 기본 제외)
- **트레이 메뉴**: 작업 표시줄 트레이 아이콘 우클릭 → **지금 커서 복구**

---

## v1.1.1 / v1.1.0 변경 내역

- **v1.1.1**: 시스템 언어(`CurrentUICulture`)에 따른 **한국어 / 영어 자동 다국어 UI** 지원 추가 (`--lang en` / `--lang ko` 수동 지정 지원), Microsoft Store용 MSIX 빌드(`build_store.ps1`, WinRT `StartupTask`) 추가
- **v1.1.0**: Windows 11 기본 유틸리티 감성에 맞춰 UI 전면 개편 (과한 그라데이션·그림자·장식 기호 제거, 단정한 체크박스와 ClearType Display 텍스트 적용, 항목별 툴팁 및 공식 블로그 중심 동선 정비)

---

## 5단계 복구 과정

1. **커서 가두기·캡처 해제** (`ReleaseCapture`, `ClipCursor(NULL)`) — 게임이나 특정 프로그램에 갇힌 커서 영역을 해제합니다.
2. **시스템 커서 다시 불러오기** (`SPI_SETCURSORS`) — 깨지거나 투명해진 커서 이미지를 Windows 기본값으로 새로 로드합니다.
3. **강력 복구 (하드웨어 커서 재초기화)** — GPU 드라이버 오류로 멈춘 하드웨어 커서 레이어를 다시 초기화합니다.
4. **주 모니터 중앙 이동 + 미세 입력** (`SetCursorPos`, `SendInput`) — 화면 밖이나 보조 모니터 구석에 빠진 커서를 중앙으로 불러오고 입력을 깨웁니다.
5. **임시 커서 복구 창 + 위치 표시 파동** — 숨겨진 커서를 기본 화살표로 노출한 뒤, 커서 주변에 짧은 원형 파동을 표시합니다.

---

## 주요 특징

- 별도 런타임 설치 없이 Windows 10/11에서 바로 실행 (Per-Monitor DPI V2 지원)
- 실시간 커서 표시 상태 및 좌표 확인
- Windows 시작 시 트레이로 자동 실행 옵션
- CLI 실행 옵션:
  - `FixCursor.exe --tray` : 창 없이 시스템 트레이로 바로 시작
  - `FixCursor.exe --recover-now` : 1회 커서 복구 및 위치 표시 후 종료
  - `FixCursor.exe --lang en` / `--lang ko` : UI 언어 수동 지정

---

## 직접 빌드하기

별도 SDK 없이 Windows 기본 `.NET Framework 4.x` 컴파일러(`csc.exe`)로 빌드됩니다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

---

## 개발자 블로그 & 다른 무료 도구

- **App Craft 블로그**: https://app-craft.blogspot.com/
- **함께 쓰면 좋은 도구**: [K-SecRemover - 은행·공공기관 보안 프로그램 정리](https://app-craft.blogspot.com/2026/12/k-secremover.html)

## 라이선스

MIT License
