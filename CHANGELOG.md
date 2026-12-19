# 변경 내역

### Editor interface improvements

- Dedicated vertical tool rail with keyboard shortcuts and tooltips.
- Centered canvas, scrollable margins and responsive toolbar height.
- Separate layer and selection panels, compact palette actions and dark menus.
- Added window resizing and canvas alignment regression checks.
- Manual Windows DPI and visual verification remains required before stable release.

## 1.0.0-rc.1 (출시 후보 준비)

- 고정 픽셀 격자, 팔레트, 레이어, 펜·지우개·채우기·스포이트 및 도형 편집.
- 브러시 크기 1~16, 타원, 선택 영역 회전, 레이어 병합.
- 가운데 버튼 캔버스 이동 및 Ctrl+휠 커서 중심 확대/축소.
- 자동 저장 백업 한 세대 및 시작 시 복구 안내.
- 애니메이션 프레임, 미리보기, 스프라이트 시트 출력.
- 선택적 로컬 AI 생성 및 MCP 연결.
- Windows 제품 아이콘, 버전 정보, MIT 라이선스.
- 자동 빌드, 회귀 테스트, ZIP 무결성 및 압축 해제 후 실행 검사.

### 알려진 제한 사항

- 실제 Windows 10/11 환경의 수동 편집 및 GPU 생성 검증은 아직 완료되지 않았습니다.
- 자동 저장 백업은 한 세대이며 MCP 외부 변경은 백업이 보장되지 않습니다.
- AI 모델 및 런타임은 별도 설치가 필요합니다.
- 코드 서명 여부 및 SmartScreen 동작은 아직 검증되지 않았습니다.

### 오류 보고

[GitHub Issues](https://github.com/gunmin20/dot-studio/issues)에 버전, Windows 버전, 재현 순서, 예상 결과, 실제 결과를 작성하세요. AI 문제는 GPU와 모델 이름을 추가하세요. 개인정보, API 키 및 비공개 프로젝트 파일은 첨부하지 마세요.
