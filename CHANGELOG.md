# Changelog

User-facing changes to OpenVisionLab. Product and dependency versioning follows
[the version policy](docs/OPENVISIONLAB_RELEASE_VERSION_POLICY.md).

## [2.5.2] - 2026-12-30

### Fixed

- Credit WPF PropertyGrid to Denys Vuika under the Apache License 2.0 in `NOTICE`. Earlier versions described the bundled property grid as the project owner's own work.
- State the OpenCvSharp license correctly as BSD 3-Clause in `NOTICE`, and ship the license texts of OpenCvSharp, OpenCV and the libraries linked with them in `licenses/OpenCvSharp` of the distribution.

## [2.5.1] - 2026-12-21

### Fixed

- Reduce handle fluctuations during repeated inspections. The Workbench and recipe runner limit OpenCV to four threads and reuse .NET workers. Launching the command-line runner for a single image can take longer.
- Check cancellation and timeouts when a step finishes. Discard late images and keep results that finished on time even if the UI receives them later.

## [2.5.0] - 2026-12-21

### Added

- Open All connections to trace inputs across the pipeline. Drag a tool icon to a later step to review an image connection before applying it.
- Run a step with just the inputs it needs. The previous full inspection result stays marked as a previous result.
- Preview a formula before linking one tool’s measurement to another tool’s settings.
- Connect measurements to later steps, combine conditions and inspect the last completed step while paused at a breakpoint.
- Draw and rotate masks in the image, compare original and processed pixels at the same zoom, and display fixture displacement.
- Compare recipe settings on the same images, review per-step timings and see what a saved checkpoint will change before restoring it.
- Inspect the selected step's input and output together and expand the area distribution from the results table.

### Changed

- Build step thumbnails on demand when you select a step or open its preview.

### Fixed

- Show incompatible units and invalid numbers while editing a link.
- Show the correct overlay sources when a recipe uses mixed separators.
- Fix an error when editing shared limits for multiple geometry measurements.
- Keep single-channel 8-bit PNG files in grayscale when opening them in the workspace.
- Save integer slider changes and show zero in the value field.
- Keep the Line thickness setting when you drag the slider or use the arrow keys.
- Preserve the original inspection image in saved run evidence and keep the review controls working when the window is detached.
- Avoid duplicate save prompts after an edit fails and ignore late progress updates after the viewer closes.

## [2.4.0] - 2026-12-16

### Added

- Edge Matching now shows the position and angle of the matched template with a rotated outline in the step output.
- Open an editable example from the gallery and run it with F5. The examples include a circuit board, capsules, and mechanical parts.
- Drag a tool between steps, choose whether to reconnect the next input, and save groups of steps for reuse. Create a checkpoint to restore edits after restarting the Workbench.
- Use a measurement from an earlier step to set a numeric parameter. Inspect pixels, line profiles, and ROI histograms, then compare results before applying new settings.
- Export a recipe with its reference files or include test images and expected results. Save an HTML report and CSV from a completed run.

### Changed

- Show input and output thumbnails, the source of each result, and why a step was skipped or a measurement was unavailable.
- Keep the pipeline visible while searching for tools. Pin the toolbox or open a favorite or recently used tool.

### Fixed

- Release the timeout timer when a step finishes so repeated inspections do not accumulate pending timers.

## [2.3.0] - 2026-12-14

### Added

- Add HSV Range, Lab Color Range, Local Spot Range, and Gray Region Statistics from the tool list. Use the range masks to find blobs or measure brightness in selected pixels of the source image.
- Add corner detection and QR reading to pipelines. Review caliper edge pairs and tracking, blob shape details, and optional subpixel contour refinement.
- Reuse line and circle intersections and point projections onto segments, circles, and arcs in downstream measurements. Align from point correspondences with optional scaling and edit measured and reference points together in Point Fixture.
- Report no detections separately from inspection judgments in the recipe runner and CLI. Circle Gauge reports the detection count and measured radius when available.

### Changed

- Integrate Vision SDK 3.6.0 and expand editing for imported XML pipeline steps in Korean and English. Suggest tool-compatible inputs and masks derived from the same source image.
- Show the selected batch row's source image and result overlay separately. HTML reports identify fixed additional inputs, the failed step, and dependent steps that were skipped.

### Fixed

- Preserve imported Edge Matching settings, HSV ranges, and branch routing during editing. Update references when steps or outputs are renamed.
- Restore display layers when reopening a recipe and exclude them from measurements. Reject measurement regions that extend into alignment padding and show Feature Matching bounds and orientation separately.
- Carry required mask, geometry, and alignment steps into batch tests. Exclude runs without a judgment from the HTML report's OK count and preserve the existing report if a fixed input has changed.

