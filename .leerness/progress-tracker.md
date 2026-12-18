---
leernessRole: progress-tracker
readWhen:
  - 세션 시작
  - 세션 종료
  - 사용자 요청 상태 확인
updateWhen:
  - 작업 상태 변경
  - 검증 결과 추가
  - 사용자 요청 드랍
doNotStore:
  - 실제 토큰
  - 비밀번호
  - 운영 쿠키
  - 민감한 개인정보 원문
---
<!-- leerness:managed -->
# Progress Tracker

Status values: requested, planned, in-progress, waiting, on-hold, blocked, incomplete, done, dropped

| ID | Status | Request | Evidence | Next Action | Updated |
|---|---|---|---|---|---|
| T-0001 | done | 프로젝트 계획 정리 | .leerness/project-brief.md 및 .leerness/plan.md 작성 완료 | project-brief.md를 실제 목적으로 업데이트 | 2026-12-18 |
| T-0002 | done | PC 공용 프로토콜, Windows .NET 9 트레이 에이전트, 선택적 WAN Relay 및 xUnit 테스트 구현 | pc-agent/src/{WakeUpPc.Protocol,WakeUpPc.Agent,WakeUpPc.Relay} 및 pc-agent/tests/WakeUpPc.Tests 구현; dotnet run --project pc-agent/tests/WakeUpPc.Tests/WakeUpPc.Tests.csproj (3/3 PASS) 및 dotnet publish -c Release (dist/pc-agent/WakeUpPc.Agent.exe, dist/relay-server/WakeUpPc.Relay.exe) 통과; 미검증: 실 BIOS S5 절전 WoL 부팅 및 실 데스크톱 LockWorkStation 화면 잠금 | 다음 액션 작성 | 2026-12-18 |
| T-0003 | done | Android Kotlin/Compose 앱(PC CRUD, LAN/WAN WoL, 실시간 활동/하드웨어 대시보드, 원격 즉시 잠금) 구현 및 APK 빌드 | android-app/app/src/main/java/com/wakeuppc/app/** 및 test/** 구현; gradlew.bat testDebugUnitTest assembleDebug (8/8 JUnit PASS, BUILD SUCCESSFUL, dist/android/WakeUpPC-debug.apk 생성); 미검증: 실 Android 기기 설치 및 실 Wi-Fi/LTE 단말 간 연동(adb 연결 기기 없음) | 다음 액션 작성 | 2026-12-18 |
| T-0004 | done | PC 에이전트 및 Android 앱 UI/UX 디자인 고도화 및 QR코드 간편 연동(페어링) 구현 (Claude Fable 5.2 위임) | Claude Fable 5.2(claude-fable-5-2) 위임 완료: pc-agent/src/WakeUpPc.Protocol/{QrCodeEncoder.cs,PairingUriCodec.cs}, pc-agent/src/WakeUpPc.Agent/Tray/{DashboardControls.cs,StatusForm.cs,TrayApplicationContext.cs}, android-app/app/src/main/java/com/wakeuppc/app/{data/QrFrameDecoder.kt,data/PairingCodeParser.kt,ui/QrScannerScreen.kt,ui/Components.kt,ui/PcListScreen.kt,ui/PcMonitorScreen.kt,ui/PcEditorDialog.kt,ui/theme/Theme.kt}; 검증: dotnet test runner 4/4 PASS, gradlew testDebugUnitTest --rerun-tasks 11/11 PASS (ZXing QR 왕복 디코딩 3/3 포함), dist/pc-agent·relay-server·android/WakeUpPC-debug.apk 재빌드, 에뮬레이터/대시보드 스크린샷 육안 검수 완료; 미검증: 실 휴대폰 카메라 광학 스캔, 실 PC 연결 상태 모니터, 실 기기 클립보드 붙여넣기, 고DPI Windows 화면 | 다음 액션 작성 | 2026-12-18 |
