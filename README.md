# WakeUpPC

휴대폰(Android 네이티브 앱)에서 꺼져 있는 Windows PC를 원격으로 켜고(**Wake-on-LAN**), 켜져 있는 PC의 **마우스(이동·클릭·휠)·키보드 실시간 입력 상태(키 원문 미수집)**, 유휴(Idle) 시간, 화면 잠금 여부, **초경량 CPU/RAM 사용률(ON/OFF 토글)**을 실시간으로 확인하며, 휴대폰에서 **PC 화면을 즉시 잠금** 상태로 전환할 수 있는 통합 프로젝트입니다.

## 구성 요소

1. **Windows PC 트레이 에이전트 (`pc-agent/src/WakeUpPc.Agent`, .NET 9)**
   - **Win32 Raw Input (`WM_INPUT`)** 기반 비차단 입력 감지: 마우스 이동·클릭·휠과 키보드 입력 발생 여부/초당 빈도만 실시간 감지하며, 키 문자·가상 키코드는 절대 읽거나 저장하지 않습니다.
   - **초경량 하드웨어 모니터링**: WMI/PerformanceCounter를 쓰지 않고 Win32 `GetSystemTimes` + `GlobalMemoryStatusEx`만 사용하며, 모바일 앱이나 상태 창이 열려 있을 때만 2.5초 간격으로 샘플링합니다. 트레이 메뉴에서 즉시 끌 수 있습니다(OFF 시 리소스 0%).
   - **원격 즉시 잠금 (`LockWorkStation`)**: 상수 시간 토큰 검증(`Authorization: Bearer <token>`)을 통과한 요청만 실행합니다.
   - **LAN 자동 탐색 응답 (UDP 48721)** 및 **QR 코드 연동**(외부 패키지 없이 자체 생성) · 페어링 코드(`wakeuppc://pair?...`) 원클릭 복사.
   - **외부망 지원**: 선택적 `RelayUrl` 입력 시 아웃바운드 WebSocket으로 외부 중계 서버에 자동 연결합니다.

2. **선택적 외부망 Relay 서버 (`pc-agent/src/WakeUpPc.Relay`, .NET 9)**
   - 집 밖(LTE/5G)에서도 실시간 활동 감지와 원격 PC 잠금을 사용할 수 있도록 PC 에이전트와 Android 앱 사이를 토큰 검증 후 중계합니다.
   - 집 안 상시 구동 기기(라즈베리파이/NAS/미니PC)에 띄우고 `WAKEUPPC_ENABLE_LAN_WOL=true`로 실행하면 `POST /api/wol`을 통해 외부망에서도 LAN 브리지 WoL을 전송할 수 있습니다.

3. **Android 네이티브 앱 (`android-app/`, Kotlin + Jetpack Compose + Material 3)**
   - **PC 기기 관리(CRUD)**: 여러 대의 PC 등록·목록/상세 조회·수정·삭제, 입력값 검증, 로컬 영속 저장.
   - **간편 등록**: PC 창의 QR 코드를 앱 카메라로 스캔(몇 초), 페어링 코드 붙여넣기(QR 링크·기존 JSON 모두 지원) 또는 같은 Wi-Fi LAN 자동 탐색.
   - **원격 PC 켜기(WoL)**: 표준 102바이트 매직 패킷을 LAN 브로드캐스트, WAN DDNS/공인IP(공유기 포트포워딩), 또는 선택적 Relay 브리지로 전송.
   - **실시간 활동·하드웨어 대시보드 & PC 즉시 잠금**: 확인 다이얼로그 후 인증된 잠금 명령 전송.

## 빠른 실행 가이드

