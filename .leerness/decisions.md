# Decisions

## Template (예시 — 실제 결정은 아래 코드블록 밖에 추가)

```md
### YYYY-MM-DD — Decision 제목
- Decision:
- Reason:
- Alternatives:
- Impact:
```

### 2026-12-18 — Android 네이티브(Kotlin+Jetpack Compose) + .NET 9 Windows 트레이 에이전트 + 선택적 WAN Relay 3모듈 구성
- Decision: Android 네이티브(Kotlin+Jetpack Compose) + .NET 9 Windows 트레이 에이전트 + 선택적 WAN Relay 3모듈 구성
- Reason: 로컬 Android SDK(35/36.1)와 .NET 9 SDK로 즉시 APK 및 단일 exe 빌드 가능, 폰에서 원시 UDP WoL 직접 전송, LAN+WAN/Relay 모두 지원
- Alternatives:
- Impact:

### 2026-12-18 — Win32 Raw Input(WM_INPUT) 비차단 입력 감지 및 키 원문 미수집
- Decision: Win32 Raw Input(WM_INPUT) 비차단 입력 감지 및 키 원문 미수집
- Reason: 저수준 훅(WH_KEYBOARD_LL) 대비 CPU 부하와 입력 지연이 없고 키로거 오탐을 방지하며 마우스 이동/클릭/휠과 키보드 입력을 안전하게 분리 감지
- Alternatives:
- Impact:

### 2026-12-18 — 초경량 하드웨어 모니터링(GetSystemTimes + GlobalMemoryStatusEx, 구독자 존재 시 2.5초 간격, ON/OFF 토글)
- Decision: 초경량 하드웨어 모니터링(GetSystemTimes + GlobalMemoryStatusEx, 구독자 존재 시 2.5초 간격, ON/OFF 토글)
- Reason: 사용자 요구(PC 리소스 과점유 금지)에 맞춰 WMI/PerformanceCounter를 배제하고 활성 클라이언트 연결 시에만 Win32 경량 API 호출
- Alternatives:
- Impact:
---
leernessRole: decisions
readWhen:
  - 설계 결정 확인
updateWhen:
  - 중요 결정 발생
doNotStore:
  - 실제 토큰
  - 비밀번호
  - 운영 쿠키
  - 민감한 개인정보 원문
---
<!-- leerness:managed -->
# Decisions

## Template (예시 — 실제 결정은 아래 코드블록 밖에 추가)

```md
### 2026-12-18 — Decision 제목
- Decision:
- Reason:
- Alternatives:
- Impact:
```
