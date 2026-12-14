# OpenVisionLab — 2D Inspection Workbench

OpenVisionLab is a 2D machine vision workbench for Windows. Connect image processing tools, save the inspection as a recipe and compare results across a batch of images.

[![Release](https://img.shields.io/github/v/release/Noah8218/OpenVisionLab?include_prereleases)](https://github.com/Noah8218/OpenVisionLab/releases)
![Windows](https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-0078D4) ![.NET](https://img.shields.io/badge/.NET-8-512BD4) [![License](https://img.shields.io/badge/license-Apache--2.0-green)](LICENSE) [![CI](https://github.com/Noah8218/OpenVisionLab/actions/workflows/ci.yml/badge.svg)](https://github.com/Noah8218/OpenVisionLab/actions/workflows/ci.yml)

English | [한국어](README.ko.md)

![Edge Matching locates a PCB inductor, aligns the image and measures brightness in a fixed region](docs/assets/demo/readme-workflows/recipe-teaching.gif)

**Edge Matching → Align → Mean**

We rotated the board photo by **17°**. Edge Matching located the same inductor at **16.96°** with a **98.95%** score. After alignment, the mean gray level in the fixed ROI was **86.4**, compared with **86.9** in the original. When we covered the inductor, alignment failed and the brightness check did not run.

## Try it in 3 steps

1. Download the [Windows x64 ZIP](https://github.com/Noah8218/OpenVisionLab/releases/latest). Extract it to a new folder and run `OpenVisionLab.exe`. You’ll need the [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0).
2. The ZIP has no samples. Save the [five-shape PNG](https://raw.githubusercontent.com/Noah8218/OpenVisionLab/main/docs/samples/public/Contour_Shapes_Synthetic_OK.png), [two-shape PNG](https://raw.githubusercontent.com/Noah8218/OpenVisionLab/main/docs/samples/public/Contour_Shapes_Synthetic_Missing_NG.png) and [pipeline XML](https://raw.githubusercontent.com/Noah8218/OpenVisionLab/main/docs/samples/public/Public_Contour_Shapes.pipeline.xml). Press **Ctrl+N** to create a recipe, then **Ctrl+I** to open the first PNG.
3. Choose **File → Import pipeline XML…**, select the XML and press **F5**. Expect **5 shapes · OK**. Open the second PNG and press **F5** again. Expect **2 shapes · NG**.

Current version `v2.3.0` · [Changelog](CHANGELOG.md)

[Full Workbench demo (14 s)](docs/assets/demo/readme-workflows/workbench-tour.gif) · The GIFs use screen captures from Workbench. Some shots zoom in on the results.

## What it does

- Draw a region of interest (ROI), set a threshold and check which pixels remain.
- Connect tools in a pipeline. Compare the input, mask and outlines at each step.
- Set limits for a measurement, then run the recipe on a batch of labeled images.
- Save the steps, settings and layer connections as XML. You can also use an LLM to draft XML.

## Build and Check a Recipe

To build the shape counter yourself, start with an empty recipe and the five-shape PNG.

1. Press **Ctrl+N**, name the recipe `Shape Count` and open the image with **Ctrl+I**.
2. In **Threshold**, turn off **Run on change** and set the threshold to `150`. Press **F8** to check the binary image, then choose **Add to pipeline → Add at end**.
3. In **Contour**, use the threshold output as input. Turn off **Use threshold** and leave the ROI off to search the whole image. Set the area range to **700–9,000 px²**.
4. Under **Acceptance**, choose **Detection count**. Enable **Lower** and **Upper** and set both to `5`. Press **F8** to check the outlines, then **Ctrl+Enter** to add the step.
5. Press **F5** to run both steps. Compare the source, binary image and result in the split viewer.
6. Save with **Ctrl+S**. Reopening the recipe restores its settings. Press **F5** for fresh results after changing the input or settings.
7. Load both PNGs, label them **Good** and **Bad**, then run **Batch inspection** with **F6**.

**Good/Bad** is the label you assign. **OK/NG** is the result of applying the limits. With these two images, the count is **5 · OK** and **2 · NG**.

The caliper samples 15 positions along the metal edge of a USB connector. The recipe requires at least **8 edge points**. It found **14** in the original photo (OK) and **0** in a copy with the edge digitally covered (NG).

![Caliper results for a USB port before and after digitally covering its lower edge](docs/assets/demo/readme-workflows/recipe-validation.gif)

A run can finish without a verdict if no step has acceptance limits. An execution error is reported separately. If a step returns NG, steps that need its output are skipped. Independent steps can still run.

In **N-image verification**, select a row to compare the source and detection overlay. The HTML report records why a step was skipped. If a saved image has changed, the viewer hides it. To see intermediate results omitted from a batch, select the image and run it again.

## One Image, Every Inspection Stage

![Compare Filter, Threshold, Morphology, Blob and Contour results](docs/assets/demo/readme-workflows/inspection-stages.png)

In the four-panel viewer, compare the original plate, the filtered image, the binary mask and the mask after cleanup. The [perforated plate pipeline](docs/samples/public/product/Product_Field_PerforatedPlate_Inspection.pipeline.xml) sends the same cleaned mask to **Blob** and **Contour**. Both find **34 holes**. The area limit excludes the outline around the entire image.

If the sample catalog is available, look for `Product_Field_PerforatedPlate_HoleArray`. Select a step in **Pipeline Review** to see how its settings affect the next image.

## Tool Setup and Results

To locate the corner of a USB connector, fit a line to each edge and find where the lines meet.

![Line Gauge finds 46 points and two calipers locate the virtual corner of a USB connector](docs/assets/demo/readme-workflows/tool-settings.gif)

[Watch the measurement demo (MP4)](docs/assets/demo/readme-workflows/tool-settings.mp4)

- **Line Gauge** finds **46 points** along the lower edge.
- Two **rotated calipers** fit one line to each edge. Check which points each fit used.
- Extending the lines gives a **virtual intersection** at **(49.469, 328.002) px**. The angle between them is **89.589°**.

The lines provide a reference point even where the physical corner is rounded. The last view shows the intersection after rotating and shifting the same photo.

## Chained Processing

Add **HSV Range**, **Lab ΔE** or **Local Contrast** from the tool list to create a mask. **Gray Stats** measures brightness in the selected pixels of the source image.

To count connected regions, add the mask step with **Ctrl+Enter**. Select **Blob**, check that its input is the mask and turn off **Use threshold**. Set the area limits, add the step and press **F5**.

**Capsules.** With RGB (100, 150, 40) as the reference color, a ΔE76 range of 0–25 selects **239,545 pixels**. Blob keeps **19 regions** between 8,000 and 52,000 px².

![Lab color difference mask and 19 regions within the area limits](docs/assets/demo/readme-workflows/preprocessing-chains.gif)

[Watch the color mask demo (MP4)](docs/assets/demo/readme-workflows/preprocessing-chains.mp4)

**PCB.** Local Contrast selects **35,417 pixels** at least 45 gray levels brighter than their surroundings. Blob keeps **42 regions** between 100 and 1,000,000 px².

![Local contrast mask and 42 regions on the circuit board](docs/assets/demo/readme-workflows/sample-inspections.gif)

Reflections and printed edges can also pass the filter. Each box marks one region. A product count or defect verdict needs its own criteria.

## Main Features

| Area | Description |
| --- | --- |
| Main Workspace | Open images, manage layers, zoom, pan and read pixel values |
| Layer Docking | Compare source, intermediate and final images in tabs or split views |
| Tool View | Configure thresholding, Blob, Contour, edge matching, line measurement and other inspection tools |
| PropertyGrid | Edit tool settings and measurement limits |
| Preview / Run | Run one step or the full pipeline. Some tools can also run when settings change |
| Pipeline / Recipe | Connect tools and save the inspection sequence and settings as XML |
| Pipeline Review | Review each step’s input, output, detections, measurements and verdict |
| Sample Catalog | Browse sample images, baseline Pipelines, expected results and Good/Bad pairs |
| Good/Bad Pair | Compare normal and defective samples using the same measurements |
| Learn Mode | Open guidance for Matching, Blob, Contour, Threshold, Mean, FeatureMatching, EdgeBasedMatching and Line |
| Language | Switch between Korean and English |

Pipeline Review also shows connections and branches, retained result images,
acceptance ranges and values, and parameters to adjust. Metrics include
`ResultCount`, `AreaMax`, `ScoreMax` and `LineAngleAvg`.
See the [workspace reference](docs/runbooks/BUILD.md#workspace-reference) and
[Pipeline Review image](docs/assets/demo/readme-workflows/pipeline-results.png).

## Public Samples

The [public samples](docs/samples/public/README.md) pair synthetic images with XML pipelines and expected results. Find the file paths in the [public catalog](docs/samples/OpenVisionLab.PublicSampleCatalog.csv) or [product catalog](docs/samples/OpenVisionLab.ProductSampleCatalog.csv). The local `Sample/` folder is excluded.

![Browse the public sample catalog](docs/assets/demo/readme-workflows/sample-catalog.png)

| Task | Good sample | Bad sample | Measurements |
| --- | --- | --- | --- |
| Locate a target with Matching | `Public_Matching_DiePad_Good` | `Public_Matching_DiePad_NoTarget_Bad` | `ResultCount`, `ScoreMax` |
| Count particles with Blob | `Public_Blob_Particles_Good` | `Public_Blob_Particles_Sparse_Bad` | `ResultCount` |
| Count shapes with Contour | `Public_Contour_Shapes_Good` | `Public_Contour_Shapes_Missing_Bad` | `ResultCount` |
| Segment bright pads with Threshold | `Public_Threshold_BandPads_Good` | `Public_Threshold_BandPads_Missing_Bad` | `ResultCount` |
| Check brightness with Mean | `Public_Mean_Brightness_Good` | `Public_Mean_Brightness_Dark_Bad` | `MeanValueAvg` |
| Compare feature-matching scores | `Public_Feature_Card_Good` | `Public_Feature_Card_Wrong_Bad` | `ScoreMax`, `ResultCount` |
| Compare edge-based shapes | `Public_Edge_Fiducial_Good` | `Public_Edge_Fiducial_Wrong_Bad` | `ScoreMax`, `ResultCount` |
| Measure a distance with Line | `Public_Line_Pins_Good` | `Public_Line_Pins_WidePin_Bad` | `DistanceMmAvg` |

## Build from source

Use Windows 10/11 x64 and Visual Studio 2022 17.8+ with **.NET desktop development**.
Git must be on PATH. The first NuGet restore needs internet access.

1. Clone `https://github.com/Noah8218/OpenVisionLab.git` to a short path.
2. Open `OpenVisionLab.sln` and set **OpenVisionLab** as the startup project.
3. Choose **Debug / Any CPU**, build the solution, then press **F5**.

[Full prerequisites, command-line builds and Windows Sandbox](docs/runbooks/BUILD.md).

## Documentation

Select **Guide** for the offline manual in the current UI language. Its
workflow sections and 17 Tool chapters include screenshots, numbered callouts,
steps to follow and results to check.

[User manual](docs/manual/README.md) · [Tutorial](docs/learn/OPENVISIONLAB_TUTORIAL.md) · [Learn Mode](docs/learn/README.md)
[Build](docs/runbooks/BUILD.md) · [Changelog](CHANGELOG.md) · [Documentation index](docs/README.md)

## Status and limitations

Use representative images from your own process to set acceptance limits. The examples show how the measurements respond to changes in the image. The USB example uses an edited photo to test a missing edge.

OpenVisionLab runs on Windows and uses C# and OpenCvSharp 4. LLM assistance is optional and plays no part in executing a recipe.

## Part of OpenVisionLab

| Project | What it does |
| --- | --- |
| [2D Workbench](https://github.com/Noah8218/OpenVisionLab) | Rule-based 2D inspection Recipes |
| [3D Studio](https://github.com/Noah8218/OpenVisionLab-3D-Studio) | 3D teaching, Thickness and Warpage |
| [Labeling Studio](https://github.com/Noah8218/OpenVisionLab-Labeling-Studio) | Labeling, training and model comparison |
| [Machine Studio](https://github.com/Noah8218/OpenVisionLab-Machine-Studio) | Machine simulation before hardware |
| [Vision SDK](https://github.com/Noah8218/OpenVisionLab-Vision-SDK) | Shared C# inspection library |

## License

OpenVisionLab is licensed under the [Apache License 2.0](LICENSE).

```text
This project includes software developed by 최노아(Noah-Choi).
Copyright (c) 2026 최노아(Noah-Choi).
```

Commercial use, modification and redistribution are permitted under the license
terms. Copies or substantial portions must retain `LICENSE`, [NOTICE](NOTICE),
copyright and attribution notices.

The inductor and USB examples use cropped and edited versions of Evan-Amos’s public domain photos of the [Xbox One motherboard](https://commons.wikimedia.org/wiki/File:Microsoft-Xbox-One-Motherboard-01.jpg) and [Raspberry Pi 3](https://commons.wikimedia.org/wiki/File:Raspberry-Pi-3-Flat-Top.jpg).

Capsules Normal 013 and PCB1 0011 are from [VisA](https://registry.opendata.aws/visa/) by Yang Zou et al. ([CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)). The demos show PNG conversions, masks and measurement overlays.
