<img src="assets/dot-studio-icon.svg" width="96" alt="Dot Studio 아이콘">

# Dot Studio

Windows용 고정 격자 도트 편집기입니다. 로컬 이미지 모델이 그림을 생성하고, 선택한 픽셀 규격으로 변환한 결과를 미리 본 뒤 새 레이어로 적용합니다.

## 실행

현재 버전은 1.0.0-rc.1 출시 후보 빌드입니다. [Actions](https://github.com/gunmin20/dot-studio/actions)의 성공한 Windows 빌드에서 DotStudio-Windows 아티팩트를 내려받고 내부 ZIP을 모두 압축 해제한 뒤 `DotStudio.exe`를 실행하세요. 기본 편집에는 AI 런타임이나 NVIDIA GPU가 필요하지 않습니다. 정식 릴리스는 아직 검증 중입니다.

다른 컴퓨터에서 로컬 이미지 생성을 준비하려면 Windows PowerShell에서 다음을 실행합니다.

```powershell
./setup-image-engine.ps1
```

최초 설치는 Python, CUDA 지원 PyTorch, DreamShaper 8 모델을 내려받습니다. 여러 GB의 다운로드와 약 15GB 이상의 여유 공간이 필요합니다. 설치 후 이미지 생성은 로컬 GPU에서 실행됩니다. 런타임과 모델은 Git 및 배포 ZIP에 포함하지 않습니다.

기본 편집 요구 환경: Windows, .NET Framework 4.x. AI 생성에는 별도로 NVIDIA CUDA GPU가 필요합니다. 현재 구현은 RTX 5060 Laptop 8GB를 대상으로 준비했습니다. 한국어 요청 해석에는 실행 중인 Ollama와 `qwen2.5-coder:7b`가 필요합니다. 영어 요청은 Ollama 없이도 사용할 수 있습니다. MCP 연결은 Node.js 22 이상이 필요합니다.

## 그림 생성

1. **설정 · MCP**에서 캔버스 규격을 정합니다. 디테일이 필요하면 64×64 또는 128×128을 사용하세요.
2. **AI** 탭에 대상과 색상, 시점 등을 입력합니다.
3. 스프라이트는 **단색 배경 제거**를 켭니다. 배경 그림은 끕니다.
4. **그림 후보 2개 만들기**를 누릅니다. 생성 중 취소할 수 있습니다.
5. 미리보기에서 원본과 도트 변환 결과를 비교하고 후보를 선택합니다.
6. **새 레이어로 적용**을 누릅니다. 취소하면 기존 그림을 변경하지 않습니다.

원본은 512×512로 생성하고, 선택한 격자로 변환한 뒤 지정한 최대 색상 수(기본 24색)로 정리합니다. 설정 · MCP에서 최대 색상 수(2~256)와 투명도 기준(1~255, 기본 128)을 조절할 수 있습니다. 투명도 기준을 높이면 옅은 픽셀이 더 많이 제거됩니다. 원본 비율은 유지하며 남는 공간은 투명 여백으로 채웁니다. 도트의 투명도는 0 또는 255이며 출력 확대에는 정수 배율만 사용합니다. 새 색상은 기존 팔레트에 추가합니다. 생성 중 프로젝트가 변경되면 덮어쓰지 않고 적용을 거부합니다.

현재 생성은 텍스트에서 새 그림을 만드는 기능입니다. 기존 그림을 참조해 수정하는 이미지 편집 모델은 아직 연결하지 않았습니다. 단색 배경 제거는 가장자리와 연결된 흰색 또는 검은색 단색 영역을 제거하는 방식으로, 흰색 물체나 복잡한 배경에서는 수작업 보정이 필요할 수 있습니다.

## 편집 및 MCP

펜·지우개·채우기·스포이트, 팔레트, 최대 16개 레이어, 되돌리기/다시 실행, JSON 저장, PNG 내보내기를 지원합니다. 팔레트는 오른쪽 위에, 파일 버튼은 상단에 고정됩니다.

**설정 · MCP → MCP 연결 설정 복사**로 로컬 stdio MCP 설정을 얻습니다. 제공 도구는 `get_project`, `create_project`, `apply_operations`, `add_layer`, `add_palette_color`입니다. MCP는 기존 픽셀을 직접 수정하는 데 사용할 수 있습니다.

`bridge.mjs`, `local-generation.mjs`, `image-engine.py`는 실행 파일과 같은 폴더에 두세요. 이전 언어 모델 기반 도형 생성 코드는 호환성을 위해 브리지 CLI에 남아 있지만 앱의 기본 그림 생성에는 사용하지 않습니다.

## 빌드와 테스트

```powershell
./build.ps1
./runtime/python/python.exe image-engine.test.py
node --test local-generation.test.mjs bridge.test.mjs
```

`DotStudio.cs`는 편집기, `GenerationPreview.cs`는 후보 비교 화면, `image-engine.py`는 로컬 이미지 생성과 도트 변환입니다. 자동 저장은 사용자 LocalAppData의 `DotStudio/project.json`에 저장되며, `DOTSTUDIO_HOME`으로 별도 경로를 지정할 수 있습니다.

## 모델

DreamShaper 8은 Stable Diffusion 1.5 기반 모델입니다. 모델 사용에는 해당 모델의 CreativeML Open RAIL-M 조건이 적용됩니다. 모델 가중치는 이 저장소에 재배포하지 않습니다.

- [DreamShaper 8 모델 및 사용 조건](https://huggingface.co/Lykon/dreamshaper-8)
- [PyTorch](https://pytorch.org/)
- [Diffusers](https://huggingface.co/docs/diffusers/)

## 격자 변환 방식

설정 · MCP의 격자 변환에서 **영역 평균**(일반 그림)과 **최근접**(기존 도트 그림)을 선택합니다. AI 생성과 이미지 가져오기에 적용되며, 최근접은 축소 시 원본 색을 섞지 않습니다. 가져오기는 현재 팔레트로 색상을 맞추므로 최종 색상은 바뀔 수 있습니다. 투명도 기준도 가져오기에 적용됩니다. 자동 격자 감지와 위치 정렬은 아직 지원하지 않습니다.

## 고립 픽셀 제거

설정 · MCP의 **AI 보정 · 고립된 1픽셀 제거**를 켜면 AI 생성 결과에서 주변 8칸이 모두 투명한 단독 픽셀만 제거합니다. 대각선으로 이어진 선과 물체 내부 디테일은 유지합니다. 기본은 꺼짐이며, 별이나 반짝임처럼 의도된 단독 픽셀도 제거될 수 있으므로 적용 전 미리보기를 확인하세요. 이미지 가져오기에는 이 옵션이 적용되지 않습니다.


## 추가 편집 기능 (개발 빌드)

레이어 복제·삭제·이름 변경·순서 변경·병합, 대칭 그리기, 1~16픽셀 정사각형 브러시, 선·사각형·타원, 영역 선택·복사·붙여넣기·이동·반전·90도 회전을 지원합니다. 애니메이션은 프레임 캡처, 재생, 스프라이트 시트 내보내기, 별도 `.dotanim.json` 파일 및 어니언 스킨을 지원합니다. 프레임은 합성된 캡처이며 독립적인 레이어 편집 문서가 아닙니다.

## 편집 화면과 작업 기록

왼쪽 도구 모음에서 편집 도구를 선택하고 오른쪽 레이어·선택·AI·설정·애니메이션 탭을 사용합니다. 시작 및 새 프로젝트 생성 시 화면 맞춤이 적용됩니다. 팔레트에는 선택 색상과 HEX 코드가 표시되며 하단에는 작업 상태, 좌표, 캔버스 크기와 배율이 표시됩니다.

되돌리기와 다시 실행은 각각 최대 32개 기록 및 약 32MB의 UTF-16 문자열 데이터로 제한됩니다. 큰 프로젝트에서는 기록 수가 줄어들며 최신 기록 하나는 용량을 초과해도 유지합니다. 앱 종료 시 기록은 사라집니다.

## 자동 저장과 복구

편집기 자동 저장 또는 MCP를 통한 프로젝트 변경 시 직전 상태를 `project.json.bak`에 보관합니다. 설정 · MCP에서 이전 자동 저장을 복구할 수 있습니다. 시작 시 현재 파일을 읽지 못하면 백업 복구를 제안하며, 손상 원본은 별도 파일로 보존합니다. 백업은 한 세대만 유지되므로 중요한 작업은 별도 `.dot.json` 파일로 저장하세요. 편집기와 MCP가 같은 백업을 사용하므로 둘 중 어느 쪽에서든 다음 저장이 성공하면 백업이 갱신됩니다. MCP는 백업을 만들 수 없으면 프로젝트 변경을 중단합니다. 백업 교체 후 마지막 저장 단계에서 실패하면 원본은 유지되지만 백업도 현재 원본과 같아질 수 있습니다.

### Keyboard shortcuts

| Key | Tool |
| --- | --- |
| B | Pencil |
| E | Eraser |
| G | Fill |
| I | Eyedropper |
| L | Line |
| R | Rectangle |
| F | Filled rectangle |
| M | Selection |
| O | Ellipse |
| Ctrl+S | Save project |
| Ctrl+C / Ctrl+V | Copy / paste selection |
| Ctrl+Z / Ctrl+Y | Undo / redo |
| Ctrl+mouse wheel | Zoom |
| Delete / Escape | Clear pixels / deselect |

### Development builds

Windows CI compiles the editor and runs startup, editor regression, Python and Node tests. Download the `DotStudio-Windows` artifact from a successful [Actions run](https://github.com/gunmin20/dot-studio/actions). These are development builds, not validated releases. The AI runtime and model are optional and not bundled. GUI behavior still requires manual Windows testing. See [release checklist](RELEASE-CHECKLIST.md).

## 라이선스

Dot Studio 자체 소스 코드는 [MIT License](LICENSE)를 따릅니다. 외부 라이브러리, AI 모델 및 런타임에는 각각의 라이선스가 적용됩니다. 모델 가중치는 배포 ZIP에 포함하지 않습니다.

캔버스 이동: 가운데 마우스 버튼 드래그. 확대/축소: Ctrl + 마우스 휠 (커서 위치 기준).
