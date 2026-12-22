# AEGIS — Game Integrity Monitor

**Unity 기반 게임 재화 무결성 검사 및 변조 탐지 프로토타입**

![Unity](https://img.shields.io/badge/Unity-6000.2.13f1-222c3d)
![CSharp](https://img.shields.io/badge/C%23-Programming-00988d)
![Tests](https://img.shields.io/badge/Tests-20%2F20%20PASS-2d976c)
![Windows](https://img.shields.io/badge/Build-Windows%20x64-345b8f)

AEGIS는 클라이언트 재화의 비정상적인 변경을 감지하고, 검증 실패 시 추가 획득을 차단하는 개인 보안 실습 프로젝트입니다. 기존 시연용 로직을 개선하여 **무결성 검사 → 상태 판단 → 안전한 대응 → 보안 이벤트 기록 → 실시간 모니터링**을 하나의 흐름으로 연결했습니다.

## 실행 화면

| 정상 상태 (NORMAL) | 변조 감지 상태 (TAMPER_DETECTED) |
| --- | --- |
| ![정상 상태 — 실제 Unity 화면](docs/images/normal.webp) | ![변조 감지 — 실제 Unity 화면](docs/images/tamper-detected.webp) |
| 재화 300, 미끼 값 300, 입력 허용 | 관찰값 9999 감지, 미끼 값 300으로 복구, 입력 차단 |

위 이미지는 자체 Unity 프로젝트에서 Inspector로 미끼 값을 변경한 통제 실험의 실제 실행 화면입니다.

## 프로젝트 배경 및 개선 목표

초기 구현에서는 무결성 검증 실패 시 `0`을 반환해 정상 재화와 실패를 구분할 수 없었습니다. 또한 변조 감지 이후 입력을 계속 처리할 가능성과 정수 연산 경계, 구조화된 이벤트 기록의 부재를 확인했습니다.

| 초기 구현 (소스 정적 분석) | 개선된 구현 |
| --- | --- |
| 정상 값 0과 무결성 실패 혼동 | `TryGetValue`로 검증 성공 여부와 값 분리 |
| 미초기화 구조체가 정상처럼 처리 | 초기화 여부 및 내부 일관성 검증 |
| 검증 실패 후 추가 재화 획득 가능 | Fail-Closed 기반 상태 유지 및 입력 차단 |
| 정수 오버플로 정책 미정 | 허용 범위 검사 및 증가량 제한 |
| Console 중심 경고 | 세션·UTC·관찰값·대응을 포함한 JSONL |
| 단순 재화 및 경고 표시 | 실시간 보안 모니터링 UI |

초기 구현과의 비교는 원본 코드의 정적 분석이며, 이전 버전을 다시 실행한 비교 실험은 아닙니다.

## 주요 기능

- **메모리 난독화 및 일관성 검사**: `SafeInt`에 XOR 난독화, 비교값, 초기화 여부와 경계값 검증을 적용합니다.
- **미끼 변수 기반 탐지**: 검증된 재화와 미끼 재화를 비교하고, 미끼가 불일치할 때 관찰값을 확보한 후 검증된 값으로 복구합니다.
- **Fail-Closed 대응**: 무결성 실패와 미끼 불일치를 구분하여 세션 내 추가 입력을 차단합니다. 실제 값 검증에 실패한 경우 해당 값으로 복구하지 않습니다.
- **구조화된 보안 로깅**: 이벤트 ID, UTC, 세션, 유형, 심각도, 재화 값 및 대응을 JSONL로 기록합니다. 저장 예외는 보안 상태 판단과 분리합니다.
- **보안 대시보드**: 검증된 재화, 미끼 값, 보안 상태, 세션 이벤트 수, 입력 허용 및 마지막 이벤트 저장 결과를 표시합니다.

## 시스템 아키텍처

```mermaid
flowchart TD
    UI["Unity / EarnButton"] --> GM["GameManager<br/>Update · OnClickEarn"]
    GM --> SI["SafeInt.TryGetValue"]
    SI --> V{"데이터 검증 성공?"}
    V -->|실패| F["INTEGRITY_FAILED<br/>획득·복구 차단"]
    V -->|성공| M{"미끼 값 일치?"}
    M -->|불일치| T["TAMPER_DETECTED<br/>관찰값 보존 · 미끼 복구 · 입력 차단"]
    M -->|일치| N["NORMAL<br/>획득 요청 시 범위 검사 후 처리"]
    N -->|오버플로| W["OVERFLOW_BLOCKED / WARNING"]
    F --> E["SecurityEvent"]
    T --> E
    W --> E
    E --> L["SecurityEventLogger<br/>로컬 JSONL"]
    GM --> MON["SecurityMonitorUI"]
    E --> MON
    L -->|마지막 기록 결과| MON
```

| 구성 요소 | 역할 |
| --- | --- |
| [SafeInt.cs](Assets/SafeInt.cs) | 저장 데이터 난독화 및 명시적 검증 |
| [GameManager.cs](Assets/GameManager.cs) | 재화 처리·상태 전이·대응 정책 |
| [SecurityEvent.cs](Assets/SecurityEvent.cs) | 세션 이벤트 모델 및 기록 결과 |
| [SecurityEventLogger.cs](Assets/SecurityEventLogger.cs) | JSONL 직렬화 및 로컬 기록 |
| [SecurityMonitorUI.cs](Assets/SecurityMonitorUI.cs) | 보안 정보 표시 및 버튼 상태 연동 |

## 변조 탐지 및 대응 시나리오

1. 정상 상태에서 재화를 300까지 획득합니다.
2. 자체 Unity 환경의 Inspector에서 미끼 값만 9999로 변경합니다.
3. 실제 재화의 일관성을 검증하고 미끼 불일치를 탐지합니다.
4. 미끼를 300으로 복구한 후 `TAMPER_DETECTED` 상태로 전환해 추가 획득을 차단합니다.
5. 이벤트 기록 및 대시보드 경고를 확인합니다.

다음은 실제 수집된 이벤트의 핵심 필드 발췌입니다. 화면의 이벤트 ID 및 UTC와 JSONL 원본을 대조했습니다.

```json
{
  "eventType": "TAMPER_DETECTED",
  "severity": "ERROR",
  "trustedGold": 300,
  "observedGold": 9999,
  "securityState": "TAMPER_DETECTED",
  "action": "TRAP_RESTORED_AND_INPUT_BLOCKED"
}
```

## 테스트 및 검증 결과

최종 통합 테스트에서 **Edit Mode 19/19, Play Mode 1/1, 총 20/20 PASS**를 확인했습니다.

| 검증 범위 | 결과 |
| --- | --- |
| 정상 값 0, 미초기화, 음수 및 정수 경계 | PASS |
| 내부 손상·미끼 불일치 감지 및 차단 | PASS |
| 저장 실패 시 보안 상태 유지 및 중복 기록 방지 | PASS |
| JSON 파싱·이벤트 값 보존 | PASS |
| UI 상태 연동 및 실제 씬의 버튼 이벤트 연결 | PASS |
| Windows x64 빌드 | 성공 |
| Unity Inspector 기반 수동 변조 실험 | 감지·복구·차단·기록 확인 |
| Windows 실행 (1920×1080, 1280×720 요청) | 정상 UI·3회 클릭 후 300 Gold 확인 |

자동 테스트의 Play Mode 검증은 프로그램을 통한 버튼 이벤트 호출이며, Windows 빌드에서는 직접 마우스로 버튼을 눌러 확인했습니다. 실제 렌더링 해상도 및 DPI 배율은 측정하지 않았습니다. 외부 메모리 변조 도구는 미검증(NOT RUN)입니다.

개발 중 회귀 테스트가 실제 공용 로그에 테스트 이벤트를 추가한 문제를 발견해 테스트 기록 경로를 임시 폴더로 분리했습니다. 최종 회귀 테스트 전후 공용 로그 SHA-256이 일치함을 확인했습니다.

## 개발 환경 및 실행 방법

- Unity **6000.2.13f1**
- C#, UGUI 2.0.0, Input System 1.14.2, Unity Test Framework 1.6.0
- Windows x64

```bash
git clone https://github.com/chohyomin/AEGIS.git
```

1. Unity Hub에서 내려받은 프로젝트를 엽니다.
2. `Assets/Scenes/SecurityMonitorScene.unity`를 엽니다.
3. Play Mode를 시작하고 `EARN +100` 버튼으로 정상 동작을 확인합니다.
4. 통제된 자체 실습 환경에서 `GameManager`의 미끼 값을 변경해 탐지 동작을 확인할 수 있습니다.
5. Test Runner에서 Edit Mode 및 Play Mode 테스트를 실행합니다.

이벤트 로그는 `Application.persistentDataPath/security-events.jsonl`에 저장됩니다. 독립 실행 빌드가 필요한 경우 Build Profiles의 씬 목록에 `SecurityMonitorScene`을 등록하고 Windows x64 대상으로 빌드합니다. 원래의 `SampleScene`과 프로젝트 빌드 설정은 보존되어 있습니다.

## 보안 한계 및 개선 방향

- XOR 난독화와 비교값은 클라이언트 내부의 기본 일관성 검사이며 암호학적 인증이나 신뢰할 수 있는 서버 권위를 제공하지 않습니다.
- 로컬 JSONL은 수정 또는 삭제할 수 있으며, 마지막 기록 성공이 전체 기록의 무결성을 보장하지 않습니다.
- 차단 상태에서 미끼가 재변경돼도 추가 복구나 이벤트를 기록하지 않습니다. 입력 차단은 유지됩니다.
- 외부 메모리 도구 및 탐지율 검증은 수행하지 않았습니다. 향후 서버 권위형 재화 검증, 외부 로그 보존 및 탐지 범위 검증을 개선 과제로 고려합니다.

## 개발 방식

기존 Unity 기반 프로젝트를 발전시키며 보안 설계, 기능 개선, 자동화 테스트 및 실시간 모니터링 시스템을 구성했습니다. 개발 과정에서 AI 도구를 활용해 코드 구현과 검증을 보조하고, 직접 Unity 및 Windows 실행 환경에서 정상 동작과 변조 대응을 검증했습니다.

- 검증 완료: 2026.12.23
- 개인 프로젝트 (AI 개발 도구 활용)