### 1) Windows PC 에이전트 실행
```powershell
# 빌드 및 실행
dotnet run --project pc-agent\src\WakeUpPc.Agent\WakeUpPc.Agent.csproj

# 또는 배포된 실행 파일 실행
.\dist\pc-agent\WakeUpPc.Agent.exe
```
- 첫 실행 시 시스템 트레이에 상주하며 상태/페어링 창이 열립니다.
- 같은 Wi-Fi 휴대폰에서 연결이 방화벽에 막히면 관리자 PowerShell에서 `.\scripts\allow-firewall.ps1`을 1회 실행하세요.
- **꺼진 PC 켜기(WoL) 사전 설정**:
  1. BIOS/UEFI에서 `Wake on PCI-E` / `Wake on LAN` / `Resume by PCI-E Device` 활성화 (ErP Ready는 비활성화)
  2. Windows 장치 관리자 → 네트워크 어댑터 속성 → 전원 관리에서 *"이 장치를 사용하여 컴퓨터의 대기 모드를 종료할 수 있음"* + *"매직 패킷만 컴퓨터의 대기 모드를 종료할 수 있음"* 체크
  3. Windows 제어판 → 전원 옵션에서 **빠른 시작 켜기** 해제 권장

### 2) Android 앱 빌드 및 설치
```powershell
cd android-app
.\gradlew.bat testDebugUnitTest assembleDebug
# 생성된 APK: android-app\app\build\outputs\apk\debug\app-debug.apk
```
USB 디버깅이 켜진 스마트폰에 설치하려면:
```powershell
adb install -r android-app\app\build\outputs\apk\debug\app-debug.apk
```

### 3) 선택적 외부망 Relay 서버 실행
```powershell
$env:WAKEUPPC_RELAY_PORT = "48722"
$env:WAKEUPPC_ENABLE_LAN_WOL = "false" # 집 안 상시 기기에서 LAN WoL 브리지 사용 시 "true"
dotnet run --project pc-agent\src\WakeUpPc.Relay\WakeUpPc.Relay.csproj
```

### 4) 테스트 실행
```powershell
# .NET 9 단위·통합 테스트
dotnet run --project pc-agent\tests\WakeUpPc.Tests\WakeUpPc.Tests.csproj

# Android JUnit 단위 테스트
cd android-app; .\gradlew.bat testDebugUnitTest
```

<!-- leerness:project-readme:start -->
## Leerness Project Harness

이 프로젝트는 Leerness v2.1.1 하네스를 사용합니다. 호스트 에이전트의 계획·검토·테스트 도구를 재사용합니다. `leerness handoff`·`leerness check`·`leerness audit`·`leerness session close`는 관련이 있거나 명시적으로 선택했거나 적용되는 현재 사용자·프로젝트 규칙이 요구할 때만 사용합니다. 완료 주장에는 실제 근거가 필요하며 명령과 쓰기는 해당 범위의 승인이 필요합니다.

### 정체성 — AI 에이전트 운영 레이어

Leerness 는 **실행기/코딩 에이전트가 아니라**, 어떤 AI 코딩 에이전트(Claude Code · Codex · Cursor · Goose 등) 위에도 얹는 **범용 운영 레이어**입니다. 5개 공통 계층을 제공합니다:

- **기억(Memory)** — 프로젝트 상태/결정/진행을 `.leerness/` 에 영속화
- **정책(Policy)** — 8단계 권한 등급 + enforce (read-only→publish), MCP 호출 게이트
- **인수인계(Handoff)** — 에이전트 간 컨텍스트 표준 전달 + `get_project_context` 1콜 온보딩
- **검증(Verification)** — 근거 기반 완료 검증으로 허위 완료 감지 (권고; CI 게이트 필수화 시 차단)
- **감사(Audit)** — drift/idempotency/secret/encoding 자동 감사 (self-heal: drift·idempotency --auto-fix, encoding --apply; secret 은 감지 전용)

AGENTS.md(정적 지침)을 **대체하지 않고 보완**합니다 — 정적 규칙은 AGENTS.md, 동적 상태·검증·인수인계는 leerness. 정체성 조회: `leerness about` (MCP `leerness_about`).

### Core Commands

```bash
leerness handoff .            # 세션 시작 컨텍스트 자동 로드
leerness status .             # 설치 상태
leerness verify .             # 필수 파일 검증
leerness audit .              # 일관성·계획-진행 정렬 감사
leerness scan secrets .       # 시크릿 패턴 스캔
leerness encoding check .     # UTF-8 / BOM / NUL / .bat 인코딩 검사
leerness lazy detect .        # 게으름 방지 자동 평가
leerness memory search "키"   # 결정/이력 검색
leerness session close .      # 세션 종료 + handoff 자동 작성
leerness update .             # 자동 버전 감지 + 마이그레이션
```

