---
leernessRole: project-brief
readWhen:
  - 프로젝트 목적 확인
  - 신규 기능 판단
  - 계획 수립
updateWhen:
  - 프로젝트 목적 변경
  - 사용자/범위 변경
doNotStore:
  - 실제 토큰
  - 비밀번호
  - 운영 쿠키
  - 민감한 개인정보 원문
---
<!-- leerness:managed -->
# Project Brief

## Project
wakeuppc

## Purpose
- 휴대폰(Android 네이티브 앱)에서 꺼져 있는 Windows PC를 원격으로 켜고(Wake-on-LAN: LAN 직접 전송 + WAN DDNS/포트포워딩 및 선택적 중계 서버 지원), 켜져 있는 PC의 마우스(이동/클릭/휠)·키보드 실시간 입력 상태(키 원문 미저장), 유휴(Idle) 시간, 화면 잠금 여부, 초경량 하드웨어(CPU/메모리) 사용률을 실시간 모니터링하며, 휴대폰에서 PC를 즉시 잠금 상태로 전환할 수 있는 통합 프로그램과 앱을 개발한다.

## Users
- Windows PC를 원격으로 켜고 실시간 사용 상태(마우스/키보드 활동, 잠금 상태, 초경량 리소스)를 휴대폰으로 확인·잠금 제어하려는 개인 사용자

## Success Criteria
- Android 앱에서 PC 기기 CRUD(등록/목록·상세조회/수정/삭제)와 유효성 검증이 로컬 영속 저장소 및 테스트와 함께 동작한다.
- Android 앱이 LAN(직접 UDP 브로드캐스트) 및 WAN(DDNS/포트포워딩 또는 Relay API) 경로로 표준 102바이트 WoL 매직 패킷을 전송한다.
- Windows .NET 9 트레이 에이전트가 Win32 Raw Input(WM_INPUT)으로 마우스 이동/클릭/휠과 키보드 입력을 키 원문 저장 없이 실시간 분리 감지하고, GetSystemTimes/GlobalMemoryStatusEx 기반 초경량 하드웨어 지표(토글 가능)와 화면 잠금 상태를 WebSocket으로 송출한다.
- 휴대폰에서 인증된 요청으로 PC 화면을 즉시 잠금(LockWorkStation) 전환할 수 있다.
- .NET 단위/통합 테스트, Android 단위 테스트, PC 에이전트 빌드, Android Debug APK 빌드가 모두 실제 실행으로 통과한다.
