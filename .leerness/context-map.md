---
leernessRole: context-map
readWhen:
  - 관련 파일 탐색
  - 기능 구현 전
updateWhen:
  - 파일 구조 변경
doNotStore:
  - 실제 토큰
  - 비밀번호
  - 운영 쿠키
  - 민감한 개인정보 원문
---
<!-- leerness:managed -->
# Context Map

| Area | Files | Notes |
|---|---|---|
| Shared Protocol (.NET 9) | `pc-agent/src/WakeUpPc.Protocol/**` | ActivitySnapshot, HardwareMetrics, RemoteCommand, RelayEnvelope, WolPacketBuilder, TokenAuthenticator |
| Windows PC Agent (.NET 9) | `pc-agent/src/WakeUpPc.Agent/**` | Win32 Raw Input(WM_INPUT), 초경량 CPU/RAM 샘플러, 세션 잠금/LockWorkStation, Kestrel HTTP/WS 서버, LAN UDP 탐색 응답기, Relay 브리지, 트레이 UI |
| Optional WAN Relay (.NET 9) | `pc-agent/src/WakeUpPc.Relay/**` | 외부망(LTE/5G)용 WebSocket 중계 및 선택적 LAN 브리지 WoL 서버 |
| .NET Tests | `pc-agent/tests/WakeUpPc.Tests/**` | 프로토콜/상태전이/잠금/하드웨어/Relay 보안/라이브 HTTP·WS 통합 테스트 |
| Android App (Kotlin/Compose) | `android-app/app/src/main/java/com/wakeuppc/app/**` | domain(PcDevice/CRUD 검증/WoL), data(로컬 영속 CRUD/페어링 파서), network(LAN/WAN/Relay WoL, LAN 탐색, 실시간 WS/원격 잠금), ui(Compose 화면) |
| Android Unit Tests | `android-app/app/src/test/java/com/wakeuppc/app/**` | WoL 102바이트 매직 패킷, PC CRUD 영속성/검증, 페어링 JSON/URL 변환 JUnit 테스트 |
| Helper Scripts | `scripts/allow-firewall.ps1` | Windows 개인 네트워크 방화벽 허용 도우미 (TCP 48720, UDP 48721) |