## [2.2.1] - 2026-11-29

### Fixed

- Opening an image larger than 200 megapixels (for example 18792×19859) no longer freezes the window for 15–25 seconds and uses about 7.4 GB of memory. The image header is read first and the image is refused with a message that names its size. Images up to about 150 megapixels open as before. Adding an image no longer decodes it a second time just to draw its list thumbnail.
- A JPEG that was cut off before its end (an interrupted copy) is no longer opened as a partial image and judged NG. Opening, batch inspection, sample checks and the recipe runner now report it as damaged.
- The load-failure message names the real cause: a path of 260 characters or more, an image that is too large, or a damaged JPEG. Other files keep the generic message.
- Dropping several folders or files at once now reports the total ("24 images added") instead of the count of the last folder only.
- A main image-list batch inspection (F6) is now recorded in Run History as one entry with the OK/NG/error counts and the per-image times. Labels are not used for the record.
- With no image open, the first pipeline step shows its readiness (`Input missing`) instead of an `Error` badge. Running stays blocked until an image is opened.
- Morphology kernel sizes above 99 and iteration counts above 20 are rejected before running, matching the editor ranges. A hand-edited 5001×5001 kernel with 50 iterations used to hang for more than 90 seconds.
- The recipe runner reports `Outcome=ERROR` when a step fails to execute (for example a golden-reference registration failure or a missing ROI) and keeps `Outcome=NG` for failed judgments. `Success` and the exit code are unchanged. The runner also prints `ValidationWarnings` such as one output name written by two steps.

## [2.2.0] - 2026-11-29

### Changed

- First release with a plain version number. The application, manuals and Recipe behavior are the same as `2.2.0-dev.13` below. The Release adds the `win-x64` framework-dependent ZIP built from this source.

## 2.2.0-dev.13 - 2026-11-29

- Judge detection results by sequence: an error stops the run, while OK, NG and no-detection results follow each Step's acceptance. After an NG Step, Steps that do not use its output still run and Steps that use it are marked as not run.
- Bundle Vision SDK 3.3 and let Stop and Step timeouts cancel matching, edge detection, line and other cancellable SDK Tools during F5, Batch inspection and F8.
- Fix Tool defects found while running every Tool in the application, including threshold block-size and HSV channel errors, Mean and Line acceptance evaluation, and matching messages and magnification limits.
- Create new Matching, Line, Blob, Contour and FeatureMatching Tools with internal thresholding off, and make the Matching **Fast** preset search at half size.
- Keep a Contour Step's own thresholding when it follows Blob or Mean, whose output is a copy of their input, so F5 matches F8.
- Show the input a Step actually runs on in the input selector, input preview and Step run (F8), including Steps automatically linked after preprocessing, and fix the default input when adding before the selected Step.

## 2.2.0-dev.12 - 2026-11-09

- Make Learn windows follow the selected theme, including open-window theme changes, checkbox interaction states and readable diagram values.
- Localize ROI, template, ROI-array and Auto MPoint editors and Pipeline Review results and calibration. Improve the TCP Inbox ACK header contrast.
- Keep committed threshold text, sliders, execution and saved settings consistent, and detect overly deep catalog-build paths before restore or build.

## 2.2.0-dev.11 - 2026-10-18

- Adjusted Korean introduction and recipe-instruction paragraphs after reviewing the README at a narrow GitHub width.

## 2.2.0-dev.10 - 2026-10-18

- Rewrites the English and Korean README for clearer inspection, setup and build instructions while preserving the detailed workflow, tables, commands and media.

## 2.2.0-dev.9 - 2026-10-17

- Aligns the two offline manual manifests, generated Guide headers and checksum manifest with the application version.
- Pins generated Guide HTML to CRLF and checks manual/application version agreement during readiness validation.

## 2.2.0-dev.8 - 2026-10-17

- Reduces redundant updates during image selection, tool-editor activation and log filtering.
- Improves inline tool editing, recipe transitions and inspection-result review.
- Adds a full Korean README and refreshes the screenshots and workflow recordings.

## 2.2.0-dev.7 - 2026-10-06

- Improves Recipe Manager selection and explicit work opening, preserving edits
  through cancellation and save failures.
- Modernizes shared controls and nine UI areas, and improves ROI dialog layout,
  long Tool errors, and input/output layer names.
- Fixes output-layer target synchronization and updates the main workspace,
  native Tool forms, Recipe persistence, Pipeline execution and LLM/XML review.

