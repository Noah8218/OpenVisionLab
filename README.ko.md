# OpenVisionLab — 2D Inspection Workbench

OpenVisionLab은 검사 레시피를 만들고 여러 이미지로 테스트할 수 있는 Windows용 2D 머신비전 프로그램입니다.

[![Release](https://img.shields.io/github/v/release/Noah8218/OpenVisionLab?include_prereleases)](https://github.com/Noah8218/OpenVisionLab/releases)
![Windows](https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-0078D4) ![.NET](https://img.shields.io/badge/.NET-8-512BD4) [![License](https://img.shields.io/badge/license-Apache--2.0-green)](LICENSE) [![CI](https://github.com/Noah8218/OpenVisionLab/actions/workflows/ci.yml/badge.svg)](https://github.com/Noah8218/OpenVisionLab/actions/workflows/ci.yml)

[English](README.md) | 한국어

![기판에서 인덕터를 찾고 영상을 정렬한 뒤 고정 영역의 평균 밝기를 측정하는 과정](docs/assets/demo/readme-workflows/recipe-teaching.gif)

**기판 정렬과 밝기 측정**

기판 사진을 **17°** 돌린 뒤 같은 인덕터를 찾았습니다. 검출 각도는 **16.96°**, 매칭 점수는 **98.95%**입니다. 위치를 보정한 뒤 같은 영역에서 측정한 평균 밝기는 원본 **86.9**, 회전본 **86.4**였습니다. 인덕터를 가리자 정렬 단계에서 NG가 나고 밝기 측정은 실행되지 않았습니다.

## 3단계로 시작하기

1. [Windows x64 ZIP](https://github.com/Noah8218/OpenVisionLab/releases/latest)을 받아 새 폴더에 압축을 풀고 `OpenVisionLab.exe`를 실행합니다. [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0)이 필요합니다.
2. ZIP에 샘플이 없으므로 [도형 5개](https://raw.githubusercontent.com/Noah8218/OpenVisionLab/main/docs/samples/public/Contour_Shapes_Synthetic_OK.png), [도형 2개](https://raw.githubusercontent.com/Noah8218/OpenVisionLab/main/docs/samples/public/Contour_Shapes_Synthetic_Missing_NG.png) 이미지와 [파이프라인 XML](https://raw.githubusercontent.com/Noah8218/OpenVisionLab/main/docs/samples/public/Public_Contour_Shapes.pipeline.xml)을 따로 저장합니다. **Ctrl+N**으로 새 레시피를 만들고 **Ctrl+I**로 첫 번째 이미지를 엽니다.
3. **파일 → 파이프라인 XML 가져오기**에서 저장한 XML을 선택하고 **F5**를 누릅니다. 첫 번째 이미지는 **5개 · OK**입니다. 두 번째 이미지를 열고 다시 **F5**를 누르면 **2개 · NG**가 나옵니다.

현재 버전 `v2.3.0` · [변경 이력](CHANGELOG.md)

[Workbench 전체 화면으로 보기 (14초)](docs/assets/demo/readme-workflows/workbench-tour.gif) · 실제 검사 화면에서 검출 위치가 잘 보이도록 일부 장면을 확대했습니다.

## 지원 작업

- 검사 영역(ROI)을 그린 뒤 임계값을 조절하면서 어떤 픽셀이 남는지 확인합니다.
- 툴을 파이프라인으로 연결하고 단계별로 입력 이미지와 마스크, 검출한 윤곽선을 비교합니다.
- 측정값의 허용 범위를 정하고 라벨을 붙인 이미지 여러 장을 한꺼번에 검사합니다.
- 검사 순서와 설정값, 레이어 연결을 XML로 저장합니다. XML 초안을 만들 때는 LLM을 이용할 수도 있습니다.

## Recipe 구성과 확인

앞에서 실행한 도형 검사를 직접 구성해 봅니다. 빈 레시피와 도형 5개가 있는 이미지를 사용합니다.

1. **Ctrl+N**으로 `Shape Count` 레시피를 만들고 **Ctrl+I**로 이미지를 엽니다.
2. **이진화**에서 **값 변경 시 자동 실행**을 끄고 임계값을 `150`으로 설정합니다. **F8**로 이진화 결과를 확인하고 **파이프라인에 추가 → 맨 끝에 추가**를 선택합니다.
3. **Contour**의 입력을 이진화 결과로 지정합니다. **이진화 사용**과 ROI를 끄고 이미지 전체에서 면적이 **700~9,000 px²**인 윤곽선을 찾습니다.
4. **판정 조건**에서 **검출 개수**를 고릅니다. **하한**과 **상한**을 모두 켜고 `5`를 입력합니다. **F8**로 윤곽선을 확인하고 **Ctrl+Enter**로 단계를 추가합니다.
5. **F5**로 두 단계를 실행합니다. 화면을 분할해 원본과 이진화 이미지, 검출 결과를 비교합니다.
6. **Ctrl+S**로 저장합니다. 레시피를 다시 열면 설정이 복원됩니다. 입력이나 설정을 바꾼 뒤에는 **F5**로 다시 검사합니다.
7. 두 이미지를 불러와 **Good**과 **Bad** 라벨을 붙이고 **F6**으로 **일괄 검사**를 실행합니다.

**Good/Bad**는 사용자가 붙인 라벨이고 **OK/NG**는 검사 결과입니다. 도형이 5개인 이미지는 **OK**, 2개인 이미지는 **NG**입니다.

USB 커넥터의 금속 테두리를 따라 15곳을 검사합니다. **8곳 이상**에서 엣지가 검출되면 OK입니다. 원본에서는 **14곳**을 찾았고, 같은 사진에서 테두리 일부를 가린 대조본에서는 **0곳**으로 NG가 나왔습니다.

![USB 커넥터 테두리의 가림 전후 캘리퍼 검사](docs/assets/demo/readme-workflows/recipe-validation.gif)

검사가 끝나도 판정 기준이 없으면 **판정 없음**으로 표시될 수 있습니다. NG가 나온 단계의 결과가 필요한 후속 검사는 건너뜁니다. 독립적인 단계는 계속 실행하며, 실행 오류는 NG와 따로 표시합니다.

**N장 검증**에서 결과 행을 선택하면 원본과 검출 표시를 비교할 수 있습니다. 실행을 건너뛴 이유는 HTML 보고서에 남습니다. 저장한 뒤 내용이 바뀐 이미지는 숨깁니다. 일괄 검사에서 보관하지 않은 중간 결과는 해당 이미지를 다시 검사해 확인합니다.

## 한 영상에서 모든 검사 단계 확인

![필터, 이진화, Morphology, Blob, Contour 결과 비교](docs/assets/demo/readme-workflows/inspection-stages.png)

화면을 네 칸으로 나눠 타공판 원본과 필터, 이진화, Morphology 결과를 비교합니다. [타공판 예제](docs/samples/public/product/Product_Field_PerforatedPlate_Inspection.pipeline.xml)는 Morphology로 정리한 마스크를 **Blob**과 **Contour**에 각각 연결합니다. 두 툴 모두 **구멍 34개**를 찾습니다. 이미지 전체를 두른 배경 윤곽선은 면적 상한을 넘어 제외됩니다.

샘플 목록이 있으면 `Product_Field_PerforatedPlate_HoleArray`를 찾으세요. Pipeline Review에서 한 단계를 선택하면 설정에 따라 다음 단계의 입력이 어떻게 바뀌는지 볼 수 있습니다.

## 툴 설정과 결과

USB 커넥터의 두 변에서 직선 구간을 찾아 교점과 각도를 구합니다.

![Line Gauge로 46개 점을 찾고 두 캘리퍼로 USB 커넥터의 가상 교점을 구하는 과정](docs/assets/demo/readme-workflows/tool-settings.gif)

[Workbench 측정 화면 보기(MP4)](docs/assets/demo/readme-workflows/tool-settings.mp4)

- **Line Gauge**로 아래쪽 모서리에서 **점 46개**를 찾습니다.
- **회전 캘리퍼** 두 개로 각 변에 맞는 직선을 구합니다. 각 직선을 구할 때 어떤 점을 썼는지 확인합니다.
- 두 직선을 연장한 **가상 교점**은 **(49.469, 328.002) px**, 두 직선이 이루는 각은 **89.589**°입니다.

두 기준선이 둥근 모서리에서 직접 만나지 않아도 교점을 구할 수 있습니다. 마지막 장면은 같은 사진에 회전과 이동을 적용한 뒤 기준점이 어떻게 달라지는지 보여 줍니다.

## 연속 처리

툴 목록에서 **HSV 범위**, **Lab 색차**, **주변 밝기 차이** 중 하나를 골라 마스크를 만듭니다. **밝기 통계**로는 마스크가 선택한 위치의 원본 밝기를 측정합니다.

서로 연결된 영역을 세려면 **Ctrl+Enter**로 마스크 단계를 추가합니다. **Blob**을 선택해 입력이 마스크인지 확인하고 **이진화 사용**을 끕니다. 면적 범위를 정한 뒤 Blob 단계를 추가하고 **F5**를 누릅니다.

**캡슐 사진**에서 기준색을 RGB(100, 150, 40)로 정하고 색차(ΔE76)를 0~25로 설정하면 **239,545픽셀**이 남습니다. 이 가운데 면적이 8,000~52,000 px²인 영역은 **19개**입니다.

![Lab 색차 마스크와 면적 조건을 만족한 영역 19개](docs/assets/demo/readme-workflows/preprocessing-chains.gif)

[Workbench 색차 검사 화면 보기(MP4)](docs/assets/demo/readme-workflows/preprocessing-chains.mp4)

**기판 사진**에서는 주변보다 밝기 값이 45 이상 높은 픽셀 **35,417개**를 선택했습니다. 면적이 100~1,000,000 px²인 영역은 **42개**입니다.

![주변 밝기 차이로 만든 마스크와 기판에서 찾은 영역 42개](docs/assets/demo/readme-workflows/sample-inspections.gif)

반사광이나 인쇄된 글자의 테두리도 검출될 수 있습니다. 사각형은 면적 조건을 통과한 영역을 표시합니다. 실제 제품 수를 세거나 불량을 판정하려면 별도의 기준이 필요합니다.

## 주요 기능

| 영역 | 설명 |
| --- | --- |
| Main Workspace | 이미지 열기, 레이어 관리, 확대·이동, 픽셀 값 확인 |
| Layer Docking | 탭 또는 분할 보기에서 원본·중간·최종 영상 비교 |
| Tool View | 이진화, Blob, Contour, 형상 매칭, 라인 측정 등 개별 툴 설정 |
| PropertyGrid | 공통 속성 편집 화면에서 툴 파라미터 설정 |
| Preview / Run | 개별 툴 또는 전체 검사 실행. 지원하는 툴은 설정을 바꿀 때마다 결과 확인 |
| Pipeline / Recipe | 툴을 연결하고 검사 순서와 설정을 XML로 저장 |
| Pipeline Review | 단계별 입출력, 검출 위치, 측정값, 판정 근거와 로그 확인 |
| Sample Catalog | 샘플 이미지와 레시피, 예상 결과 확인 |
| Good/Bad Pair | 같은 측정값으로 정상·불량 샘플 비교 |
| Learn Mode | Matching, Blob, Contour, Threshold, Mean, FeatureMatching, EdgeBasedMatching, Line 안내 열기 |
| 언어 | 한국어와 영어 전환 |

Pipeline Review에서 각 단계의 입력과 출력이 어떻게 연결되는지 확인할 수 있습니다.
측정값에는 `ResultCount`, `AreaMax`, `ScoreMax`, `LineAngleAvg`가 있습니다.
[작업 공간 안내](docs/runbooks/BUILD.md#workspace-reference)와
[Pipeline Review 화면](docs/assets/demo/readme-workflows/pipeline-results.png)을 참고하세요.

## 공개 샘플

[공개 샘플](docs/samples/public/README.md)에는 합성 이미지와 파이프라인 XML, 예상 결과가 있습니다. [공개 샘플 목록](docs/samples/OpenVisionLab.PublicSampleCatalog.csv)과 [제품별 목록](docs/samples/OpenVisionLab.ProductSampleCatalog.csv)에서 파일 경로를 확인하세요. 로컬 `Sample/` 폴더는 배포 대상에서 제외됩니다.

![공개 샘플 목록](docs/assets/demo/readme-workflows/sample-catalog.png)

| 검사 | Good 샘플 | Bad 샘플 | 측정값 |
| --- | --- | --- | --- |
| Matching으로 대상 위치 찾기 | `Public_Matching_DiePad_Good` | `Public_Matching_DiePad_NoTarget_Bad` | `ResultCount`, `ScoreMax` |
| Blob으로 입자 개수 세기 | `Public_Blob_Particles_Good` | `Public_Blob_Particles_Sparse_Bad` | `ResultCount` |
| Contour로 형상 개수 세기 | `Public_Contour_Shapes_Good` | `Public_Contour_Shapes_Missing_Bad` | `ResultCount` |
| Threshold로 밝은 패드 분리 | `Public_Threshold_BandPads_Good` | `Public_Threshold_BandPads_Missing_Bad` | `ResultCount` |
| Mean으로 밝기 확인 | `Public_Mean_Brightness_Good` | `Public_Mean_Brightness_Dark_Bad` | `MeanValueAvg` |
| 특징 매칭 점수 비교 | `Public_Feature_Card_Good` | `Public_Feature_Card_Wrong_Bad` | `ScoreMax`, `ResultCount` |
| 에지 기반 형상 비교 | `Public_Edge_Fiducial_Good` | `Public_Edge_Fiducial_Wrong_Bad` | `ScoreMax`, `ResultCount` |
| Line으로 거리 측정 | `Public_Line_Pins_Good` | `Public_Line_Pins_WidePin_Bad` | `DistanceMmAvg` |

## 소스에서 빌드

Windows 10/11 x64와 **.NET desktop development** 워크로드가 설치된 Visual Studio 2022 17.8+가 필요합니다.
Git이 PATH에 있어야 하며 최초 NuGet 복원에는 인터넷 연결이 필요합니다.

1. `https://github.com/Noah8218/OpenVisionLab.git`을 짧은 경로에 clone합니다.
2. `OpenVisionLab.sln`을 열고 **OpenVisionLab**을 시작 프로젝트로 지정합니다.
3. **Debug / Any CPU**를 선택하고 솔루션을 빌드한 뒤 **F5**로 실행합니다.

[전체 설치 조건, 명령줄 빌드와 Windows Sandbox 안내](docs/runbooks/BUILD.md).

## 문서

**Guide**를 선택하면 현재 UI 언어의 오프라인 사용 설명서가 열립니다.
작업 절차와 17개 툴별 설명에는 화면 사진, 번호별 설명, 조작 순서와 확인할 결과가 있습니다.

[사용 설명서](docs/manual/README.md) · [튜토리얼](docs/learn/OPENVISIONLAB_TUTORIAL.md) · [Learn Mode](docs/learn/README.md)
[빌드](docs/runbooks/BUILD.md) · [변경 이력](CHANGELOG.md) · [문서 목차](docs/README.md)

## 현재 상태와 한계

실제 검사에 적용할 때는 해당 공정에서 촬영한 이미지로 판정 범위를 정하세요. USB 예제는 모서리를 찾지 못했을 때의 동작을 확인하기 위해 사진 일부를 가렸습니다.

OpenVisionLab은 C#과 OpenCvSharp 4로 만든 Windows 프로그램입니다. LLM은 선택 사항이며 레시피 실행에 관여하지 않습니다.

## OpenVisionLab 프로젝트

| 프로젝트 | 하는 일 |
| --- | --- |
| [2D Workbench](https://github.com/Noah8218/OpenVisionLab) | 2D 검사 레시피 작성과 검증 |
| [3D Studio](https://github.com/Noah8218/OpenVisionLab-3D-Studio) | 3D 데이터 티칭, Thickness와 Warpage 측정 |
| [Labeling Studio](https://github.com/Noah8218/OpenVisionLab-Labeling-Studio) | 라벨링, 학습과 모델 비교 |
| [Machine Studio](https://github.com/Noah8218/OpenVisionLab-Machine-Studio) | 실물 장비 준비 전 시뮬레이션 |
| [Vision SDK](https://github.com/Noah8218/OpenVisionLab-Vision-SDK) | 공통 C# 검사 라이브러리 |

## 라이선스

OpenVisionLab은 [Apache License 2.0](LICENSE)으로 배포합니다.

```text
This project includes software developed by 최노아(Noah-Choi).
Copyright (c) 2026 최노아(Noah-Choi).
```

라이선스 조건에 따라 상업적으로 이용하거나 수정·재배포할 수 있습니다.
소프트웨어의 복사본 또는 상당 부분에는 `LICENSE`, [NOTICE](NOTICE),
저작권과 저작자 표시 고지를 유지해야 합니다.

인덕터와 USB 예제는 Evan-Amos가 퍼블릭 도메인으로 공개한 [Xbox One 기판](https://commons.wikimedia.org/wiki/File:Microsoft-Xbox-One-Motherboard-01.jpg)과 [Raspberry Pi 3](https://commons.wikimedia.org/wiki/File:Raspberry-Pi-3-Flat-Top.jpg) 사진을 잘라 편집했습니다.

색차와 밝기 차이 예제에는 Yang Zou 외 연구진의 [VisA](https://registry.opendata.aws/visa/) 자료 중 Capsules Normal 013과 PCB1 0011을 사용했습니다([CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)). 사진을 PNG로 변환하고 마스크와 측정 결과를 표시했습니다.
