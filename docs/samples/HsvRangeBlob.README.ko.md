# HSV 색상 마스크로 연결 영역 찾기

[파이프라인 XML](HsvRangeBlob.pipeline.xml)은 Vision SDK 3.6.0의 HSV Range → Blob 예제입니다. SDK의 공개 예제 설정을 사용하고, 입력과 출력 레이어 이름을 Workbench에 맞췄습니다.

1. 이 XML의 작업 사본을 열고 컬러 영상을 Main에 넣습니다. 제공된 예제 사진은 OpenCV에서 디코드한 순서에 맞춰 ChannelOrder를 Bgr로 지정합니다. 세 채널이 RGB 순서로 들어오는 영상에서는 Rgb를 선택합니다. 회색조 영상은 HSV 입력으로 사용할 수 없습니다. [예제 입력 사진](https://github.com/Noah8218/OpenVisionLab-Vision-SDK/blob/aaff82a0564cbf6de49e78daac99866edc280466/samples/OpenVisionLab.PhotoEdges/input.png)
2. color 단계는 Main 전체에 색상 범위를 적용해 mask에 0 또는 255를 출력합니다. 예제는 Hue 35–85, Saturation 60–255, Value 40–255를 사용합니다. ROI는 지정되어 있지 않습니다. Hue는 0–179이며 시작값을 끝값보다 높이면 0을 가로지르는 범위를 선택합니다. Saturation과 Value의 범위는 각각 0–255이며, 최댓값은 최솟값 이상이어야 합니다.
3. components 단계는 mask를 읽습니다. Blob의 자체 이진화(USE_THRESHOLD)는 꺼 두고, 마스크에서 면적이 100픽셀 이상인 연결 영역을 찾습니다. components의 영상은 마스크와 같으며, 영역 개수와 면적은 Blob 결과에서 확인합니다.
4. 설정을 바꾼 경우 작업 사본에 적용하고 저장합니다. 다시 열어 ChannelOrder와 색상 범위, Main → mask → components 연결이 보존됐는지 확인합니다. 실행한 뒤 SelectedPixelCount와 SelectedFraction을 봅니다. 두 값은 마스크가 선택한 픽셀 수와 전체 영상에서 차지하는 비율입니다.

제공된 사진에서는 선택 픽셀 79,577개(26.43%)와 Blob 2개(554, 78,622 px²)가 나옵니다. 이 값은 예제 입력의 관측 결과입니다. 다른 영상에서는 구분하려는 색과 조명 조건에 맞춰 범위와 최소 면적을 정합니다.

사진은 Evan-Amos의 퍼블릭 도메인 Raspberry Pi 3 사진에서 자른 것입니다. [원본 사진](https://commons.wikimedia.org/wiki/File:Raspberry-Pi-3-Flat-Top.jpg)

## 필터를 통과한 부분만 다른 툴에 넘기기

[마스크 출력 예제](HsvRangeAcceptedMask.pipeline.xml)를 열거나 기존 예제의 Blob 단계에서 **선택 영역 마스크 출력**을 켭니다. 적용한 뒤 실행하면 components 레이어에서 면적 조건을 통과한 영역만 흰색으로 남습니다. 출력 결과를 다른 툴에 연결할 때는 그 툴의 입력 레이어를 components로 지정합니다.

| 레이어 | 흰색 픽셀 수 | 확인할 내용 |
|---|---:|---|
| mask | 79,577 | HSV 범위에 들어온 모든 픽셀 |
| components (옵션 켬) | 79,176 | 두 영역의 면적 합계. 작은 영역의 401픽셀 제외 |
| components (옵션 끔) | 79,577 | 필터링 전 이미지. 검출 개수는 여전히 2개 |

영역이 하나도 남지 않으면 검은 마스크입니다. 입력 오류로 실행에 실패한 경우에는 현재 실행의 결과가 있는지 먼저 확인합니다. XML에서 OutputAcceptedMask를 생략하면 기존처럼 입력 이미지를 전달합니다.
