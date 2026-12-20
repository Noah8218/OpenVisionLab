# OpenVisionLab · 2D Machine Vision Workbench

Build an inspection one tool at a time. Follow the image through each step, check which features the tools detected, and see exactly why an image passed or failed.

[![Release](https://img.shields.io/github/v/release/Noah8218/OpenVisionLab?include_prereleases)](https://github.com/Noah8218/OpenVisionLab/releases)
![Windows](https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-0078D4) ![.NET](https://img.shields.io/badge/.NET-8-512BD4) [![License](https://img.shields.io/badge/license-Apache--2.0-green)](LICENSE) [![CI](https://github.com/Noah8218/OpenVisionLab/actions/workflows/ci.yml/badge.svg)](https://github.com/Noah8218/OpenVisionLab/actions/workflows/ci.yml)

English | [한국어](README.ko.md)

Current version `v2.5.1` · [Changelog](CHANGELOG.md)

The Windows ZIP is still at v2.5.0.

![The outline follows the same inductor through two rotations. Covering that part stops the measurement.](docs/assets/demo/readme-workflows/matching.gif)

**Follow the second of four inductors as the board rotates.** Cover it and the measurement stops, even with three similar parts in view. The green dots show the template edges. The blue outline shows where the template matched and how far it rotated.

[Download the images and recipe](docs/assets/demo/readme-workflows/examples.zip) · Open `PatternAlign-fixture.pipeline.xml` in the `pcb-wide` folder.

## Quick start

Windows 10/11 x64 · [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0)

Download the [Windows x64 ZIP](https://github.com/Noah8218/OpenVisionLab/releases/download/v2.5.0/OpenVisionLab-win-x64-framework-dependent.zip), extract it to a new folder and run `OpenVisionLab.exe`.

1. On first launch, choose **Try example**. You can reopen it from **Help → Example gallery → Count bright parts**.
2. Press **F5**. Threshold isolates the bright regions and Blob counts **4 contacts · OK**.
3. In the **Blob** step, click **…** beside **ROI**. Drag the right edge between the third and fourth contacts, press **Enter**, then **F5**. You should see **3 contacts · NG**. Choose **Edit → Undo** and press **F5** to restore the original result.

![Four contacts pass, a narrower ROI leaves three and fails, and restoring the ROI brings the count back to four](docs/assets/demo/readme-workflows/contacts.gif)

**Same photo, different verdict.** This recipe expects exactly four bright contacts. Move the right edge of the region of interest (ROI) past the last contact and Blob counts only three.

<details>
<summary>Try importing an image and a pipeline XML file</summary>

1. Save the [five-shape PNG](https://raw.githubusercontent.com/Noah8218/OpenVisionLab/main/docs/samples/public/Contour_Shapes_Synthetic_OK.png), [two-shape PNG](https://raw.githubusercontent.com/Noah8218/OpenVisionLab/main/docs/samples/public/Contour_Shapes_Synthetic_Missing_NG.png) and [pipeline XML](https://raw.githubusercontent.com/Noah8218/OpenVisionLab/main/docs/samples/public/Public_Contour_Shapes.pipeline.xml) separately. Press **Ctrl+N** to create a recipe and **Ctrl+I** to open the first PNG.
2. Choose **File → Import pipeline XML…**, select the XML and press **F5**. The first image gives **5 shapes · OK**. Open the second and run again for **2 shapes · NG**.

</details>

## Build a pipeline

Press **F8** to preview the selected tool, **F5** to run the pipeline, and **Ctrl+S** to save the recipe.

Open **All connections** to see which images and measurements each step uses. Select a step and choose **Run with inputs** to run just that step and its prerequisites. The overall verdict stays marked as a previous result until you press **F5**.

Drag a tool between two steps to open its settings. To feed its output into the next step, select the connection checkbox and press **Ctrl+Enter**. Leave it unchecked to keep the existing connection.

![Insert a step between Threshold and Blob and check the input and output thumbnails](docs/assets/demo/readme-workflows/pipeline.gif)

To set **Threshold** four gray levels above the image mean, select the average brightness from **Mean** as the source, choose **Add** and enter 4. Check the formula and units before applying the link.

## Machine vision tools

**Edge Matching → Align → Mean**

We shifted the same board photo and rotated it by +21° and −19°. The tool reported **+20.96°** and **−19.04°**. After alignment, the same area had a mean gray level of **86.9** in the original and **85.9** in both rotated images. We then covered the second inductor digitally. The other three were still visible, but alignment failed and the measurement was skipped.

[Download the PCB and USB examples](docs/assets/demo/readme-workflows/examples.zip) · Extract the ZIP. In `pcb-wide`, import the XML file and run it on images A, B, D and C in that order.

| Task | Tools |
| --- | --- |
| Separate regions by color or brightness | Threshold, HSV Range, Lab ΔE, Local Contrast |
| Reduce noise and clean up a mask | Filter, Morphology |
| Locate a feature | Pattern Matching, Shape Matching (Edge Based), Feature Matching |
| Inspect regions and edges | Blob, Contour, Edge Detection |
| Measure and align | Line Measure, Circle Gauge, Rotated Caliper, Point Alignment |
| Read codes and measure brightness | QR Code, Mean Brightness, Gray Stats |

## Measurement & alignment

Where is the corner of a USB connector if the metal curves at the tip? Fit a line to each straight edge and use the intersection of the extended lines.

![Line Gauge samples 46 edge points, then two calipers fit lines to locate the virtual corner](docs/assets/demo/readme-workflows/geometry.gif)

- **Line Gauge** found 46 edge points along one side. The fitted segment measured **450.01 px**.
- **Two rotated calipers** located the intersection at **(49.469, 328.002) px**. The angle between the lines was **89.589°**.

[Watch the measurement in MP4](docs/assets/demo/readme-workflows/geometry.mp4) · [Try the same images and pipelines](docs/assets/demo/readme-workflows/examples.zip)

## Image analysis

In the viewer, choose **⋮ → Line profile** and draw a line through the centers of the four contacts. The sharp changes in gray level show where the line crosses the edges of the metal.

<details>
<summary>See the line profile and ROI histogram</summary>

![Brightness along a line through four contacts and the histogram for the selected region](docs/assets/demo/readme-workflows/analysis.gif)

Choose **ROI histogram** to count pixels in a selected range. Adjusting that range leaves the inspection threshold unchanged.

</details>

## Compare & tune

We sampled 15 positions along the lower edge of a USB connector. The recipe requires at least 8 edge points. It found **14 · OK** on the original and **0 · NG** after we digitally covered the lower edge.

![With the inspection region fixed, covering the edge changes the verdict from OK to NG](docs/assets/demo/readme-workflows/comparison.gif)

To compare settings on the same image, pin the output layer and save the current result. Change a setting and run again to compare positions, counts and measurements side by side.

## Batch inspection

Open `A.png`, `B.png` and `C.png` from the `pcb` folder together. Import `PatternAlign-fixture.pipeline.xml` and press **F6** to run the same recipe on all three.

![Review the three board images, then trace the failed result to the alignment step](docs/assets/demo/readme-workflows/batch.gif)

The original and rotated photos pass. On image C, the covered inductor leaves **zero matches**. Alignment returns **NG** and the brightness measurement is **skipped**.

**Good/Bad** is the label you assign. **OK/NG** is the verdict from the recipe. Use **Replay & compare** to save results and measurements as HTML and CSV.

## Application examples

Open **Help → Example gallery → Capsule outlines**. HSV Color Extract selects the green pixels. Contour uses the mask to find the outer boundaries of the selected regions.

![Isolate green areas, then filter contours by area to get 18 candidates](docs/assets/demo/readme-workflows/capsules.gif)

The example finds **18 candidate outlines**. Touching capsules can form one region, so compare the outlines with the photo before using the count.

[Watch in MP4](docs/assets/demo/readme-workflows/capsules.mp4) · [Public samples and XML](docs/samples/public/README.md)

| Example gallery | What to try |
| --- | --- |
| Count bright parts | Change the ROI and watch the contact count and verdict. |
| Find shape outlines | Compare the contours of a circle, square and diamond. |
| PCB solder edges | Adjust the filter and Canny thresholds to see which edges remain. |
| Capsule outlines | Vary the color range and minimum area. |
| Mechanical part edges | Limit edge detection to the part by drawing an ROI. |

## Build from source

Use Windows 10/11 x64 and Visual Studio 2022 17.8+ with the **.NET desktop development** workload. Git must be on PATH and the first NuGet restore needs internet access.

1. Clone `https://github.com/Noah8218/OpenVisionLab.git` to a short path to build the public source.
2. Open `OpenVisionLab.sln` and set **OpenVisionLab** as the startup project.
3. Choose **Debug / Any CPU**, build the solution and press **F5**.

[Full prerequisites and command-line build instructions](docs/runbooks/BUILD.md)

## Documentation

Select **Guide** in the app for the offline manual in the current UI language.

- [User manual](docs/manual/README.md) · [Tutorial](docs/learn/OPENVISIONLAB_TUTORIAL.md) · [Learn Mode](docs/learn/README.md)
- [Documentation index](docs/README.md) · [Public samples](docs/samples/public/README.md) · [Changelog](CHANGELOG.md)
- [OpenVisionLab Vision SDK](https://github.com/Noah8218/OpenVisionLab-Vision-SDK) for the C# vision tools used by the Workbench

## Related projects

| Project | What it does |
| --- | --- |
| [3D Studio](https://github.com/Noah8218/OpenVisionLab-3D-Studio) | Teach 3D inspections and measure thickness and warpage. |
| [Labeling Studio](https://github.com/Noah8218/OpenVisionLab-Labeling-Studio) | Label images, train models and compare results. |
| [Machine Studio](https://github.com/Noah8218/OpenVisionLab-Machine-Studio) | Simulate machine operation before hardware is available. |
| [Vision SDK](https://github.com/Noah8218/OpenVisionLab-Vision-SDK) | Use shared C# inspection tools in your own application. |

## License

OpenVisionLab is licensed under the [Apache License 2.0](LICENSE). Commercial use, modification and redistribution are permitted under its terms. Copies or substantial portions must retain `LICENSE`, [NOTICE](NOTICE), copyright and attribution notices.

```text
This project includes software developed by 최노아(Noah-Choi).
Copyright (c) 2026 최노아(Noah-Choi).
```

- The inductor and USB examples use cropped and edited versions of Evan-Amos’s public-domain photos of the [Xbox One motherboard](https://commons.wikimedia.org/wiki/File:Microsoft-Xbox-One-Motherboard-01.jpg) and [Raspberry Pi 3](https://commons.wikimedia.org/wiki/File:Raspberry-Pi-3-Flat-Top.jpg).
- The capsule and PCB solder examples use Capsules Normal 013 and PCB1 Normal 0011 from [VisA](https://registry.opendata.aws/visa/) by Yang Zou et al. ([CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)). The photos were converted to PNG and the examples show masks or detection overlays.
- The mechanical part example uses `test_primesense/000001/rgb/000001.png` from [T-LESS](https://cmp.felk.cvut.cz/t-less/) by Tomáš Hodaň et al. ([CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)). The example shows the detection result from that image.