### Memory Surface CRUD (5 surfaces × add/list/drop)

```bash
# Tasks
leerness task add "T-9999 작업 제목"
leerness task list --json
# Decisions
leerness decision add "결정 제목" --reason "이유"
leerness decision list --query "키워드"
# Rules (영구 자연어 룰)
leerness rule add "매 commit마다 changelog 갱신" --trigger every-commit
leerness rule list
# Plan (milestones)
leerness plan add "M-XXXX 계획" --next "다음 단계"
leerness plan list
# Lessons (영구 교훈)
leerness lesson save "교훈 본문" --tag perf
leerness lesson list --query "키워드"
# DELETE → RESTORE
leerness memory archive list . --query "키워드"
leerness memory restore decision <date|title>
```

### MCP server (외부 AI 통합)

Leerness v2.1.1는 stdio JSON-RPC MCP server를 내장합니다 — Claude Code · Cursor · Codex CLI 등 외부 AI에 **104개 도구**를 노출:

```jsonc
// 카테고리별
// • Core: handoff / drift_check / audit / health / verify_claim / contract_verify
// • Memory READ:  task_list / decision_list / lesson_list / plan_list / rule_list / memory_status
// • Memory WRITE: task_add / decision_add / lesson_save / plan_add / rule_add
// • Memory DELETE: task_drop / decision_drop / lesson_drop / plan_remove / rule_remove
// • Skill: skill_match / skill_list / skill_search / skill_info / skill_suggest
// • Insight: lessons / brainstorm / retro / benchmark / lazy_detect
// • Workflow: session_close / agents_list / task_export / env_check / usage_stats / reuse_map / whats_new

// MCP server 실행: leerness mcp serve
// tools/list 응답: 104 도구
```

### Autonomous mode (자율 모드)

`<<autonomous-loop-dynamic>>` 신호는 적용되는 현재 규칙 안에서 범위가 정해진 개발 반복을 요청할 수 있습니다.
관련 변경과 실제 테스트를 선택합니다. 신호·테스트 통과·session close는 배포 승인이 아니며, npm 게시·Git 태그·main push·다음 라운드 예약은 해당 작업과 대상을 명시한 승인이 필요합니다.

현재 사용 중인 하네스 버전: **2.1.1**.

### 성능 가이드

- `leerness handoff .` — 필요한 프로젝트 컨텍스트 조회
- `leerness memory status --json` — 메모리 상태 조회
- `leerness task list --json` — 작업 목록 조회
- `leerness drift check --json` — 명시적으로 선택한 정합성 진단
- MCP `tools/list` — 사용 가능한 도구 목록 조회
- 실행 시간은 데이터·환경·캐시 상태에 따라 달라집니다. 필요한 명령만 선택하고 같은 조건에서 직접 측정합니다.

### 빠른 시작

```bash
# 1. 설치 (글로벌)
npm install -g leerness

# 2. 프로젝트에 하네스 설치
cd my-project && leerness init . --yes --skills recommended

# 3. 필요한 경우 컨텍스트 읽기
leerness handoff .            # 컨텍스트 자동 로드

# 4. 기록이 필요한 경우 마감 도구 선택
leerness session close .      # 9 카테고리 + 룰 검증 + 다음 라운드 추천

# 5. release 자동화 (main 자동 push 포함)
leerness release pack --close --auto-main-push
```

### Planning Files

- `.leerness/plan.md`: 전체 목표, milestone, 제외/드랍 범위
- `.leerness/progress-tracker.md`: 요청 단위 상태와 증거
- `.leerness/current-state.md`: 지금 이어서 할 작업
- `.leerness/session-handoff.md`: 다음 세션 인수인계 (자동 작성)
- `.leerness/lessons.md` / `decisions.md` / `rules.md`: 영구 메모리 (5 surface)

Last synced by Leerness v2.1.1: 2026-12-18
<!-- leerness:project-readme:end -->
