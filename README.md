# AEGIS — Game Integrity Monitor

Unity 기반 게임의 재화 무결성과 로컬 보안 이벤트를 모니터링하는 자체 실험 프로젝트입니다. 정상 값과 검증 실패를 구분하고, 미끼 값 불일치나 내부 검증 실패가 발생하면 재화 획득을 차단합니다.

## 환경과 실행

- Unity **6000.2.13f1**
- C#, UGUI 2.0.0, Input System 1.14.2, Unity Test Framework 1.6.0
- Unity Hub에서 프로젝트 폴더를 열고 `Assets/Scenes/SecurityMonitorScene.unity`를 연 다음 Play를 실행합니다.
- 기존 `Assets/Scenes/SampleScene.unity`도 보존되어 있습니다. 현재 빌드 설정에는 기존 씬이 등록되어 있으므로, 모니터 씬을 빌드하려면 별도로 빌드 씬을 선택해야 합니다.

## 구조

```text
SecurityMonitorScene → GameManager → SafeInt
                            └→ SecurityEvent → SecurityEventLogger → 로컬 JSONL
SecurityMonitorUI ← GameManager와 현재 세션 이벤트 상태
```

- **SafeInt**: XOR 난독화와 비교값을 이용한 일관성 검사; 정상 0과 실패를 명시적으로 구분합니다.
- **GameManager**: 재화 검증, 100 증가의 오버플로 검사, 보안 상태 전이 및 세션 재시작까지의 입력 차단을 담당합니다.
- **SecurityEvent / SecurityEventLogger**: 사건 유형·시각·세션·값·대응을 기록하고, 기록 실패가 차단 결정을 바꾸지 않게 합니다.
- **SecurityMonitorUI**: 검증된 재화, 미끼, 상태, 이벤트 수, 입력 허용 여부 및 마지막 기록 결과를 표시합니다. 검증 실패 값은 `UNVERIFIED`로 표시합니다.

`NORMAL`, `TAMPER_DETECTED`, `INTEGRITY_FAILED` 상태를 구분합니다. 오버플로 차단은 `OVERFLOW_BLOCKED` 경고로 기록하며 공격으로 단정하지 않습니다. 정상 실제 값과 미끼만 불일치하면 복구 전 미끼 값을 이벤트에 남기고 검증된 값으로 미끼를 복구합니다.

## 검증 범위

- Phase 4 격리 프로젝트: **Edit Mode 19/19, Play Mode 1/1 PASS — 총 20/20**. 정상·경계값, 미초기화와 내부 손상, 상태 차단, 이벤트 JSON 및 저장 실패, UI 연동을 검사했습니다.
- Play Mode 자동 테스트는 씬 연결, 버튼 이벤트 호출, 0→300 증가 및 테스트 코드의 미끼 변경 후 차단을 검사했습니다.
- 사용자가 Unity Editor에서 Inspector 미끼 값을 300→9999로 변경해 탐지·복구·차단을 확인했고, 화면의 이벤트 ID와 UTC가 로컬 로그에 기록된 300/9999 이벤트와 일치했습니다.
- 사용자가 Windows 빌드에서 요청 해상도 1920×1080과 1280×720 각각에 대해 정상 UI와 버튼 3회 클릭 후 300 Gold를 확인했습니다. 실제 렌더링 해상도 및 DPI 배율은 측정하지 않았습니다.
- 외부 메모리 변조 도구 검증은 **NOT RUN**입니다.

## 보안 한계

클라이언트에서 실행되는 난독화와 일관성 검사는 변조 방지를 보장하지 않습니다. 로컬 JSONL 파일은 수정·삭제될 수 있고 마지막 기록 성공이 모든 과거 기록의 무결성을 뜻하지 않습니다. 차단 후 미끼가 다시 바뀌어도 추가 복구나 이벤트를 만들지 않으며 입력 차단은 유지합니다. 탐지율이나 상용 안티치트 수준의 보호를 주장하지 않습니다.

## 개발 방식

기존 Unity 기반 메모리 변조 탐지 프로젝트를 발전시켜 보안 설계, 기능 개선, 자동화 테스트 및 실시간 모니터링 시스템을 구축했습니다. 개발 과정에서 AI 도구를 활용하여 코드 구현과 검증을 보조하고, 직접 실행 환경에서 변조 탐지 및 대응 기능을 검증했습니다.
