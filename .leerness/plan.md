---
leernessRole: plan
readWhen:
  - 작업 시작 전
  - 새 요청 접수
  - 범위 변경
  - 신규 프로젝트 감지
updateWhen:
  - 계획 추가/수정/드랍
  - milestone 변경
  - 목표 변경
doNotStore:
  - 실제 토큰
  - 비밀번호
  - 운영 쿠키
  - 민감한 개인정보 원문
---
<!-- leerness:managed -->
# Plan

## Goal
- Windows PC 원격 전원 켜기(WoL) + 실시간 마우스/키보드 활동 감지 + 초경량 하드웨어 모니터링 + 원격 즉시 화면 잠금을 제공하는 PC 에이전트(.NET 9), 선택적 WAN 중계 서버(.NET 9), Android 네이티브 앱(Kotlin + Jetpack Compose) 구축.

## Scope
- `pc-agent/src/WakeUpPc.Protocol`: 공용 프로토콜 DTO, WoL 매직 패킷 빌더, LAN 탐색 모델
- `pc-agent/src/WakeUpPc.Agent`: Windows 트레이 앱, Win32 Raw Input(마우스 이동/클릭/휠, 키보드 타이핑 — 키 내용 미저장), 초경량 CPU/RAM 샘플러(옵션 토글), 세션 잠금 감지 및 `LockWorkStation`, Kestrel HTTP/WebSocket 서버, LAN UDP 탐색 응답기, 선택적 Relay 아웃바운드 브리지
- `pc-agent/src/WakeUpPc.Relay`: 외부망(LTE/5G) 실시간 모니터링·원격 잠금·선택적 LAN WoL을 위한 경량 WebSocket/HTTP 중계 서버
- `pc-agent/tests/WakeUpPc.Tests`: xUnit 단위/통합 테스트
- `android-app`: Kotlin + Jetpack Compose + Material 3 Android 앱 (PC 기기 CRUD + 유효성 검증 + LAN 자동 탐색 + 페어링 코드 가져오기 + LAN/WAN/Relay WoL + 실시간 활동/하드웨어 대시보드 + 원격 PC 즉시 잠금 + JUnit 단위 테스트 + APK 빌드)

## Out of Scope / Dropped
| ID | Item | Reason | Date |
|---|---|---|---|
| OOS-001 | 키보드 입력 내용(문자/키코드) 기록 | 보안·프라이버시 원칙상 입력 발생 여부·빈도만 감지 | 2026-12-18 |
| OOS-002 | WMI/PerformanceCounter 기반 고부하 하드웨어 수집 | 사용자 요구(PC 리소스 점유 최소화)에 따라 Win32 경량 API 및 구독자 존재 시에만 샘플링 | 2026-12-18 |

## Milestones

### M-0001. 프로젝트 계획 정리 및 아키텍처 고정
Status: done
Progress: 100%

Tasks:
- [x] project-brief.md를 실제 프로젝트 목적에 맞게 작성
- [x] context-map.md를 실제 파일 구조에 맞게 작성
- [x] 핵심 아키텍처 결정 및 작업 항목을 Leerness에 기록

### M-0002. PC 에이전트 및 선택적 WAN 중계 서버(.NET 9) 구현
Status: done
Progress: 100%

Tasks:
- [x] WakeUpPc.Protocol 공용 모델 및 WoL 빌더 구현
- [x] WakeUpPc.Agent Windows 트레이 앱, Raw Input 감지기, 초경량 하드웨어 샘플러, 원격 잠금, WebSocket/LAN탐색/Relay 클라이언트 구현
- [x] WakeUpPc.Relay 경량 WAN 중계 서버 구현
- [x] WakeUpPc.Tests 단위·통합 테스트 작성 및 실행 검증

### M-0003. Android 네이티브 앱(Kotlin + Jetpack Compose) 구현 및 APK 빌드
Status: done
Progress: 100%

Tasks:
- [x] Android Gradle 프로젝트(Gradle 8.11.1 + Kotlin + Compose) 구성
- [x] 도메인 모델, PC 기기 CRUD 저장소, 유효성 검증, 페어링 파서 구현
- [x] WoL 전송기(LAN/WAN/Relay), LAN 자동 탐색기, 실시간 WebSocket/원격 잠금 클라이언트 구현
- [x] Compose UI (PC 목록/CRUD 편집기/실시간 모니터링/원격 잠금 다이얼로그) 구현
- [x] Android 단위 테스트 및 Debug APK 빌드 검증
