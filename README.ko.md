# OpenVisionLab · 2D Machine Vision Workbench

OpenVisionLab은 Windows용 2D 머신비전 프로그램입니다. 툴을 연결해 검사 순서를 정하고, 각 단계의 입력과 결과를 나란히 보면서 검출 조건을 조정할 수 있습니다.

[![Release](https://img.shields.io/github/v/release/Noah8218/OpenVisionLab?include_prereleases)](https://github.com/Noah8218/OpenVisionLab/releases)
![Windows](https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-0078D4) ![.NET](https://img.shields.io/badge/.NET-8-512BD4) [![License](https://img.shields.io/badge/license-Apache--2.0-green)](LICENSE) [![CI](https://github.com/Noah8218/OpenVisionLab/actions/workflows/ci.yml/badge.svg)](https://github.com/Noah8218/OpenVisionLab/actions/workflows/ci.yml)

[English](README.md) | 한국어

현재 버전 `v2.5.1` · [변경 이력](CHANGELOG.md)

현재 다운로드할 수 있는 Windows 실행 파일은 v2.5.0입니다.

![기판을 양쪽으로 돌려도 같은 인덕터를 찾고, 그 부품을 가리면 측정을 건너뛰는 과정](docs/assets/demo/readme-workflows/matching.gif)

**기판을 돌려도 위에서 두 번째 인덕터를 찾습니다.** 그 부품을 가리면 나머지 세 개가 보여도 밝기 측정을 건너뜁니다. 초록색 점은 템플릿의 엣지이고, 하늘색 사각형은 매칭된 위치와 각도를 보여 줍니다.

[사진과 레시피 받기](docs/assets/demo/readme-workflows/examples.zip) · `pcb-wide` 폴더에서 `PatternAlign-fixture.pipeline.xml`을 열어 보세요.

## 빠른 시작

Windows 10/11 x64 · [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0)

[Windows x64 ZIP](https://github.com/Noah8218/OpenVisionLab/releases/download/v2.5.0/OpenVisionLab-win-x64-framework-dependent.zip)을 새 폴더에 풀고 `OpenVisionLab.exe`를 실행하세요.

1. 처음 실행하면 **예제 따라 하기**를 누르세요. 나중에는 **도움말 → 예제 갤러리 → 밝은 부품 개수 확인**에서 같은 예제를 열 수 있습니다.
2. **F5**를 누르세요. 이진화 결과에서 흰색으로 남은 부분을 Blob이 찾아 **4개 · OK**로 표시합니다.
3. **Blob → ROI** 옆의 **…**를 눌러 오른쪽 경계를 세 번째와 네 번째 접점 사이로 옮기세요. **Enter**로 적용하고 **F5**를 누르면 **3개 · NG**입니다. **편집 → 실행 취소** 후 다시 실행하면 4개로 돌아옵니다.

![접점 검사에서 ROI를 좁히자 4개 OK에서 3개 NG로 바뀌고, 원래대로 돌리자 다시 OK가 되는 과정](docs/assets/demo/readme-workflows/contacts.gif)

**같은 사진인데 왜 NG가 났을까요?** 이 예제는 밝은 접점이 검사 영역 안에 정확히 4개 있어야 통과합니다. 마지막 접점이 영역 밖으로 나가면 Blob은 3개만 셉니다.

<details>
<summary>이미지와 XML을 직접 불러오려면</summary>

1. [도형 5개 이미지](https://raw.githubusercontent.com/Noah8218/OpenVisionLab/main/docs/samples/public/Contour_Shapes_Synthetic_OK.png), [도형 2개 이미지](https://raw.githubusercontent.com/Noah8218/OpenVisionLab/main/docs/samples/public/Contour_Shapes_Synthetic_Missing_NG.png), [파이프라인 XML](https://raw.githubusercontent.com/Noah8218/OpenVisionLab/main/docs/samples/public/Public_Contour_Shapes.pipeline.xml)을 따로 저장합니다. **Ctrl+N**으로 새 레시피를 만들고 **Ctrl+I**로 첫 이미지를 엽니다.
2. **파일 → 파이프라인 XML 가져오기**에서 저장한 XML을 선택하고 **F5**를 누릅니다. 첫 이미지에서는 **도형 5개 · OK**가 나옵니다. 두 번째 이미지를 열고 다시 실행하면 **도형 2개 · NG**가 나옵니다.

</details>

## 파이프라인 만들기

**F8**은 선택한 툴만, **F5**는 전체 파이프라인을 실행합니다. **Ctrl+S**를 누르면 설정과 연결을 레시피에 저장합니다.

**전체 연결**을 펼치면 각 단계가 어떤 이미지와 측정값을 사용하는지 볼 수 있습니다. 선택한 툴에 필요한 단계만 함께 실행하려면 **선행 단계와 실행**을 누르세요. 전체 판정은 **F5**로 다시 검사할 때까지 이전 결과로 표시됩니다.

툴을 두 단계 사이에 놓으면 먼저 설정 화면이 열립니다. 뒤 단계가 새 결과를 사용하려면 **다음 단계의 입력을 새 단계 출력에 연결**하는 옵션을 켜고 **Ctrl+Enter**를 누르세요. 체크하지 않으면 기존 연결을 유지합니다.

![이진화와 Blob 사이에 단계를 추가하고 입력과 출력 썸네일을 확인하는 과정](docs/assets/demo/readme-workflows/pipeline.gif)

예를 들어 **Mean**으로 측정한 평균 밝기보다 4만큼 높은 값을 **Threshold**의 임계값으로 쓰려면 **파라미터 연결 편집**에서 평균 밝기를 선택하고 4를 더하세요. 적용하기 전에 식과 단위를 확인할 수 있습니다.

## 머신비전 툴

**형상 매칭 → 정렬 → 평균 밝기**

기판 사진을 옮기고 +21°와 −19°로 회전했습니다. 검출 각도는 각각 **+20.96°**, **−19.04°**였습니다. 기판을 정렬한 뒤 같은 영역의 평균 밝기를 재면 원본은 **86.9**, 두 회전본은 **85.9**입니다. 두 번째 인덕터만 가리면 나머지 세 개가 보여도 정렬은 **NG**가 되고 밝기 측정은 건너뜁니다.

[기판·USB 실습 파일 받기](docs/assets/demo/readme-workflows/examples.zip) · 압축을 풀고 `pcb-wide` 폴더의 XML과 이미지 A, B, D, C를 차례로 실행해 보세요.

| 하려는 작업 | 사용할 툴 |
| --- | --- |
| 색이나 밝기로 영역 분리 | 이진화, HSV 범위, Lab 색차, 주변 밝기 차이 |
| 노이즈 제거와 마스크 정리 | 필터, Morphology |
| 위치와 방향 찾기 | 패턴 매칭, 형상 매칭, 특징점 매칭 |
| 개수·면적·윤곽 확인 | Blob, Contour, 에지 검출 |
| 치수 측정과 정렬 | 라인 측정, 원 측정, 회전 캘리퍼, 대응점 정합 |
| 코드 판독과 밝기 측정 | QR 코드 판독, 평균 밝기, 밝기 통계 |

## 측정과 정렬

USB 커넥터의 둥근 모서리에서 기준점을 잡으려면 어떻게 할까요? 모서리 양쪽에서 직선 구간을 찾은 다음 두 선을 연장해 만나는 점을 씁니다.

![Line Gauge가 찾은 엣지 46개와 두 회전 캘리퍼의 직선 피팅 및 교점](docs/assets/demo/readme-workflows/geometry.gif)

- **Line Gauge**로 한 변에서 엣지 46개를 검출했습니다. 피팅한 선분의 길이는 **450.01 px**입니다.
- **회전 캘리퍼 두 개**로 구한 두 직선의 교점은 **(49.469, 328.002) px**, 사이각은 **89.589°**입니다.

[측정 영상 열기 · MP4](docs/assets/demo/readme-workflows/geometry.mp4) · [같은 사진과 레시피로 실습](docs/assets/demo/readme-workflows/examples.zip)

## 이미지 분석

접점의 밝기는 어디에서 크게 바뀔까요? 뷰어의 **⋮ → 선 프로파일**을 선택하고 네 접점의 중심을 가로질러 선을 그어 보세요. 금속과 배경이 만나는 곳에서 밝기가 급격히 바뀝니다.

<details>
<summary>픽셀 밝기와 ROI 히스토그램 보기</summary>

![접점 네 곳을 가로지르는 선의 밝기 변화와 같은 영역의 밝기 분포](docs/assets/demo/readme-workflows/analysis.gif)

**ROI 히스토그램**에서 밝기 구간을 바꾸면서 해당하는 픽셀 수를 확인할 수 있습니다. 이때 검사에 사용하는 임계값은 그대로 유지됩니다.

</details>

## 결과 비교와 설정 조정

USB 사진에서 테두리를 따라 15곳을 검사하고, 엣지를 8곳 이상 찾으면 OK가 되도록 설정했습니다. 원본에서는 **14곳 · OK**, 아래쪽 테두리를 가린 사진에서는 **0곳 · NG**가 나왔습니다. 가림은 비교를 위해 사진에 넣었습니다.

![영역은 그대로 두고 USB 테두리만 가린 두 번째 사진에서 NG가 되는 과정](docs/assets/demo/readme-workflows/comparison.gif)

설정을 바꿔 비교할 때는 결과를 먼저 보관하세요. 같은 출력 레이어를 고정한 뒤 다시 실행하면 검출 위치와 개수, 측정값을 나란히 볼 수 있습니다.

## 일괄 검사

`pcb` 폴더에서 `A.png`, `B.png`, `C.png`를 함께 열고 `PatternAlign-fixture.pipeline.xml`을 가져오세요. **F6**을 누르면 세 장에 같은 검사를 실행합니다.

![기판 세 장을 일괄 검사한 뒤 NG 이미지에서 처음 실패한 단계를 확인하는 과정](docs/assets/demo/readme-workflows/batch.gif)

원본과 회전본은 OK입니다. 인덕터를 가린 C에서는 **매칭 0개 → 정렬 NG → 밝기 측정 미실행** 순으로 원인을 확인할 수 있습니다.

**Good/Bad**는 사람이 붙인 라벨이고 **OK/NG**는 레시피의 판정입니다. **재현·비교**에서는 실행 결과와 측정값을 HTML과 CSV로 저장할 수 있습니다.

## 적용 예제

**도움말 → 예제 갤러리 → 캡슐 외곽 검출**을 열어 보세요. HSV 색 추출로 초록색 영역을 분리하고, 그 마스크를 Contour에 연결합니다.

![캡슐 원본에서 HSV 마스크를 만들고 면적 조건을 적용해 외곽선 18개를 검출하는 과정](docs/assets/demo/readme-workflows/capsules.gif)

사진에서 **외곽선 후보 18개**를 찾았습니다. 맞닿은 캡슐이 하나의 영역으로 이어질 수 있으므로 상자 하나가 캡슐 한 개와 일치하는지 원본과 비교해 보세요.

[캡슐 검사 영상 · MP4](docs/assets/demo/readme-workflows/capsules.mp4) · [공개 샘플과 XML](docs/samples/public/README.md)

| 예제 갤러리 | 살펴볼 부분 |
| --- | --- |
| 밝은 부품 개수 확인 | 검사 영역을 바꿨을 때 접점 개수와 OK/NG가 어떻게 바뀌는지 |
| 도형 외곽선 추출 | 원, 사각형, 마름모의 윤곽선 |
| PCB 납땜부 경계 | 필터와 Canny 임계값에 따른 엣지 변화 |
| 캡슐 외곽 검출 | 색 범위와 최소 면적에 따라 남는 영역 |
| 기계 부품 경계 | 배경을 제외하고 ROI 안에서 찾은 부품 외곽선 |

## 소스에서 빌드

Windows 10/11 x64와 **.NET 데스크톱 개발** 워크로드가 설치된 Visual Studio 2022 17.8 이상이 필요합니다. Git이 PATH에 있어야 하며 최초 NuGet 복원에는 인터넷 연결이 필요합니다.

1. 공개 소스를 빌드하려면 `https://github.com/Noah8218/OpenVisionLab.git`을 짧은 경로에 복제합니다.
2. `OpenVisionLab.sln`을 열고 **OpenVisionLab**을 시작 프로젝트로 지정합니다.
3. **Debug / Any CPU**를 선택해 솔루션을 빌드한 뒤 **F5**로 실행합니다.

[전체 설치 조건과 명령줄 빌드 안내](docs/runbooks/BUILD.md)

## 문서

앱에서 **Guide**를 선택하면 현재 UI 언어로 오프라인 사용 설명서를 열 수 있습니다.

- [사용 설명서](docs/manual/README.md) · [튜토리얼](docs/learn/OPENVISIONLAB_TUTORIAL.md) · [Learn Mode](docs/learn/README.md)
- [문서 목차](docs/README.md) · [공개 샘플](docs/samples/public/README.md) · [변경 이력](CHANGELOG.md)
- [OpenVisionLab Vision SDK](https://github.com/Noah8218/OpenVisionLab-Vision-SDK)에서 Workbench에 쓰이는 C# 검사 툴을 확인할 수 있습니다.

## 관련 프로젝트

| 프로젝트 | 하는 일 |
| --- | --- |
| [3D Studio](https://github.com/Noah8218/OpenVisionLab-3D-Studio) | 3D 검사 티칭, 두께와 휨 측정 |
| [Labeling Studio](https://github.com/Noah8218/OpenVisionLab-Labeling-Studio) | 이미지 라벨링, 모델 학습과 결과 비교 |
| [Machine Studio](https://github.com/Noah8218/OpenVisionLab-Machine-Studio) | 실물 장비 준비 전 동작 시뮬레이션 |
| [Vision SDK](https://github.com/Noah8218/OpenVisionLab-Vision-SDK) | 다른 응용 프로그램에서도 쓸 수 있는 공통 C# 검사 툴 |

## 라이선스

OpenVisionLab은 [Apache License 2.0](LICENSE)으로 배포합니다. 라이선스 조건에 따라 상업적으로 이용하거나 수정·재배포할 수 있습니다. 소프트웨어의 복사본 또는 상당 부분에는 `LICENSE`, [NOTICE](NOTICE), 저작권과 저작자 표시 고지를 유지해야 합니다.

```text
This project includes software developed by 최노아(Noah-Choi).
Copyright (c) 2026 최노아(Noah-Choi).
```

- 인덕터와 USB 예제는 Evan-Amos가 퍼블릭 도메인으로 공개한 [Xbox One 기판](https://commons.wikimedia.org/wiki/File:Microsoft-Xbox-One-Motherboard-01.jpg)과 [Raspberry Pi 3](https://commons.wikimedia.org/wiki/File:Raspberry-Pi-3-Flat-Top.jpg) 사진을 잘라 편집했습니다.
- 캡슐과 PCB 납땜부 예제는 Yang Zou 외 연구진의 [VisA](https://registry.opendata.aws/visa/)에서 Capsules Normal 013과 PCB1 Normal 0011을 사용했습니다([CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)). 사진은 PNG로 변환했고 마스크 또는 검출 결과를 표시했습니다.
- 기계 부품 예제는 Tomáš Hodaň 외 연구진의 [T-LESS](https://cmp.felk.cvut.cz/t-less/)에서 `test_primesense/000001/rgb/000001.png`를 사용했습니다([CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)). 예제에는 이 이미지의 검출 결과가 표시됩니다.