## 2.2.0-dev.6 - 2026-09-27

- Includes the recipe workspace sources and integration alpha.4 packages.
- Adds NuGet lock files for repeatable dependency restores.
- Clarifies the Visual Studio workload, desktop SDK and Git prerequisites for source builds.

## 2.2.0-dev.5 - 2026-09-17

### Added

- Added fail-closed 2D runtime qualification for checkout commit and entry
  assembly length/SHA-256 before cross-repository process launch.
- Extended the separate-EXE integration smoke report with profile, source/recipe
  identity, source dimensions, and screenshot evidence.

## 2.2.0-dev.4 - 2026-09-16

### Added

- Added typed 2D C# consumer outcomes, retry/fault-injection, input identity,
  and output-allocation checks.

### Changed

- Aligned application, shell caption, integration contracts, offline manuals,
  README, and generated manual manifests to `2.2.0-dev.4`.


## 2.2.0-dev.3 - 2026-09-16

### Added

- Evidence-constrained locator teaching, operator review-decision gating, and a
  correlated 2D handoff path were added without making LLM support a runtime
  prerequisite.
- External 2D image-buffer/projection consumer samples and deterministic
  cross-process evidence paths were added for bounded integration review.
- Added 2D integration checks and output-allocation checks before execution.

### Changed

- Pipeline Review, Recipe switching, N-image verification, docking, Tool
  interaction, and workspace restoration were hardened for clearer and more
  stable operator workflows.
- Pipeline storage/recovery and original/effective execution provenance now
  fail closed and preserve reusable run evidence.

### Fixed

- Image/SDK Tool ownership, bitmap row copying, OpenGL cleanup, viewer
  coordinates, and review reopen/startup performance were corrected within the
  affected workflows.
- Unused or forbidden external DLLs were removed and retained dependency NOTICE
  coverage is enforced by the candidate gate.


## 2.2.0-dev.2 - 2026-09-10

### Changed

- 정량 folder audit를 기준으로 `OpenVisionLab.Docking.Controls`의 계약,
  모델, document, workspace, guide, layer-docking, converter, WPF View 파일을
  책임별 하위 폴더로 정리했습니다.
- namespace, public docking contract, XAML binding/resource URI, Recipe/XML,
  explicit Preview/Run 동작은 유지했습니다. smoke harness와 `Common`은 경로
  계약을 확인한 뒤 후속 검토 대상으로 남겼습니다.
- Preserved the Image → Layer → Tool → Inspection → Pipeline → Recipe → Result → Review flow.

## 2.2.0-dev.1 - 2026-09-09

### Highlights

- Dev 검증 기준을 `2.2.0-dev.1`로 정렬하고 애플리케이션·오프라인 매뉴얼·
  TCP integration identity가 같은 후보 버전을 사용하도록 했습니다.
- ImageCanvas, Image Compare, Recipe 실행·검증, Shell, PropertyGrid, Learn,
  Pipeline Review, and namespace ownership boundaries를 기존 Recipe/XML 및
  명시적 Preview/Run 계약 안에서 연결했습니다.

## 2.1.0-rc.1 - 2026-08-05

### Highlights

- OpenVisionLab을 PropertyGrid teaching, Pipeline composition, explicit
  Preview/Run, result review, N-sample validation, and saved Recipe 흐름의
  rule-based vision workbench로 정리했습니다.
- 한국어와 영어 UI에 맞춰 선택되는 해시 검증 오프라인 가이드와 별도
  Learn 화면을 제공합니다.
- Recipe Manager 요약/고급 검토, Pipeline Review, Validation Set, Run
  History, 공개 샘플과 결과 증거 흐름을 연결했습니다.
- 큰 모니터와 서로 다른 작업 영역에서 전체 셸을 함께 확대하는 반응형
  배율을 적용했습니다.

### Changed

- 기존 Library-Noah 연결을 manifest-verified OpenVisionLab Vision SDK
  `3.0.0`으로 전환했습니다.
- SDK에서 제거된 WPF bitmap converter는 애플리케이션 소유 호환 경계로
  유지하고, detected-point Affine metadata는 SDK의 strict parameter gate
  전에 애플리케이션에서 처리합니다.
- Visual Studio 2022 17.8+의 .NET desktop development workload와 호환되는
  .NET SDK 선택·소스 빌드 경로를 제공합니다.

### Product Direction

- OpenVisionLab은 OpenCvSharp4 기반 deterministic rule-based vision recipe
  workbench입니다.
- LLM XML authoring은 선택적인 maintenance-mode 보조 기능이며 정상 사용의
  전제 조건이 아닙니다.
