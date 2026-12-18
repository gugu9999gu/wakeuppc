<!-- leerness:managed -->
# Claude Code Instructions

@AGENTS.md

컨텍스트 읽기 범위(주 세션 담당자와 위임 작업자·검수자의 구분)는 AGENTS.md의 같은 절을 따른다.

Follow AGENTS.md. The main session owner may use `leerness handoff .` and `leerness session close .` as needed; these are not universal gates.

**문맥 확인**: 필요한 작업·규칙만 확인하고 자동 `drift check --auto-fix`는 실행하지 않습니다.

**완료 주장 전**: 실제 요구·검사 근거를 확인합니다. `leerness verify-claim <T-ID>`는 선택 도구입니다.

Protected files must not be deleted. Consult relevant quality rules if needed; completion requires actual evidence.

## 자연어 영구 룰
사용자가 영구 규칙 등록을 명시적으로 요청한 경우에만 leerness rule add를 사용하고, 그 외 지시는 현재 작업 맥락에 맞게 처리합니다.

자세한 매핑은 AGENTS.md의 "자연어 룰 처리" 표를 참고하세요.

검수자가 지정된 작업은 AGENTS.md의 검수 절차를 따른다.
