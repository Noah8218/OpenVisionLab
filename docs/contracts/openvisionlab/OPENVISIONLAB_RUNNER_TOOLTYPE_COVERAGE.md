# OpenVisionLab Runner ToolType Coverage

Use the canonical names below when creating a pipeline XML. The table describes
step execution and input requirements.

## Runner-Supported ToolTypes

The canonical names and aliases below mirror `VisionPipelineValidator.SupportedToolTypes`.
Names are case-insensitive. Parameters, input layers and assets must still pass validation.
The runner accepts a trailing `Tool` on the names below. `HsvRangeTool` resolves
to `HsvRange`.

| ToolType | Accepted aliases | Main use |
|---|---|---|
| `Threshold` | — | Binary/adaptive threshold preprocessing |
| `Morphology` | — | Open, close, erode, dilate, gradient cleanup |
| `Filter` | — | Blur, Gaussian, median, bilateral preprocessing |
| `EdgeDetection` | `Edge` | Edge image generation |
| `Blob` | — | Blob candidates and area/count metrics |
| `Contour` | — | Contour candidates and area/count metrics |
| `Corner` | — | Detect corners within one or more regions and return image coordinates |
| `QrCode` | — | Detect and decode QR codes, reporting detected and decoded counts separately |
| `LineGauge` | `Line` | Edge/line detection and length/angle metrics |
| `LineDistance` | `LineDistanceGauge` | Distance between fitted lines |
| `PinArrayGap` | `AdjacentPinGap` | Adjacent pin gap measurements |
| `CurveBandProfile` | `DarkBandCurve` | Curve-band profile measurement |
| `OuterCornerIntersection` | `BrightObjectCorner` | Experimental corner intersection; outside default recommendations |
| `LineIntersection` | `LineIntersectionGauge` | Fitted-line intersection |
| `CircleGauge` | — | Circle measurement |
| `GrayRegionStatistics` | — | Gray8 intensity percentiles, contrast and clipping ratios |
| `RotatedCaliper` | — | Gray8 edge sampling and fitted line/circle geometry |
| `CaliperEdgePair` | — | Gray8 width between two edges along a directed section |
| `CaliperPairTrack` | — | Follow edge pairs across a series of cross sections |
| `GeometryMeasure` | `GeometricMeasurement` | Measure existing geometry results |
| `LineFixture` | `DualEdgeFixture` | Line-based fixture transform |
| `PointFixture` | — | Align measured points to reference coordinates, optionally fitting scale |
| `MultiMatchMean` | `MultiFixtureMean` | Brightness measurement at matched instances |
| `Matching` | `TemplateMatching` | Template matching and score metrics |
| `EdgeBasedMatching` | `EdgeBasedTemplateMatching`, `EdgeTemplateMatching` | Edge-template candidates and score metrics |
| `Mean` | — | Brightness/intensity measurement |
| `HSV` | `HsvMask`, `ColorHsv`, `ColorMask` | HSV range mask; requires color input, not a semantic color classifier |
| `HsvRange` | — | SDK BGR/RGB mask with SelectedPixelCount and SelectedFraction |
| `LabColorRange` | — | Select pixels by CIE76 color difference from an RGB reference |
| `LocalSpotRange` | — | Select pixels by signed intensity difference from their surroundings |
| `RotateScale` | `RotateAndScale` | Image rotation and scaling |
| `AffineTransform` | `Affine`, `AffineMatrix` | Affine image transform |
| `FeatureMatching` | `Feature`, `Sift` | Feature/template matching |
| `Arithmetic` | — | Operation/offset preprocessing; binary operations require the existing second-input or constant-input contract |
| `ReferenceDifference` | — | Difference from a reference image |
| `OverlayMerge` | `ResultMerge`, `MergeResult` | Merge branch overlays for review |

The [HsvRange and Blob sample](../../samples/HsvRangeBlob.README.ko.md) uses SDK color thresholds. Blob passes the image through by default. Set `OutputAcceptedMask=true` to send only accepted component pixels to the next step.

See the public [HSV color patch](../../samples/public/Public_HSV_ColorPatch.pipeline.xml)
and [arithmetic invert](../../samples/public/Public_Arithmetic_Invert.pipeline.xml)
examples for those ToolTypes.

`GrayRegionStatistics` and `RotatedCaliper` accept Gray8 input. To measure an 8-bit
BGR or BGRA layer, add `ConvertColorToGray=true` to that step's XML parameters.
The conversion ignores alpha and preserves pixel coordinates. Caliper
`UseDiagnosticOverlays=true` adds optional station diagnostics.

`CaliperEdgePair` measures one directed section across two edges in the same Gray8
frame. It accepts `ConvertColorToGray=true` for 8-bit BGR/BGRA input. Configure
each scan under `Left.` and `Right.` with either `Selection` or `Selections`.
The [slot recipe](../../samples/CaliperEdgePair.pipeline.xml) measures a dark
vertical strip across a horizontal section in pixel units. To create a 160 × 120
synthetic image and run that recipe from the repository root, use PowerShell.

```powershell
$slotImage = Join-Path ([IO.Path]::GetTempPath()) "OpenVisionLab-slot-$([guid]::NewGuid()).pgm"
$row = (0..159 | ForEach-Object { if ($_ -ge 71 -and $_ -le 91) { 30 } else { 220 } }) -join ' '
@('P2', '160 120', '255') + (@($row) * 120) | Set-Content -LiteralPath $slotImage -Encoding Ascii
dotnet run --project tools/VisionRecipeRunnerSmoke -c Release -- $slotImage docs/samples/CaliperEdgePair.pipeline.xml
```

`Ambiguous` and `NoSupportedPair` have no width or selected intersections.

## CLI detection results

The CLI reports `FinalIsNoDetection` for the last executed step and
`NoDetectionStepCount` for the whole run. A successful run can finish with zero
detections. To require at least one detection on a step that reports `ResultCount`,
set its acceptance minimum to `1`.

## Form-Only Or Demo-Only Features

These names are not supported pipeline ToolTypes. Do not emit them in pipeline XML.

| Feature name | Current recipe handling |
|---|---|
| `Histogram` | Use `Mean` or supported preprocessing where appropriate |
| `Color` / `EasyColor` | HSV range masks are supported; a semantic color classifier is not |
| `Barcode` / `EasyBarCode` | Candidate regions only; no decoder contract |
| `QR` / `EasyQRCode` | For QR decoding use the supported `QrCode` step above |
| `OCR` / `EasyOcr` | Candidate regions only; no OCR contract |

## Public sample catalog

The [public sample catalog](../../samples/OpenVisionLab.PublicSampleCatalog.csv)
includes successful runs and expected rejections. Run it with
`tools/RunVisionSampleCatalog.ps1`.
