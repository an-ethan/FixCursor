# FixCursor Microsoft Store 제출 가이드 (v1.1.0)

## 1. 사전 준비 (최초 1회)
1. [Microsoft Store 개발자 등록(무료)](https://storedeveloper.microsoft.com) 또는 [Partner Center](https://partner.microsoft.com/dashboard/apps-and-games/overview)에 Microsoft 계정으로 로그인합니다.
2. **새 제품 만들기(Create a new app)**에서 앱 이름 `FixCursor - 마우스 커서 살리기` (또는 `FixCursor`)를 예약합니다.
3. 앱이 생성되면 **제품 관리 → 제품 ID (Product identity)** 화면에서 아래 3개 값을 확인합니다.
   - `Package/Identity/Name` (예: `12345AppCraft.FixCursor`)
   - `Package/Identity/Publisher` (예: `CN=XXXXXXXX-XXXX-XXXX-XXXX-XXXXXXXXXXXX`)
   - `Package/Properties/PublisherDisplayName` (예: `App Craft`)

## 2. Partner Center 전용 ID로 최종 MSIX 재패키징
확인한 값을 넣어 아래 한 줄만 실행하면 Microsoft Store 서명·심사에 바로 업로드 가능한 `.msix`가 생성됩니다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build_store.ps1 `
  -PackageName "여기에_PackageName" `
  -Publisher "CN=여기에_Publisher_GUID" `
  -PublisherDisplayName "여기에_PublisherDisplayName" `
  -Version "1.1.0.0"
```

출력 파일: `dist\FixCursor_Store_1.1.0.0.msix` (Microsoft Store 제출 시 별도 로컬 서명 불필요 — Microsoft가 무료 자동 서명)

---

## 3. 스토어 등록 정보 (복사해서 바로 붙여넣기)

### 기본 속성
- **카테고리**: 유틸리티 및 도구 (`Utilities & tools`)
- **가격**: 무료 (`Free`)
- **연령 등급 (IARC)**: 전체 이용가 (폭력·선정성·사용자 생성 콘텐츠·결제·데이터 수집 없음)
- **개인정보처리방침 URL**: `https://app-craft.blogspot.com/2026/12/blog-post_23.html` *(또는 개인정보 수집 없음 체크)*

### 한국어 스토어 설명 (`ko-KR`)
- **짧은 설명**:
  > 사라진 마우스 커서를 단축키 한 번이나 마우스 흔들기로 바로 되살리는 가벼운 트레이 유틸리티
- **설명**:
  > Windows 사용 중 전체 화면 게임·영상 종료, 듀얼 모니터 전환, 절전 모드 복귀, 그래픽 드라이버 오류 등으로 마우스 커서가 갑자기 사라지거나 투명해졌을 때 재부팅 없이 즉시 복구하는 유틸리티입니다.
  >
  > [주요 기능]
  > - 전역 단축키 복구: 기본 Ctrl + Alt + M (원하는 키 조합이나 F1~F12로 변경 가능)
  > - 마우스 흔들기 자동 복구: 단축키가 기억나지 않을 때 마우스를 좌우로 빠르게 흔들어 복구 (전체 화면 게임·영상 앱은 기본 제외)
  > - 5단계 통합 복구: 커서 가두기 해제(ClipCursor), 시스템 커서 다시 불러오기, 하드웨어 커서 재초기화(강력 복구), 주 모니터 중앙 이동, 원형 위치 표시 파동
  > - 시스템 트레이 상주 및 Windows 시작 시 자동 실행(Windows 시작 프로그램 연동)
  > - 오프라인 단독 동작, 개인정보 수집 및 광고 없음

### 영문 스토어 설명 (`en-US`, 선택)
- **Short description**:
  > Instantly recover a vanished or invisible Windows mouse cursor with one hotkey or a quick mouse shake.
- **Description**:
  > FixCursor is a lightweight Windows tray utility that brings back a disappeared, stuck, or transparent mouse cursor without rebooting. Trigger a 5-step cursor recovery anytime via global hotkey (default Ctrl + Alt + M) or by shaking the mouse (automatically paused for fullscreen games and videos). Works completely offline with no ads or data collection.

### 심사자 참고 메모 (Notes for certification — `runFullTrust` 소명, 필수)
```text
FixCursor is a lightweight desktop utility that recovers an invisible, stuck, or trapped Windows mouse cursor.

Reason for runFullTrust:
1. Registers a user-configurable global hotkey (RegisterHotKey) so the user can recover a missing cursor from any application.
2. Uses standard Win32 cursor and input APIs (ClipCursor, ReleaseCapture, SystemParametersInfo with SPI_SETCURSORS / SPI_SETMOUSETRAILS, SetCursorPos, SendInput) solely to release trapped cursors and refresh the Windows cursor layer when the user triggers recovery or shakes the mouse.
3. Startup launch is implemented strictly via the standard MSIX windows.startupTask extension and StartupTask API, respecting Windows Settings / Task Manager controls.
4. No administrator elevation is requested (asInvoker), no external executables are downloaded, and no personal data is collected.
```

### 업로드할 이미지 에셋
- **스토어 아이콘 (300×300)**: `store\listing\StoreIcon_300x300.png`
- **데스크톱 스크린샷 (1366×768 권장)**: `store\listing\StoreScreenshot_Desktop_1366x768.png`
- **앱 창 원본 스크린샷**: `store\listing\StoreScreenshot_ko.png`
