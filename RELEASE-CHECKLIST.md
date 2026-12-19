# Dot Studio v1.0.0 출시 점검표

현재 1.0.0-rc.1 준비 빌드이며 정식 출시를 승인하지 않았습니다.

## 필수 검증

- [x] Windows CI 빌드, 시작 smoke test, Python/Node 테스트 통과 (commit `6a5f7f2`, [run 50507159636](https://github.com/gunmin20/dot-studio/actions/runs/50507159636); 이후 코드 변경 시 재검증)
- [ ] 깨끗한 Windows 10/11 환경에서 ZIP 압축 해제 및 실행 (AI 런타임 없이)
- [ ] 펜, 지우개, 채우기, 선택, 복사, 레이어, Undo/Redo 테스트
- [ ] 프로젝트 저장/열기, 외부 MCP 동시 변경, PNG 투명도 및 정수 배율 검증
- [ ] 애니메이션 저장/열기, 재생 및 스프라이트 시트 검증
- [ ] NVIDIA GPU에서 선택적 AI 설치, 생성, 취소, 실패 복구 검증
- [x] 프로그램 MIT 라이선스 결정
- [ ] 모델/의존성 사용 조건 확인
- [ ] 배포 ZIP 및 SHA256 검증, 서명 여부와 SmartScreen 안내
- [ ] README와 사용자 설명서의 기능 및 제한 사항 일치 확인

- [x] 이전 빌드의 ZIP 무결성, 필수 파일 및 압축 해제 후 시작 테스트 통과 ([run 50507718536](https://github.com/gunmin20/dot-studio/actions/runs/50507718536)); RC 변경 후 재검증 필요

## RC 검증 기록

- [x] PR #2 최종 Windows CI 통과 ([run 50510561902](https://github.com/gunmin20/dot-studio/actions/runs/50510561902), commit `73bfb8d`). 편집 회귀 테스트, UI 상태, 기록 제한, 애니메이션 순서 및 손상 데이터 거부, 파일 생성/교체/잠금 실패 테스트 포함.
- [ ] main 병합 후 CI 및 배포 ZIP 확인 ([run 50510653479](https://github.com/gunmin20/dot-studio/actions/runs/50510653479)).

## 수동 출시 승인 절차

1. CI ZIP을 새 폴더에 풀고 AI 없이 실행한다. 100%, 125%, 150% 배율에서 도구와 사이드바를 확인한다.
2. 32×32 프로젝트에서 모든 도구, 레이어, Undo/Redo, 저장 및 재시작을 확인한다. 기존 프로젝트를 백업한 뒤 복구도 확인한다.
3. 3개 프레임을 생성하여 순서 변경, 저장, 다시 열기, 재생, PNG 시트 내보내기를 확인한다.
4. MCP 연결 및 AI 설치/생성/취소는 별도로 확인하고 실패 시 로그와 환경을 기록한다.
5. 모든 필수 항목을 확인하기 전에는 정식 버전 대신 RC로 표시한다.

## 검증 범위

자동 시작 테스트는 실제 편집 동작, 손상 파일 복구, GPU 생성 및 깨끗한 Windows 환경에서의 설치를 검증하지 않습니다. 해당 항목은 별도로 확인해야 합니다.

## 배포 방법

CI에서 생성한 DotStudio-Windows.zip 및 SHA256SUMS.txt를 검증합니다. 위 항목을 모두 확인한 뒤 GitHub Release v1.0.0에 업로드합니다. AI 모델 및 런타임은 ZIP에 포함하지 않습니다. 현재 실행 파일의 코드 서명 여부는 검증되지 않았습니다.
