using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace OpenVisionLab
{
    public enum OpenVisionLanguage
    {
        Korean,
        English
    }

    public static class OpenVisionLanguageService
    {
        private const string ConfigDirectoryName = "CONFIG";
        private const string CatalogFileName = "localization_catalog.tsv";
        private const string LanguageFileName = "language.txt";

        private static readonly object SyncRoot = new object();
        private static string configuredConfigDirectory = string.Empty;
        private static readonly Dictionary<string, OpenVisionLocalizationEntry> Entries = new Dictionary<string, OpenVisionLocalizationEntry>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, DefaultCatalogMigration> DefaultCatalogMigrations = new Dictionary<string, DefaultCatalogMigration>(StringComparer.OrdinalIgnoreCase)
        {
            {
                "Workbench.Action.ImagesOpeningFormat",
                new DefaultCatalogMigration("이미지 {0}장을 여는 중…", "Opening {0} images…")
            },
            {
                "Workbench.Action.ImagesAddedFormat",
                new DefaultCatalogMigration("이미지 {0}장 추가", "Added {0} images")
            },
            {
                "Workbench.Run.ImageCountFormat",
                new DefaultCatalogMigration("{0}장", "{0} images")
            },
            {
                "VisionTool.Preset.Matching.Fast.Description",
                new DefaultCatalogMigration("빠른 확인: 작업 배율 축소, 엄격한 1개 후보", "Lower work scale and one strict match. Use for quick screening before tuning.")
            },
            {
                "VisionTool.ParameterGuide.Matching.Magnification.Risk",
                new DefaultCatalogMigration(
                    "0 이하는 실행 전 실패합니다. 지나치게 크면 작업 이미지나 템플릿이 비거나 작은 특징이 사라져 미검출·위치 오차가 생길 수 있습니다. Scale search의 최소/최대 배율과 혼동하지 마세요.",
                    "Zero or negative values fail before execution. An excessive divisor can empty the working image/template or erase small features, causing misses or position error. Do not confuse it with the minimum/maximum target scale search.")
            },
            {
                "Workbench.Batch.LabelSummary",
                new DefaultCatalogMigration("판정 일치 {0}/{1} · 과검 {2} · 미검 {3}", "Label agreement {0}/{1} · Over-rejection {2} · Misses {3}")
            },
            {
                "PropertyGrid.Search.NoResults",
                new DefaultCatalogMigration("'{0}'\uC5D0 \uD574\uB2F9\uD558\uB294 \uD30C\uB77C\uBBF8\uD130\uAC00 \uC5C6\uC2B5\uB2C8\uB2E4. Esc \uD0A4\uB85C \uAC80\uC0C9\uC744 \uC9C0\uC6B8 \uC218 \uC788\uC2B5\uB2C8\uB2E4.", "No properties match '{0}'. Press Esc to clear the search.")
            },
            {
                "PropertyGrid.Type.ContourProperty.EPSILON.DisplayName",
                new DefaultCatalogMigration("\uADFC\uC0AC \uD5C8\uC6A9 \uC624\uCC28", "Approximation epsilon")
            },
            {
                "PropertyGrid.Property.COARSE_ANGLE_TOP_K.DisplayName",
                new DefaultCatalogMigration("1\uCC28 \uD6C4\uBCF4 \uAC01\uB3C4 \uC218", "Coarse angle candidates")
            },
            {
                "PropertyGrid.Property.PYRAMID_POSITION_MIN_SCORE.DisplayName",
                new DefaultCatalogMigration("\uC704\uCE58 \uD6C4\uBCF4 \uCD5C\uC18C \uC810\uC218", "Minimum position candidate score")
            },
            {
                "PropertyGrid.Property.ALLOW_GLOBAL_POLARITY_REVERSAL.DisplayName",
                new DefaultCatalogMigration("\uC804\uCCB4 \uADF9\uC131 \uBC18\uC804 \uD5C8\uC6A9", "Allow global polarity reversal")
            },
            {
                "PropertyGrid.Type.EdgeBasedMatchingProperty.AUTO_MPOINT_MIN_REPRESENTATIVE_IMAGES.DisplayName",
                new DefaultCatalogMigration("\uCD5C\uC18C \uB300\uD45C \uC774\uBBF8\uC9C0 \uC218", "Min representative images")
            },
            {
                "PropertyGrid.Type.EdgeBasedMatchingProperty.AUTO_MPOINT_MIN_REPRESENTATIVE_SUCCESS_RATE.DisplayName",
                new DefaultCatalogMigration("\uCD5C\uC18C \uB300\uD45C \uC131\uACF5\uB960", "Min representative success")
            },
            {
                "PropertyGrid.Property.CONTOUR_APPROXIMATION_MODE.DisplayName",
                new DefaultCatalogMigration("\uC724\uACFD\uC810 \uADFC\uC0AC \uBC29\uC2DD", "Contour approximation mode")
            },
            {
                "PropertyGrid.Property.MIN_GRADIENT_MAGNITUDE.DisplayName",
                new DefaultCatalogMigration("\uCD5C\uC18C \uAE30\uC6B8\uAE30 \uD06C\uAE30", "Minimum gradient magnitude")
            },
            {
                "PropertyGrid.Property.HYBRID_VERIFY_TOP_N.DisplayName",
                new DefaultCatalogMigration("\uD558\uC774\uBE0C\uB9AC\uB4DC \uAC80\uC99D \uD6C4\uBCF4 \uC218", "Hybrid verification candidates")
            },
            {
                "PropertyGrid.Property.HYBRID_VERIFY_IMAGE_WEIGHT.DisplayName",
                new DefaultCatalogMigration("\uC601\uC0C1 \uC720\uC0AC\uB3C4 \uAC00\uC911\uCE58", "Image similarity weight")
            },
            {
                "PropertyGrid.Property.MinimumValidPixelRatio.DisplayName",
                new DefaultCatalogMigration("\uCD5C\uC18C \uC720\uD6A8 \uD53D\uC140 \uBE44\uC728", "Minimum valid pixel ratio")
            },
            {
                "ToolView.NoOutputImageDetail",
                new DefaultCatalogMigration(
                    "\uBBF8\uB9AC\uBCF4\uAE30\uB97C \uC2E4\uD589\uD558\uBA74 \uACB0\uACFC \uC774\uBBF8\uC9C0\uAC00 \uD45C\uC2DC\uB429\uB2C8\uB2E4.",
                    "Run Preview to display a result image.")
            },
            {
                "PropertyGrid.Property.USE_ADAPTIVE_THRESHOLD.DisplayName",
                new DefaultCatalogMigration(
                    "\uC801\uC751\uD615 \uC774\uC9C4\uD654 \uC0AC\uC6A9",
                    "Use adaptive threshold")
            },
            {
                "PropertyGrid.Type.ContourProperty.USE_APPROXPOLYDP.DisplayName",
                new DefaultCatalogMigration("\uB2E4\uAC01\uD615 \uCD94\uAC00 \uADFC\uC0AC", "Additional polygon approximation")
            },
            {
                "PropertyGrid.Type.ContourProperty.ApproximationModes.DisplayName",
                new DefaultCatalogMigration("\uC724\uACFD\uC810 \uADFC\uC0AC \uBC29\uC2DD", "Contour approximation mode")
            },
            {
                "PropertyGrid.Property.USE_COARSE_TO_FINE_ANGLE_SEARCH.DisplayName",
                new DefaultCatalogMigration("\uB2E8\uACC4\uC801 \uAC01\uB3C4 \uD0D0\uC0C9", "Coarse-to-fine angle search")
            },
            {
                "PropertyGrid.Property.USE_PYRAMID_POSITION_PROPOSAL.DisplayName",
                new DefaultCatalogMigration("\uD53C\uB77C\uBBF8\uB4DC \uC704\uCE58 \uD6C4\uBCF4 \uC0AC\uC6A9", "Use pyramid position proposals")
            },
            {
                "PropertyGrid.Property.ShowAdvancedSettings.DisplayName",
                new DefaultCatalogMigration("\uACE0\uAE09 \uC124\uC815 \uD45C\uC2DC", "Show advanced settings")
            },
            {
                "PropertyGrid.Property.PATTERN_PATH.DisplayName",
                new DefaultCatalogMigration("\uD328\uD134 \uACBD\uB85C", "Pattern path")
            },
            {
                "PropertyGrid.Property.USE_CANNY.DisplayName",
                new DefaultCatalogMigration("Canny \uC0AC\uC6A9", "Use canny")
            },
            {
                "VisionTool.Line.SettingLabel",
                new DefaultCatalogMigration("\uB77C\uC778", "Setting")
            },
            {
                "PipelineReview.Validation",
                new DefaultCatalogMigration(
                    "\uAC80\uC99D",
                    "Validation")
            },
            {
                "PipelineReview.Result",
                new DefaultCatalogMigration(
                    "\uACB0\uACFC",
                    "Result")
            },
            {
                "PipelineReview.ObjectInspector.Title",
                new DefaultCatalogMigration(
                    "\uAC1D\uCCB4 \uACB0\uACFC",
                    "Object Results")
            },
            {
                "PipelineReview.ObjectInspector.CountFormat",
                new DefaultCatalogMigration(
                    "\uAC1D\uCCB4 {0} / \uD1B5\uACFC {1} / \uC81C\uC678 {2}",
                    "Objects {0} / accepted {1} / rejected {2}")
            },
            {
                "VisionTool.Preset.Detail",
                new DefaultCatalogMigration(
                    "\uD504\uB9AC\uC14B\uC740 PropertyGrid \uAC12\uB9CC \uBC14\uAFC9\uB2C8\uB2E4. \uBBF8\uB9AC\uBCF4\uAE30\uB85C \uAC80\uC99D\uD558\uC138\uC694.",
                    "Choose a starting point. It updates PropertyGrid values only; run Preview to verify.")
            },
            {
                "VisionTool.Preset.AppliedDetailFormat",
                new DefaultCatalogMigration(
                    "{0} \uC801\uC6A9\uB428 / \uBBF8\uB9AC\uBCF4\uAE30\uB85C \uAC80\uC99D\uD558\uC138\uC694.",
                    "{0} applied. Run Preview to verify.")
            },
            {
                "VisionTool.Preset.Line.Precise.Description",
                new DefaultCatalogMigration(
                    "Line \uC815\uBC00 \uAC80\uC0AC: \uB0AE\uC740 \uB300\uBE44, \uCD18\uCD18\uD55C \uC2A4\uCE94, \uD54F\uB77C\uC778 \uD655\uC7A5, \uD3C9\uADE0 \uD544\uD130 \uC801\uC6A9",
                    "Lower contrast, denser scan lines, fit-line extension, and average filtering for final tuning.")
            },
            {
                "PropertyGrid.Property.AVERAGE_Diff.DisplayName",
                new DefaultCatalogMigration(
                    "\uD3C9\uADE0 \uCC28\uC774",
                    "Average diff")
            },
            {
                "PropertyGrid.Property.MinimumSourceTriangleArea.DisplayName",
                new DefaultCatalogMigration(
                    "\uCD5C\uC18C \uC18C\uC2A4 \uC0BC\uAC01\uD615 \uBA74\uC801",
                    "Minimum source triangle area",
                    ("\uC18C\uC2A4 \uC0BC\uAC01\uD615 \uCD5C\uC18C\uAC12", "Source triangle minimum"),
                    ("소스 삼각형 최소값", "Min source triangle"))
            },
            {
                "PropertyGrid.Property.MinimumDestinationTriangleArea.DisplayName",
                new DefaultCatalogMigration(
                    "\uCD5C\uC18C \uBAA9\uD45C \uC0BC\uAC01\uD615 \uBA74\uC801",
                    "Minimum destination triangle area",
                    ("\uBAA9\uD45C \uC0BC\uAC01\uD615 \uCD5C\uC18C\uAC12", "Target triangle minimum"),
                    ("목표 삼각형 최소값", "Min target triangle"))
            },
            {
                "PropertyGrid.Property.USE_AVERAGE_FILTER.DisplayName",
                new DefaultCatalogMigration(
                    "\uD3C9\uADE0 \uD544\uD130 \uC0AC\uC6A9",
                    "Use average filter",
                    ("\uD638\uD658(\uBBF8\uC801\uC6A9) \u00B7 \uD3C9\uADE0 \uD544\uD130", "Compatibility (inactive) \u00B7 Average filter"))
            },
            {
                "PropertyGrid.Property.AVERAGE_FILTER_TYPE.DisplayName",
                new DefaultCatalogMigration(
                    "\uD3C9\uADE0 \uD544\uD130 \uD0C0\uC785",
                    "Average filter type")
            },
            {
                "PropertyGrid.Property.SHOW_VERTICAL_LINE.DisplayName",
                new DefaultCatalogMigration(
                    "\uC2A4\uCE94 \uB77C\uC778 \uD45C\uC2DC",
                    "Show scan line",
                    ("\uB808\uAC70\uC2DC \uD45C\uC2DC \u00B7 \uC2A4\uCE94 \uB77C\uC778", "Legacy draw \u00B7 Scan line"),
                    ("\uB808\uAC70\uC2DC \uD45C\uC2DC \u00B7 \uC2A4\uCE94 \uB77C\uC778", "Legacy scan line"))
            },
            {
                "PropertyGrid.Property.SHOW_EDGE.DisplayName",
                new DefaultCatalogMigration(
                    "\uC5E3\uC9C0 \uD45C\uC2DC",
                    "Show edge",
                    ("\uB808\uAC70\uC2DC \uD45C\uC2DC \u00B7 \uC5E3\uC9C0", "Legacy draw \u00B7 Edge"),
                    ("\uB808\uAC70\uC2DC \uD45C\uC2DC \u00B7 \uC5D0\uC9C0", "Legacy draw \u00B7 Edge"))
            },
            {
                "PropertyGrid.Property.SHOW_CONTOUR.DisplayName",
                new DefaultCatalogMigration(
                    "\uCEE8\uD22C\uC5B4 \uB77C\uC778 \uD45C\uC2DC",
                    "Show contour line",
                    ("\uB808\uAC70\uC2DC \uD45C\uC2DC \u00B7 \uC5F0\uACB0\uC120", "Legacy draw \u00B7 Contour"))
            },
            {
                "PropertyGrid.Property.SHOW_FITLINE.DisplayName",
                new DefaultCatalogMigration(
                    "\uD53C\uD305 \uB77C\uC778 \uD45C\uC2DC",
                    "Show fit line",
                    ("\uB808\uAC70\uC2DC \uD45C\uC2DC \u00B7 \uD53C\uD305\uC120", "Legacy draw \u00B7 Fit line"))
            },
            {
                "VisionTool.Preset.Blob.Basic.Description",
                new DefaultCatalogMigration(
                    "Blob \uAE30\uBCF8 \uAC80\uC0AC: \uC911\uAC04 \uBA74\uC801 \uAE30\uC900\uACFC \uB2E8\uC21C \uC774\uC9C4\uD654\uB85C \uC2DC\uC791",
                    "Start with thresholded bright/dark regions and a medium area filter.")
            },
            {
                "VisionTool.Preset.Blob.Fast.Description",
                new DefaultCatalogMigration(
                    "Blob \uBE60\uB978 \uAC80\uC0AC: \uC791\uC740 \uB178\uC774\uC988\uB97C \uBB34\uC2DC\uD558\uB3C4\uB85D \uBA74\uC801 \uAE30\uC900\uC744 \uB192\uC784",
                    "Ignore small noise with a larger area floor and simple thresholding.")
            },
            {
                "VisionTool.Preset.Blob.Precise.Description",
                new DefaultCatalogMigration(
                    "Blob \uC815\uBC00 \uAC80\uC0AC: \uC791\uC740 \uC601\uC5ED\uB3C4 \uBCF4\uB3C4\uB85D \uBA74\uC801 \uAE30\uC900\uC744 \uB0AE\uCD94\uACE0 \uC801\uC751\uD615 \uC774\uC9C4\uD654 \uC0AC\uC6A9",
                    "Keep smaller regions and enable adaptive thresholding for uneven lighting.")
            },
            {
                "PipelineReview.FixtureDesigner.RelationshipFormat",
                new DefaultCatalogMigration(
                    "{0}: {1:00} {2} → {3:00} {4} → {5:00} {6} / ROI {7}",
                    "{0}: {1:00} {2} -> {3:00} {4} -> {5:00} {6} / ROI {7}")
            },
            {
                "PipelineReview.FixtureDesigner.SourceLayerFormat",
                new DefaultCatalogMigration(
                    "{0} / 기준 ROI {1} 변환",
                    "{0} / transformed from ROI {1}")
            },
            {
                "PipelineReview.FixtureDesigner.NormalizedLayerFormat",
                new DefaultCatalogMigration(
                    "{0} / ROI {1}",
                    "{0} / ROI {1}")
            },
            {
                "VisionTest.OutputLayer",
                new DefaultCatalogMigration(
                    "출력 레이어",
                    "Output Layer",
                    ("결과 쓰기 레이어", "Result Write Layer"))
            },
            {
                "VisionTest.CreateOutputLayer",
                new DefaultCatalogMigration(
                    "새 출력 레이어를 생성합니다.",
                    "Create Output Layer")
            },
            {
                "Pipeline.WorkflowHint",
                new DefaultCatalogMigration(
                    "Preview는 여기에서만 확인하고, Publish Result가 메인 작업영역을 업데이트합니다.",
                    "Run Preview stays here; Publish Result updates the main workspace.")
            },
            {
                "Pipeline.NewStepTool",
                new DefaultCatalogMigration(
                    "새 Step Tool",
                    "New Step Tool",
                    ("새 Step 도구", "New Step Tool"))
            },
            {
                "Menu.Settings",
                new DefaultCatalogMigration(
                    "다국어 편집",
                    "Localization Editor")
            },
            {
                "PipelineSamples.btnOpenCatalog.Text",
                new DefaultCatalogMigration(
                    "열기 + Preview",
                    "Open + Preview")
            },
            {
                "PipelineSamples.btnOpenCatalog.ToolTip",
                new DefaultCatalogMigration(
                    "선택한 샘플 이미지와 파이프라인을 열고 Preview를 실행합니다.",
                    "Open the selected sample image and pipeline, then run Preview.",
                    ("선택한 샘플 이미지와 파이프라인을 열고 미리보기를 실행합니다.", "Open the selected sample image and pipeline, then run Preview."))
            },
            {
                "PipelineSamples.OpenPreviewAction",
                new DefaultCatalogMigration(
                    "동작: 열기 + Preview는 이 이미지와 레시피를 불러온 뒤 Pipeline에서 Preview를 실행합니다.",
                    "Action: Open + Preview loads this image and recipe, then runs preview in Pipeline.")
            },
            {
                "Shell.WorkspaceEmptyGuideButton",
                new DefaultCatalogMigration(
                    "가이드 보기",
                    "View Guide")
            },
            {
                "Shell.WorkspaceEmptyDetail",
                new DefaultCatalogMigration(
                    "이미지를 로드하거나 샘플을 열어 테스트를 시작하십시오.",
                    "Load an image or open a sample to start testing.")
            },
            {
                "Shell.WorkspaceEmptyStepLoadTitle",
                new DefaultCatalogMigration(
                    "1. 이미지 로드",
                    "1. Load image")
            },
            {
                "Shell.WorkspaceEmptyStepLoadDetail",
                new DefaultCatalogMigration(
                    "Main 레이어에 검사할 이미지를 엽니다.",
                    "Open the image to inspect into the Main layer.")
            },
            {
                "Shell.WorkspaceEmptyStepSelectTitle",
                new DefaultCatalogMigration(
                    "2. 도구 선택",
                    "2. Select tool",
                    ("2. 도구 설정", "2. Configure tool"))
            },
            {
                "Shell.WorkspaceEmptyStepSelectDetail",
                new DefaultCatalogMigration(
                    "왼쪽 목록에서 스레시홀드, 매칭, 라인 같은 도구를 선택합니다.",
                    "Choose Threshold, Matching, Line, or another tool from the left list.",
                    ("검사 목적에 맞는 도구를 열고 PropertyGrid 값을 조정합니다.", "Open the tool for the inspection goal and adjust its PropertyGrid values."))
            },
            {
                "Shell.WorkspaceEmptyStepPreviewTitle",
                new DefaultCatalogMigration(
                    "3. 미리보기 확인",
                    "3. Check preview")
            },
            {
                "Shell.WorkspaceEmptyStepPreviewDetail",
                new DefaultCatalogMigration(
                    "결과를 확인한 뒤 검증된 Step을 파이프라인에 추가합니다.",
                    "Check the result, then add the verified step to the pipeline.")
            },
            {
                "Shell.WorkspaceEmptyLogHint",
                new DefaultCatalogMigration(
                    "이미지를 불러오면 이 영역에서 확대, 이동, 픽셀 값을 확인하고 하단 실행 로그에서 상태를 추적합니다.",
                    "After loading an image, use this area for zoom, pan, pixel values, and the Run Log for state tracking.",
                    ("처음이면 Learn과 공개 샘플로 익히십시오. 실제 이미지를 연 뒤에는 확대, 이동, 픽셀 값과 실행 로그로 근거를 확인합니다.", "Start with Learn and public samples. For real images, use zoom, pan, pixel values, and the Run Log to inspect the evidence."))
            },
            {
                "Shell.WorkspaceStatus.SampleRoute",
                new DefaultCatalogMigration(
                    "Pipeline Review \uB610\uB294 \uCCAB Step \uC5F4\uAE30",
                    "Open Pipeline Review or the first step")
            },
            // Legacy CONFIG values with implementation terms are kept only for migration to neutral Shell.Ready* defaults.
            {
                "Shell.ReadyFoundation",
                new DefaultCatalogMigration(
                    "준비 | WPF 셸 기반",
                    "Ready | WPF shell foundation")
            },
            {
                "Shell.ReadySelectedFormat",
                new DefaultCatalogMigration(
                    "준비 | WPF 셸 기반 | 선택: {0}",
                    "Ready | WPF shell foundation | Selected: {0}")
            },
            {
                "Shell.RouteEmpty",
                new DefaultCatalogMigration(
                    "경로: Main -> -",
                    "Route: Main -> -")
            },
            {
                "Shell.RouteFormat",
                new DefaultCatalogMigration(
                    "경로: Main -> {0}",
                    "Route: Main -> {0}")
            },
            {
                "Shell.PendingTool.NavStatus",
                new DefaultCatalogMigration(
                    "\uC804\uD658",
                    "WPF",
                    ("준비", "Pending"))
            },
            {
                "Shell.PendingTool.NavDescription",
                new DefaultCatalogMigration(
                    "WPF \uD654\uBA74 \uC804\uD658 \uB300\uC0C1\uC785\uB2C8\uB2E4.",
                    "WPF view migration target.",
                    ("도구 화면을 준비 중입니다.", "Tool view is being prepared."))
            },
            {
                "Shell.PendingTool.Status",
                new DefaultCatalogMigration(
                    "WPF \uC804\uD658 \uB300\uC0C1",
                    "WPF migration target")
            },
            {
                "Shell.PendingTool.Message",
                new DefaultCatalogMigration(
                    "\uC774 \uB3C4\uAD6C\uB294 WPF \uC804\uC6A9 \uD654\uBA74\uC73C\uB85C \uC804\uD658 \uC911\uC785\uB2C8\uB2E4. \uC804\uD658 \uC644\uB8CC \uD6C4 \uC774 \uCC3D\uC5D0\uC11C \uBC14\uB85C \uC2E4\uD589\uB429\uB2C8\uB2E4.",
                    "This tool is being moved to a WPF-only view. It will run from this window after migration.")
            },
            {
                "PipelineReview.Guide.OkNext",
                new DefaultCatalogMigration(
                    "\uCD9C\uB825 \uC774\uBBF8\uC9C0 \uD655\uC778 \uD6C4 \uB2E4\uC74C Step\uC73C\uB85C \uC9C4\uD589",
                    "Check the output image, then continue to the next step",
                    ("출력 확인 후 다음 Step", "Check output, then next step"))
            },
            {
                "PipelineReview.Guide.OkFinalNext",
                new DefaultCatalogMigration(
                    "\uCD9C\uB825 \uC774\uBBF8\uC9C0, \uC9C0\uD45C, Good/Bad \uC30D\uC744 \uBE44\uAD50\uD55C \uB4A4 Pipeline \uC2B9\uC778",
                    "Compare output, metrics, and the Good/Bad pair before accepting the pipeline",
                    ("출력/지표/Good-Bad 비교 후 승인", "Compare output/metrics/pair, then accept"))
            },
            {
                "PipelineReview.Guide.NgNext",
                new DefaultCatalogMigration(
                    "Tool \uD30C\uB77C\uBBF8\uD130 \uB610\uB294 \uB77C\uC6B0\uD2B8 \uC870\uC815 \uD6C4 \uB2E4\uC2DC \uB9AC\uBDF0",
                    "Adjust the tool parameters or route, then run review again")
            },
            {
                "PipelineReview.Metric.MeanValueAvg",
                new DefaultCatalogMigration(
                    "\uD3C9\uADE0 \uBC1D\uAE30",
                    "Mean Avg")
            },
            {
                "PipelineReview.Metric.DistanceMmAvg",
                new DefaultCatalogMigration(
                    "\uD3C9\uADE0 \uAC70\uB9AC(mm)",
                    "Distance Avg (mm)")
            },
            {
                "PropertyGrid.Type.FeatureMatchingProperty.SCORE_MIN.DisplayName",
                new DefaultCatalogMigration(
                    "\uCD5C\uC18C \uB9E4\uCE6D \uC810\uC218",
                    "Min match score")
            },
            {
                "PropertyGrid.Type.FeatureMatchingProperty.SCORE_MIN.Description",
                new DefaultCatalogMigration(
                    "\uD2B9\uC9D5 \uB9E4\uCE6D \uACB0\uACFC\uB85C \uC778\uC815\uD560 \uCD5C\uC18C \uC810\uC218\uC785\uB2C8\uB2E4. \uB192\uC744\uC218\uB85D \uC57D\uD55C \uD2B9\uC9D5\uC810 \uB9E4\uCE6D\uC744 \uB354 \uC5C4\uACA9\uD558\uAC8C \uC81C\uC678\uD569\uB2C8\uB2E4.",
                    "Minimum score accepted as a feature match. Higher values reject weak feature matches more strictly.")
            },
            {
                "VisionTool.Preset.FeatureMatching.Fast.Description",
                new DefaultCatalogMigration(
                    "\uBE60\uB978 \uD2B9\uC9D5 \uD655\uC778: \uB354 \uC5C4\uACA9\uD55C Ratio\uC640 \uB113\uC740 \uAE30\uD558 \uD5C8\uC6A9 \uC624\uCC28",
                    "Stricter feature ratio with wider geometry tolerance for quick checks.")
            },
            {
                "VisionTool.Preset.FeatureMatching.Precise.Description",
                new DefaultCatalogMigration(
                    "\uC815\uBC00 \uD2B9\uC9D5 \uD655\uC778: \uB354 \uB9CE\uC740 \uD2B9\uC9D5 \uD6C4\uBCF4\uC640 \uC5C4\uACA9\uD55C \uAE30\uD558 \uAC80\uC99D",
                    "Looser feature ratio with tighter geometry validation for final tuning.")
            },
            {
                "PipelineReview.FixtureTeach.Waiting",
                new DefaultCatalogMigration(
                    "\uAE30\uC900 \uC774\uBBF8\uC9C0\uC5D0\uC11C \uB9AC\uBDF0 \uC2E4\uD589 \uD6C4 Matching 1\uAC1C\uB97C \uD655\uC778\uD558\uC2ED\uC2DC\uC624. \uC18C\uBE44 Step ROI\uB294 \uBCC0\uACBD\uB418\uC9C0 \uC54A\uC2B5\uB2C8\uB2E4.",
                    "Run Review on the reference image and verify one match. Consumer ROI stays unchanged.",
                    ("리뷰 실행 후 Matching 결과 1개를 확인하십시오.", "Run Review and verify one Matching result."))
            },
            {
                "PipelineReview.FixtureTeach.ReadyFormat",
                new DefaultCatalogMigration(
                    "X {0} / Y {1} / {2}\uB3C4 \u00B7 \uAE30\uC900 \uC774\uBBF8\uC9C0 \uD655\uC778",
                    "X {0} / Y {1} / {2} deg. Confirm the reference image.")
            },
            {
                "PipelineReview.FixtureTeach.SavedFormat",
                new DefaultCatalogMigration(
                    "X {0} / Y {1} / {2}\uB3C4 \uC800\uC7A5 \u00B7 ROI \uC720\uC9C0 \u00B7 \uB9AC\uBDF0 \uC7AC\uC2E4\uD589",
                    "Saved X {0} / Y {1} / {2} deg. ROI kept; run review again.")
            },
            {
                "PipelineReview.FixtureTeach.ReadyWithDimensionsFormat",
                new DefaultCatalogMigration(
                    "X {0} / Y {1} / {2}\uB3C4 / {3}\uBC30 / \uAE30\uC900 {4} x {5} \u00B7 \uAE30\uC900 \uC774\uBBF8\uC9C0 \uD655\uC778",
                    "X {0} / Y {1} / {2} deg / scale {3} / reference {4} x {5}. Confirm the reference image.")
            },
            {
                "PipelineReview.FixtureTeach.SavedWithDimensionsFormat",
                new DefaultCatalogMigration(
                    "X {0} / Y {1} / {2}\uB3C4 / {3}\uBC30 / \uAE30\uC900 {4} x {5} \uC800\uC7A5 \u00B7 \uB9AC\uBDF0 \uC7AC\uC2E4\uD589",
                    "Saved X {0} / Y {1} / {2} deg / scale {3} / reference {4} x {5}. Run review again.")
            },
            {
                "PipelineReview.FixtureTeach.RunRequired",
                new DefaultCatalogMigration(
                    "\uCC38\uC870 \uC800\uC7A5\uB428 / \uB9AC\uBDF0 \uC7AC\uC2E4\uD589 \uD544\uC694",
                    "Reference saved / run review required")
            },
            {
                "VisionTool.AutoMPoint.Title",
                new DefaultCatalogMigration(
                    "Auto MPoint 패턴 제안",
                    "Auto MPoint pattern suggestions")
            },
            {
                "VisionTool.AutoMPoint.Suggested",
                new DefaultCatalogMigration(
                    "제안 후보",
                    "Suggested")
            },
            {
                "VisionTool.AutoMPoint.Analyze",
                new DefaultCatalogMigration(
                    "후보 분석",
                    "Analyze candidates")
            },
            {
                "VisionTool.AutoMPoint.AnalyzeToolTip",
                new DefaultCatalogMigration(
                    "현재 입력 이미지와 PropertyGrid 조건으로 패턴 후보를 분석합니다. Preview/Run 또는 레이어 변경은 실행하지 않습니다.",
                    "Analyze pattern candidates from the current input and PropertyGrid settings. This does not run Preview/Run or change layers.")
            },
            {
                "VisionTool.AutoMPoint.Ready",
                new DefaultCatalogMigration(
                    "PropertyGrid에서 분석 조건을 정한 뒤 후보 분석을 명시적으로 실행하십시오.",
                    "Set the analysis conditions in PropertyGrid, then analyze candidates explicitly.")
            },
            {
                "VisionTool.AutoMPoint.Analyzing",
                new DefaultCatalogMigration(
                    "후보를 분석하고 합성 재배치 정밀도·고유성·속도를 검증하는 중입니다.",
                    "Analyzing candidates and checking synthetic relocation precision, uniqueness, and runtime.")
            },
            {
                "VisionTool.AutoMPoint.SuccessFormat",
                new DefaultCatalogMigration(
                    "제안 후보 {0}개입니다. 드로잉과 수치를 검토한 뒤 하나를 선택해 적용하고, Preview는 별도로 실행하십시오.",
                    "{0} suggestions found. Review the drawing and metrics, apply one, then run Preview separately.")
            },
            {
                "ToolView.AddPipeline",
                new DefaultCatalogMigration(
                    "\uD30C\uC774\uD504\uB77C\uC778 \uCD94\uAC00",
                    "Add Pipeline")
            },
            {
                "VisionMenu.Threshold",
                new DefaultCatalogMigration(
                    "\uc2a4\ub808\uc2dc\ud640\ub4dc",
                    "Threshold")
            },
            {
                "VisionMenu.Blob",
                new DefaultCatalogMigration(
                    "\ube14\ub78d",
                    "Blob",
                    ("블롭", "Blob"))
            },
            {
                "VisionMenu.EdgeDetection",
                new DefaultCatalogMigration(
                    "\uc5e3\uc9c0 \uac80\ucd9c",
                    "Edge Detection")
            },
            {
                "VisionMenu.EdgeBasedMatching",
                new DefaultCatalogMigration(
                    "\uc5e3\uc9c0 \uae30\ubc18 \ub9e4\uce6d",
                    "Edge Based Matching")
            },
            {
                "VisionMenu.Matching",
                new DefaultCatalogMigration(
                    "\ub9e4\uce6d",
                    "Matching")
            },
            {
                "VisionMenu.FeatureMatching",
                new DefaultCatalogMigration(
                    "\ud2b9\uc9d5 \ub9e4\uce6d",
                    "Feature Matching")
            },
            {
                "VisionMenu.AffineTransform",
                new DefaultCatalogMigration(
                    "\uc5b4\ud30c\uc778 \ubcc0\ud658",
                    "Affine Transform")
            },
            {
                "VisionMenu.Arithmetic",
                new DefaultCatalogMigration(
                    "\uc0b0\uc220 \uc5f0\uc0b0",
                    "Arithmetic")
            },
            {
                "VisionMenu.RotateAndScale",
                new DefaultCatalogMigration(
                    "\ud68c\uc804 / \uc2a4\ucf00\uc77c",
                    "Rotate / Scale")
            },
            {
                "VisionMenu.Line",
                new DefaultCatalogMigration(
                    "\ub77c\uc778",
                    "Line")
            },
            {
                "VisionMenu.Mean",
                new DefaultCatalogMigration(
                    "\ud3c9\uade0",
                    "Mean")
            },
            {
                "VisionMenu.Histogram",
                new DefaultCatalogMigration(
                    "\ud788\uc2a4\ud1a0\uadf8\ub7a8",
                    "Histogram")
            },
            {
                "VisionMenu.HSV",
                new DefaultCatalogMigration(
                    "HSV",
                    "HSV")
            },
            {
                "PropertyGrid.Property.PIXELPERMM.DisplayName",
                new DefaultCatalogMigration(
                    "Pixel / mm",
                    "Pixel / mm")
            },
            {
                "PropertyGrid.Property.THRESHOLD.DisplayName",
                new DefaultCatalogMigration(
                    "\uae30\uc900\uac12",
                    "Threshold")
            },
            {
                "PropertyGrid.Property.CannyThresholdLow.DisplayName",
                new DefaultCatalogMigration(
                    "Low \uae30\uc900\uac12",
                    "Low threshold")
            },
            {
                "PropertyGrid.Property.CannyThresholdHigh.DisplayName",
                new DefaultCatalogMigration(
                    "High \uae30\uc900\uac12",
                    "High threshold")
            },
            {
                "PropertyGrid.Property.NUM_MATCH.DisplayName",
                new DefaultCatalogMigration(
                    "\ub9e4\uce6d \uac1c\uc218",
                    "Match count")
            },
            {
                "PropertyGrid.Property.AUTO_PREVIEW.DisplayName",
                new DefaultCatalogMigration(
                    "\uc790\ub3d9 \ubbf8\ub9ac\ubcf4\uae30",
                    "Auto preview")
            },
            {
                "PropertyGrid.Property.EdgeType.DisplayName",
                new DefaultCatalogMigration(
                    "\uc5e3\uc9c0 \ud0c0\uc785",
                    "Edge type",
                    ("에지 타입", "Edge type"))
            },
            {
                "PropertyGrid.Property.Weight.DisplayName",
                new DefaultCatalogMigration(
                    "\uac00\uc911\uce58",
                    "Weight")
            },
            {
                "PropertyGrid.Property.CANNY_HIGH.DisplayName",
                new DefaultCatalogMigration(
                    "Canny High",
                    "Canny high")
            },
            {
                "Threshold.BlockSize",
                new DefaultCatalogMigration(
                    "Block size",
                    "Block size")
            },
            {
                "Threshold.Weight",
                new DefaultCatalogMigration(
                    "Weight",
                    "Weight")
            },
            {
                "PropertyGrid.Type.ThresholdToolProperty.Threshold.DisplayName",
                new DefaultCatalogMigration(
                    "\uae30\uc900 \ubc1d\uae30",
                    "Threshold value")
            },
            {
                "PropertyGrid.Type.ThresholdToolProperty.BlockSize.DisplayName",
                new DefaultCatalogMigration(
                    "\ub85c\uceec \ube14\ub85d \ud06c\uae30",
                    "Local block size")
            },
            {
                "PropertyGrid.Type.ThresholdToolProperty.Weight.DisplayName",
                new DefaultCatalogMigration(
                    "\ub85c\uceec \ubcf4\uc815\uac12",
                    "Local correction")
            },
            {
                "PropertyGrid.Category.Blob_Parameter",
                new DefaultCatalogMigration(
                    "\ube14\ub78d",
                    "Blob",
                    ("블롭", "Blob"))
            },
            {
                "PropertyGrid.Category.Edge",
                new DefaultCatalogMigration(
                    "\uc5e3\uc9c0",
                    "Edge")
            },
            // 2026-11-28: 개발 용어와 번역투를 고친 한국어 문구입니다. 이미 설치된 CONFIG의 catalog 사본은
            // 운영자가 고치지 않은 이전 기본값일 때만 새 문구로 바꿉니다.
            {
                "PropertyGrid.Type.EdgeBasedMatchingProperty.AUTO_MPOINT_USE_ANALYSIS_ROI.Description",
                new DefaultCatalogMigration(
                    "검토한 분석 ROI 안에서만 자동 패턴 후보를 찾습니다. 이 학습 설정을 바꿔도 매칭 미리보기는 자동 실행되지 않습니다.",
                    "Restrict automatic pattern candidate analysis to the reviewed analysis ROI. This teaching option never runs matching Preview by itself.")
            },
            {
                "PropertyGrid.Property.AVERAGE_Diff.Description",
                new DefaultCatalogMigration(
                    "Recipe/Preset 호환을 위해 보존되는 읽기 전용 값입니다. 현재 LineGauge 런타임은 이 값을 사용하지 않습니다.",
                    "Read-only value preserved for Recipe/Preset compatibility. The current LineGauge runtime does not consume it.")
            },
            {
                "PropertyGrid.Property.USE_AVERAGE_FILTER.Description",
                new DefaultCatalogMigration(
                    "Recipe/Preset 호환을 위해 보존되는 읽기 전용 값입니다. 현재 LineGauge 런타임은 평균 필터를 켜지 않습니다.",
                    "Read-only value preserved for Recipe/Preset compatibility. The current LineGauge runtime does not enable an average filter.")
            },
            {
                "PropertyGrid.Property.AVERAGE_FILTER_TYPE.Description",
                new DefaultCatalogMigration(
                    "Recipe/Preset 호환을 위해 보존되는 읽기 전용 X/Y 값입니다. 현재 LineGauge 런타임은 이 값을 사용하지 않습니다.",
                    "Read-only X/Y value preserved for Recipe/Preset compatibility. The current LineGauge runtime does not consume it.")
            },
            {
                "PropertyGrid.Property.SHOW_VERTICAL_LINE.Description",
                new DefaultCatalogMigration(
                    "레거시 비트맵 Draw 경로용 읽기 전용 값입니다. 현재 WPF 미리보기와 Pipeline Review는 스캔 증거를 유지합니다.",
                    "Read-only value for the legacy bitmap Draw path. Current WPF Preview and Pipeline Review retain scan evidence.")
            },
            {
                "PropertyGrid.Property.SHOW_EDGE.Description",
                new DefaultCatalogMigration(
                    "레거시 비트맵 Draw 경로용 읽기 전용 값입니다. 현재 WPF 미리보기와 Pipeline Review는 엣지 증거를 유지합니다.",
                    "Read-only value for the legacy bitmap Draw path. Current WPF Preview and Pipeline Review retain edge evidence.")
            },
            {
                "PropertyGrid.Property.SHOW_CONTOUR.Description",
                new DefaultCatalogMigration(
                    "레거시 비트맵 Draw 경로용 읽기 전용 값입니다. 현재 WPF/Pipeline 오버레이 경로는 이 값을 사용하지 않습니다.",
                    "Read-only value for the legacy bitmap Draw path. The current WPF/Pipeline overlay path does not consume it.")
            },
            {
                "PropertyGrid.Property.SHOW_FITLINE.Description",
                new DefaultCatalogMigration(
                    "레거시 비트맵 Draw 경로용 읽기 전용 값입니다. 현재 WPF 미리보기와 Pipeline Review는 피팅선 증거를 유지합니다.",
                    "Read-only value for the legacy bitmap Draw path. Current WPF Preview and Pipeline Review retain fitted-line evidence.")
            },
            {
                "Shell.ToolReadiness.InputMissingDescription",
                new DefaultCatalogMigration(
                    "Main 이미지를 로드한 뒤 이 도구를 설정하세요. Preview/Run은 자동 실행되지 않습니다.",
                    "Load a Main image before configuring this tool. Preview/Run will not start automatically.")
            },
            {
                "VisionTool.ParameterGuide.Line.ShowScanLines.Summary",
                new DefaultCatalogMigration(
                    "레거시 비트맵 Draw 경로에서 자동 스캔 라인을 표시할지 정합니다. 현재 WPF 직접 미리보기와 Pipeline Review는 검증 증거 보존을 위해 이 플래그를 적용하지 않습니다.",
                    "Controls automatic scan-line visibility in the legacy bitmap Draw path. Current WPF direct Preview and Pipeline Review do not apply this flag so review evidence remains visible.")
            },
            {
                "VisionTool.ParameterGuide.Line.ShowEdges.Summary",
                new DefaultCatalogMigration(
                    "레거시 비트맵 Draw 경로에서 검출 엣지점을 표시할지 정합니다. 현재 WPF 직접 미리보기와 Pipeline Review는 엣지 증거를 항상 유지합니다.",
                    "Controls detected-edge-point visibility in the legacy bitmap Draw path. Current WPF direct Preview and Pipeline Review always retain edge evidence.")
            },
            {
                "VisionTool.ParameterGuide.Line.ShowContour.Summary",
                new DefaultCatalogMigration(
                    "레거시 비트맵 Draw 경로에서 검출 엣지점을 연결한 선을 표시할지 정합니다. 현재 WPF 직접 미리보기와 Pipeline Review는 이 플래그를 적용하지 않습니다.",
                    "Controls the connected edge-point line in the legacy bitmap Draw path. Current WPF direct Preview and Pipeline Review do not apply this flag.")
            },
            {
                "VisionTool.ParameterGuide.Line.ShowFitLine.Summary",
                new DefaultCatalogMigration(
                    "레거시 비트맵 Draw 경로에서 피팅선 표시 여부를 정합니다. 현재 WPF 직접 미리보기와 Pipeline Review는 피팅 증거를 유지하며 이 플래그를 적용하지 않습니다.",
                    "Controls fitted-line visibility in the legacy bitmap Draw path. Current WPF direct Preview and Pipeline Review retain fit evidence and do not apply this flag.")
            },
            {
                "Workbench.Product.Identity",
                new DefaultCatalogMigration(
                    "규칙식 비전 레시피 작업대",
                    "Rule-based vision recipe workbench",
                    ("Rule-based Vision Recipe Workbench", "Rule-based vision recipe workbench"))
            },
            {
                "Workbench.History.Note",
                new DefaultCatalogMigration(
                    "저장된 배치 기록을 읽기 전용으로 조회합니다. 시간은 동일한 이미지 묶음에서만 비교하세요. 현재 작업본과 과거 설정은 별개입니다.",
                    "Saved batches are read only. Compare timing only for the same image corpus. Historical settings are separate from the current working copy.")
            },
            {
                "Workbench.LayerManager.SelectionNote",
                new DefaultCatalogMigration(
                    "목록 선택과 뷰어 조회는 현재 입력과 레이어 표시를 바꾸지 않습니다.",
                    "Selecting a row or viewing it does not change current inputs or the displayed layer.")
            },
            // 2026-11-28 (2차): 문구 검토에서 고친 개발 용어·번역투 문구의 이전 기본값입니다.
            {
                "Workbench.ValidationSet.FileRequired",
                new DefaultCatalogMigration(
                    "양불 이미지의 지원되는 파일 경로가 필요합니다.",
                    "Each labeled image needs a supported existing file.")
            },
            {
                "ToolView.NImageVerification.ToolTip",
                new DefaultCatalogMigration(
                    "현재 Tool View 설정을 한 Step으로 고정해 여러 이미지를 순차 실행하고 저장된 드로잉·측정값·HTML 보고서를 검토합니다. 레이어와 Preview/Run 상태는 바꾸지 않습니다.",
                    "Freeze the current Tool View settings as one Step, run multiple images sequentially, and review retained drawings, metrics, and an HTML report. Layers and Preview/Run state remain unchanged.")
            },
            {
                "VisionTool.AutoMPoint.AppliedFormat",
                new DefaultCatalogMigration(
                    "제안 #{0}을 템플릿으로 저장했습니다: {1}. 매칭 Preview는 자동 실행하지 않았습니다.",
                    "Saved suggestion #{0} as the template: {1}. Matching Preview was not run automatically.")
            },
            {
                "VisionTool.AutoMPoint.UsePatternToolTip",
                new DefaultCatalogMigration(
                    "선택한 제안 ROI를 템플릿으로 저장합니다. 적용 후 매칭 미리보기는 작업자가 명시적으로 실행해야 합니다.",
                    "Save the selected suggested ROI as the template. The operator must run matching Preview explicitly afterward.")
            },
            {
                "VisionTool.AutoMPoint.ExportReportToolTip",
                new DefaultCatalogMigration(
                    "이미 계산한 선택 후보의 전체 대표 이미지 결과표와 결정적 검토 드로잉을 자체 포함 HTML로 저장합니다. 매칭, Preview/Run, 패턴 적용 또는 레이어 변경을 다시 실행하지 않습니다.",
                    "Save the already-computed selected candidate results and deterministic review drawings as a self-contained HTML file. This does not rerun matching, Preview/Run, pattern apply, or layer changes.")
            },
            {
                "VisionTool.AutoMPoint.ReportExportedFormat",
                new DefaultCatalogMigration(
                    "N-이미지 증빙 보고서를 저장했습니다: {0}",
                    "Saved N-image evidence report: {0}")
            },
            {
                "VisionTool.Affine.FailureGuidanceFormat",
                new DefaultCatalogMigration(
                    "대응점 3쌍, 출력 크기 또는 검증 게이트를 조정한 뒤 다시 미리보기 하세요. {0}",
                    "Adjust the three corresponding points, output size, or validation gates, then Preview again. {0}")
            },
            {
                "VisionTool.Persistence.SaveFailedFormat",
                new DefaultCatalogMigration(
                    "{0} / Recipe {1} 설정을 저장하지 못했습니다. 현재 값은 메모리에만 유지되며 재개방 후 손실될 수 있습니다. 원인: {2}",
                    "Settings could not be saved for {0} / Recipe {1}. The current values remain in memory but may be lost after reopening. Cause: {2}")
            },
            {
                "VisionTool.Persistence.LoadRecoveredInvalidFormat",
                new DefaultCatalogMigration(
                    "{0} / Recipe {1}: 저장 설정이 손상되었거나 호환되지 않아 이 Tool을 기본값으로 열었습니다. 이전 티칭이 복원되었다고 간주하지 마십시오. 값을 확인하십시오. 기존 파일 백업: {2}. 원인: {3}",
                    "{0} / Recipe {1}: Saved settings were invalid or incompatible, so this Tool opened with default values. Do not assume prior teaching was restored. Review the values. The previous file was preserved at {2}. Cause: {3}")
            },
            {
                "VisionTool.Persistence.LoadFailedFormat",
                new DefaultCatalogMigration(
                    "{0} / Recipe {1}: 저장 설정을 불러오지 못해 이 Tool을 기본값으로 열었습니다. 이전 티칭이 복원되었다고 간주하지 마십시오. 값을 확인하십시오. 저장 파일은 변경하지 않았습니다. 원인: {2}",
                    "{0} / Recipe {1}: Saved settings could not be loaded, so this Tool opened with default values. Do not assume prior teaching was restored. Review the values; the saved file was not changed. Cause: {2}")
            },
            {
                "VisionTool.ParameterGuide.Common.PixelScale.Summary",
                new DefaultCatalogMigration(
                    "레거시 XML 키는 PIXELPERMM이지만 실제 의미는 픽셀당 밀리미터(mm/px)입니다.",
                    "The legacy XML key is PIXELPERMM, but its runtime meaning is millimetres per pixel (mm/px).")
            },
            {
                "VisionTool.ParameterGuide.Common.PixelScale.Check",
                new DefaultCatalogMigration(
                    "픽셀 결과와 mm 결과의 비율, 적용한 2점 보정 근거를 확인하세요. 이 값은 렌즈 보정이나 공인 계측을 뜻하지 않습니다.",
                    "Check the pixel-to-mm ratio and the applied two-point scale evidence. This is not lens calibration or certified metrology.")
            },
            {
                "VisionTool.ParameterGuide.Matching.Magnification.Summary",
                new DefaultCatalogMigration(
                    "소스와 각 배율 템플릿의 가로·세로 크기를 이 값으로 나눠 1차 검색하는 작업 해상도 나눗수입니다. 대상 크기 변화 범위가 아니며 내부 이름 MAGNIFIATION은 Recipe/XML 호환을 위해 유지됩니다.",
                    "The working-resolution divisor used to downsample both the source and every scaled template for the first search. It is not the target-size variation range; the legacy MAGNIFIATION name is retained for Recipe/XML compatibility.",
                    ("소스와 각 배율 템플릿의 가로·세로 크기를 이 값으로 나눠 1차 검색하는 작업 해상도 나눗수입니다. 대상 크기 변화 범위가 아닙니다. XML 키 이름은 MAGNIFIATION입니다.", "The working-resolution divisor used to downsample both the source and every scaled template for the first search. It is not the target-size variation range. The XML key is named MAGNIFIATION."))
            },
            {
                "VisionTool.ParameterGuide.Matching.Magnification.Impact",
                new DefaultCatalogMigration(
                    "1보다 크게 하면 1차 검색 픽셀이 줄어 빨라질 수 있지만 작은 특징과 정확한 위치가 손실될 수 있으며, 이후 원본 주변 재검증이 수행됩니다. 1은 원본 작업 해상도를 유지합니다.",
                    "Values above 1 reduce first-pass pixels and can improve speed, but may lose small features and precise position; a neighborhood is then refined near the coarse result at the original image. A value of 1 keeps the original working resolution.")
            },
            {
                "VisionTool.ParameterGuide.Matching.CoarseAngleStep.BestWhen",
                new DefaultCatalogMigration(
                    "대상의 각도별 점수 변화가 완만하고, 선택한 간격의 절반 이내에서 fine 재탐색이 진짜 각도를 회복한다는 샘플 근거가 있을 때 사용하세요.",
                    "Use when the score changes smoothly with angle and sample evidence shows fine refinement recovers the true angle within half the chosen interval.")
            },
            {
                "VisionTool.ParameterGuide.Matching.PyramidPositionMinScore.Risk",
                new DefaultCatalogMigration(
                    "범위 밖 값은 런타임에서 0..1로 제한됩니다. 너무 높으면 proposal이 사라져 전체 검색으로 돌아가고, 너무 낮으면 약한 후보 검증이 늘어 속도가 나빠질 수 있습니다.",
                    "Runtime clamps out-of-range values to 0..1. Too high can remove all proposals and fall back to full search; too low can verify many weak candidates and reduce performance.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.CoarseAngleStep.Risk",
                new DefaultCatalogMigration(
                    "0보다 커야 하며 fine Angle step보다 크지 않으면 런타임은 coarse-to-fine 경로를 사용하지 않습니다.",
                    "It must be positive; when it is not greater than the fine Angle step, runtime does not use the coarse-to-fine path.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.PolarityReversal.Impact",
                new DefaultCatalogMigration(
                    "켜면 전체 명암 반전 대상은 Reversed로 통과할 수 있지만 엣지별 극성을 독립적으로 무시하지 않습니다. 끄면 기존 Same-only 계약입니다.",
                    "On allows a globally contrast-reversed target to pass as Reversed, but never ignores polarity independently per edge. Off preserves the legacy Same-only contract.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.PolarityReversal.Check",
                new DefaultCatalogMigration(
                    "결과의 Same/Reversed 상태, 선택 윤곽과 중심, 점수·고유성 게이트, 정상/전체 반전/국부 반전 샘플을 함께 확인하세요.",
                    "Check Same/Reversed state, selected outline and center, score and uniqueness gates, and normal, globally reversed, and locally reversed samples.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.DrawResult.Impact",
                new DefaultCatalogMigration(
                    "성공 후보가 있으면 꺼져 있어도 런타임과 현재 WPF가 매칭 증거를 유지합니다. 차이는 주로 후보가 없는 실행에서 결과 비트맵을 미리 만들지 여부입니다.",
                    "When a candidate succeeds, runtime and current WPF retain matching evidence even when Off. The practical difference is mainly whether a result bitmap is prepared for runs with no candidate.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.DrawResult.Risk",
                new DefaultCatalogMigration(
                    "성공 윤곽을 숨기는 성능 스위치로 사용하면 안 됩니다. 현재 WPF/Pipeline Review의 필수 증거 오버레이 계약과 별개입니다.",
                    "Do not treat this as a switch for hiding successful outlines. It is separate from the mandatory evidence-overlay contract in current WPF and Pipeline Review.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.AutoMPointMaxResults.Summary",
                new DefaultCatalogMigration(
                    "내부 게이트를 통과한 후보 중 운영자가 검토할 Suggested 행의 최대 수입니다.",
                    "The maximum number of internally accepted candidates exposed as Suggested rows for operator review.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.AutoMPointUniqueness.Risk",
                new DefaultCatalogMigration(
                    "훈련-time 후보 게이트이며 런타임 Unique match margin과 다른 값입니다. 점수 차이는 물리 특징 동일성을 보장하지 않습니다.",
                    "This is a training-time candidate gate distinct from the runtime unique-match margin. A score gap does not prove physical identity.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.AutoMPointUniqueness.Check",
                new DefaultCatalogMigration(
                    "강한 대안 위치 드로잉, 반복 구조, 대표 이미지 성공률을 확인하고 적용 후 런타임 고유 매칭도 별도로 검증하세요.",
                    "Check strongest-alternative drawings, repeated structures, and representative success, then separately validate runtime unique matching after apply.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.AutoMPointRepresentativeCount.Impact",
                new DefaultCatalogMigration(
                    "높이면 근거 요구가 강해지지만 준비된 이미지 수가 부족하면 후보가 실패합니다. 낮추면 검토는 쉽지만 변동 범위 근거가 약합니다.",
                    "Raising strengthens the evidence requirement but fails candidates when too few images are supplied. Lowering eases review but weakens variation evidence.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.AutoMPointRepresentativeCount.Risk",
                new DefaultCatalogMigration(
                    "이미지가 없거나 크기가 다르거나 최소 수보다 적으면 교차 이미지 게이트는 fail closed입니다. 같은 장면 복제는 독립 근거가 아닙니다.",
                    "Missing, size-mismatched, or undersized sets fail the cross-image gate closed. Duplicates of one scene are not independent evidence.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.AutoMPointRepresentativeRate.Check",
                new DefaultCatalogMigration(
                    "분모 이미지 수, 실패 이미지와 위치, 점수·경쟁 후보를 보고 적용 후 별도 Good/Bad N장 런타임 검증을 수행하세요.",
                    "Review denominator count, failed images and positions, scores and competitors, then run separate Good/Bad N-sample runtime validation after apply.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.PyramidMinScore.Risk",
                new DefaultCatalogMigration(
                    "범위는 -1..1이며 최종 SCORE_MIN과 목적이 다릅니다. 낮은 제안 게이트가 최종 합격 점수를 대신하지 않습니다.",
                    "The range is -1 through 1 and its purpose differs from final SCORE_MIN. A low proposal gate does not replace final acceptance scoring.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.HybridTopN.Check",
                new DefaultCatalogMigration(
                    "Top N별 선택 후보, 엣지/영상 선택 근거, 처리 시간과 대표 이미지 실패를 비교하세요.",
                    "Compare selected candidate, edge-versus-image selection evidence, runtime, and representative-image failures for different Top N values.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.CannyAperture.Summary",
                new DefaultCatalogMigration(
                    "템플릿 Canny 모델 생성에 사용하는 Sobel 커널 크기입니다. 런타임은 입력값을 3, 5, 7 중 하나로 정규화합니다.",
                    "The Sobel aperture used when building the template Canny model. Runtime normalizes the input to one of 3, 5, or 7.")
            },
            {
                "VisionTool.ParameterGuide.EdgeDetection.CannyAperture.Summary",
                new DefaultCatalogMigration(
                    "Canny 내부 기울기 계산에 사용하는 Sobel aperture 크기이며 런타임은 3·5·7만 사용합니다.",
                    "The Sobel aperture used inside Canny; runtime uses only 3, 5, or 7.")
            },
            {
                "VisionTool.ParameterGuide.EdgeDetection.SobelKernel.Summary",
                new DefaultCatalogMigration(
                    "Sobel 미분에 사용하는 홀수 크기 커널이며 런타임 범위는 1..31입니다.",
                    "The odd-sized kernel used for Sobel derivatives; the runtime range is 1 through 31.")
            },
            {
                "VisionTool.ParameterGuide.EdgeDetection.ScharrX.Impact",
                new DefaultCatalogMigration(
                    "런타임은 0 또는 1로 제한하며 고정 3x3 Scharr 커널로 작은 커널의 방향 정확도를 높입니다.",
                    "Runtime limits the value to 0 or 1 and uses the fixed 3x3 Scharr kernel for improved small-kernel directional accuracy.")
            },
            {
                "VisionTool.ParameterGuide.EdgeDetection.ScharrY.Impact",
                new DefaultCatalogMigration(
                    "런타임은 0 또는 1로 제한하며 고정 3x3 Scharr 커널로 작은 커널의 방향 정확도를 높입니다.",
                    "Runtime limits the value to 0 or 1 and uses the fixed 3x3 Scharr kernel for improved small-kernel directional accuracy.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.Greediness.Risk",
                new DefaultCatalogMigration(
                    "런타임은 0..0.999로 제한해 사용합니다. 점수 의미를 바꾸는 합격 임계값이 아니며 한 장 속도만 보고 높이면 과적합됩니다.",
                    "Runtime clamps it to 0 through 0.999. It is not an acceptance threshold, and raising it from one-image timing overfits the search.")
            },
            {
                "VisionTool.ParameterGuide.Line.Thickness.Summary",
                new DefaultCatalogMigration(
                    "Contrast 조건을 만족하는 응답이 연속되어야 하는 런타임 연속성 길이입니다.",
                    "The runtime continuity length for which the Contrast condition must remain satisfied.")
            },
            {
                "VisionTool.ParameterGuide.Line.Thickness.Check",
                new DefaultCatalogMigration(
                    "신호 그래프에서 Contrast를 넘는 연속 구간과 런타임이 선택한 첫 안정 엣지가 일치하는지 확인하세요.",
                    "In the signal plot, verify the continuous response over Contrast matches the runtime-selected first stable edge.")
            },
            {
                "VisionTool.ParameterGuide.Line.ExtendLength.Risk",
                new DefaultCatalogMigration(
                    "긴 표시선을 더 넓은 실제 검출 구간이나 높은 신뢰도로 오해하지 마세요. ROI 밖에 그려진 연장부는 추가 엣지 증거가 아닙니다.",
                    "Do not mistake a longer drawing for a wider detected region or higher confidence. The extension outside the ROI is not additional edge evidence.")
            },
            {
                "VisionTool.ParameterGuide.Line.UseAverageFilter.Summary",
                new DefaultCatalogMigration(
                    "Recipe/Preset에 저장되는 호환 필드이지만 현재 LineGauge 런타임 인터페이스와 엣지 검출 경로는 이 값을 읽지 않습니다. 현재는 평균 엣지 필터를 켜지 않습니다.",
                    "This is a Recipe/Preset compatibility field, but the current LineGauge runtime interface and edge-detection path do not read it. It does not currently enable an average-edge filter.")
            },
            {
                "VisionTool.ParameterGuide.Line.UseAverageFilter.BestWhen",
                new DefaultCatalogMigration(
                    "현재 런타임 효과를 기대하는 검사 설정에는 사용하지 마세요. 기존 Recipe의 저장값을 확인하거나 향후 호환성을 유지할 때만 의미가 있습니다.",
                    "Do not use it for an inspection that expects a runtime effect. It is meaningful only for inspecting a saved legacy value or preserving compatibility.")
            },
            {
                "VisionTool.ParameterGuide.Line.AverageDifference.Summary",
                new DefaultCatalogMigration(
                    "저장·복원되는 호환 숫자이지만 현재 LineGauge 런타임은 읽지 않으므로 평균값 대비 엣지 제거 기준으로 적용되지 않습니다.",
                    "A persisted compatibility number that the current LineGauge runtime does not read, so it is not applied as an edge-versus-average rejection threshold.")
            },
            {
                "VisionTool.ParameterGuide.Line.AverageDifference.BestWhen",
                new DefaultCatalogMigration(
                    "기존 Recipe 값을 손실 없이 보존해야 할 때만 유지하세요. 현재 검출 개선에는 사용하지 마세요.",
                    "Retain it only when an existing Recipe value must round-trip without loss. Do not use it to improve current detection.")
            },
            {
                "VisionTool.ParameterGuide.Line.AverageFilterType.Summary",
                new DefaultCatalogMigration(
                    "저장·복원되는 X/Y 호환 선택값이지만 현재 LineGauge 런타임은 읽지 않아 필터 축을 바꾸지 않습니다.",
                    "A persisted X/Y compatibility selection that the current LineGauge runtime does not read, so it does not change a filtering axis.")
            },
            {
                "VisionTool.ParameterGuide.Line.AverageFilterType.BestWhen",
                new DefaultCatalogMigration(
                    "기존 Recipe의 호환 값을 확인하거나 보존할 때만 사용하세요. 활성 런타임 필터 선택에는 사용하지 마세요.",
                    "Use it only to inspect or preserve a legacy Recipe value, not to select an active runtime filter.")
            },
            {
                "VisionTool.ParameterGuide.Line.ShowScanLines.Impact",
                new DefaultCatalogMigration(
                    "현재 WPF/Pipeline에서 바꿔도 알고리즘·수치·현재 드로잉이 달라지지 않습니다. 레거시 Draw에서만 POINT_RANGE와 VER_PRJ_DIR 기반 자동 선의 표시가 달라지며 수동 각도 선은 아닙니다.",
                    "In current WPF/Pipeline, changing it affects neither algorithm, metrics, nor current drawings. Only legacy Draw changes automatic POINT_RANGE/VER_PRJ_DIR lines; these are not manual-angle lines.")
            },
            {
                "VisionTool.ParameterGuide.Line.ShowScanLines.BestWhen",
                new DefaultCatalogMigration(
                    "레거시 출력에서 자동 스캔 배치를 단순화할 때만 사용하세요. 현재 검사 증거를 숨기는 용도로 사용하지 마세요.",
                    "Use it only to simplify automatic scan layout in a legacy output. Do not use it to hide current inspection evidence.")
            },
            {
                "VisionTool.ParameterGuide.Line.ShowScanLines.Check",
                new DefaultCatalogMigration(
                    "명시적 미리보기 후 현재 D#/스캔 증거가 유지되고 Preview 수·레이어·라우팅이 옵션 변경만으로 변하지 않는지 확인하세요.",
                    "After explicit Preview, confirm current D#/scan evidence remains and that changing the option alone does not alter Preview count, layers, or routing.")
            },
            {
                "VisionTool.ParameterGuide.Line.ShowEdges.BestWhen",
                new DefaultCatalogMigration(
                    "레거시 결과 이미지의 표시 밀도만 줄여야 할 때 사용하세요. 현재 피팅·거리 결과 검증 중에는 엣지 증거를 유지하세요.",
                    "Use it only to reduce display density in a legacy result image. Keep edge evidence visible while validating fit or distance results.")
            },
            {
                "VisionTool.ParameterGuide.Line.ShowContour.BestWhen",
                new DefaultCatalogMigration(
                    "레거시 결과에서 점 연결선의 표시 여부만 선택할 때 사용하세요. 알고리즘 품질 조정에는 사용하지 마세요.",
                    "Use it only to choose whether a legacy result connects edge points. Do not use it to tune algorithm quality.")
            },
            {
                "VisionTool.ParameterGuide.Line.ShowContour.Risk",
                new DefaultCatalogMigration(
                    "연결선의 모양을 실제 검출 윤곽이나 추가 피팅 증거로 과대 해석하지 마세요.",
                    "Do not overinterpret the connected drawing as a detected contour or additional fitting evidence.")
            },
            {
                "VisionTool.ParameterGuide.Line.ShowFitLine.BestWhen",
                new DefaultCatalogMigration(
                    "레거시 결과 이미지에서 피팅선 표시만 줄일 때 사용하세요. USE_EXTEND_FIT_LINE의 거리 계산 전환과 혼동하지 마세요.",
                    "Use it only to reduce fitted-line display in a legacy result image. Do not confuse it with the USE_EXTEND_FIT_LINE distance-mode switch.")
            },
            {
                "VisionTool.ParameterGuide.Line.ShowFitLine.Check",
                new DefaultCatalogMigration(
                    "LineAngle·LineLength·DistancePx 결과가 유지되고 현재 WPF/Pipeline 피팅선 증거가 남는지 확인하세요.",
                    "Confirm LineAngle, LineLength, and DistancePx results remain unchanged and current WPF/Pipeline fit evidence remains visible.")
            },
            {
                "VisionTool.ParameterGuide.Affine.DestinationPointY.Risk",
                new DefaultCatalogMigration(
                    "영상 Y 방향이나 대응 순서를 잘못 이해하면 출력이 뒤집히거나 기울어질 수 있습니다. 목표 세 점이 거의 일직선이면 실행은 게이트에서 거부되거나 불안정해집니다.",
                    "Misreading image-Y direction or correspondence order can flip or shear the output. Nearly collinear destination points are rejected by the gate or produce unstable teaching.")
            },
            {
                "VisionTool.ParameterGuide.Affine.Interpolation.Summary",
                new DefaultCatalogMigration(
                    "WarpAffine가 출력 픽셀의 소스 값을 계산하는 보간 방식입니다. 현재 런타임은 Nearest, Linear, Cubic, Lanczos4만 허용합니다.",
                    "The interpolation method WarpAffine uses to calculate source values for output pixels. The current runtime supports only Nearest, Linear, Cubic, and Lanczos4.")
            },
            {
                "VisionTool.ParameterGuide.Affine.MinimumValidPixelRatio.Summary",
                new DefaultCatalogMigration(
                    "출력 캔버스 픽셀 중 실제 소스 영상에서 변환되어 온 픽셀의 최소 비율(0..1)입니다. 경계 채움은 유효 픽셀로 세지 않으며, 실행 후 비율이 하한보다 작으면 증거를 남기고 실패합니다.",
                    "The minimum fraction, from 0 to 1, of output-canvas pixels transformed from the real source image. Border fill does not count as valid; after warping, a ratio below the threshold fails while retaining correction evidence.")
            },
            {
                "VisionTool.ParameterGuide.Common.AutoPreview.Check",
                new DefaultCatalogMigration(
                    "켜기 자체가 미리보기를 실행하면 안 됩니다. 다음 파라미터 편집 뒤 실행 횟수와 결과 갱신을 확인하세요.",
                    "Enabling it must not run Preview by itself. Check the run count and result refresh after the next parameter edit.")
            },
            {
                "PipelineReview.Readiness.GoodBad",
                new DefaultCatalogMigration(
                    "Good / Bad 증거",
                    "Good / Bad evidence")
            },
            {
                "PipelineReview.FixtureDesigner.RunToolTip",
                new DefaultCatalogMigration(
                    "파이프라인을 명시적으로 실행하고 Fixture 증거를 갱신합니다.",
                    "Run the pipeline explicitly and refresh fixture evidence")
            },
            {
                "PipelineReview.FixtureTeach.RunRequiredDetail",
                new DefaultCatalogMigration(
                    "참조가 변경되었습니다. 소비 Step ROI와 입출력 경로는 유지했습니다. 리뷰 실행을 눌러 모든 결과를 갱신하십시오.",
                    "The reference changed. Consumer ROI and routing were preserved; click Run Review to refresh every result.")
            },
            {
                "PipelineReview.ObjectInspector.CandidateGuide",
                new DefaultCatalogMigration(
                    "검출 후보는 이진화/윤곽에서 생성된 행이며 실제 물체 수와 다를 수 있습니다. 초록은 검사 대상, 빨강은 현재 PropertyGrid 범위에서 제외된 후보입니다.",
                    "Detection candidates come from segmentation/contours and may differ from the physical object count. Green marks inspection objects; red marks candidates filtered out by the current PropertyGrid ranges.")
            },
            {
                "PipelineReview.CircleEvidence.Title",
                new DefaultCatalogMigration(
                    "원 검출 근거",
                    "Circle Evidence")
            },
            {
                "PipelineReview.CircleEvidence.NoEvidence",
                new DefaultCatalogMigration(
                    "반경 스캔 근거 없음. 리뷰를 실행하세요.",
                    "Run Review explicitly to retain radial sample evidence.")
            },
            {
                "PipelineReview.MatcherDiagnostics.NoEvidence",
                new DefaultCatalogMigration(
                    "모델·피라미드·후보·판정 근거 없음. 리뷰를 실행하세요.",
                    "Run Review explicitly to retain model, pyramid, candidate, and decision diagnostics.")
            },
            {
                "PipelineReview.DetailColumn.CurrentEvidence",
                new DefaultCatalogMigration(
                    "현재 실행 근거",
                    "Current run evidence")
            },
            {
                "PipelineReview.DetailColumn.FitEvidence",
                new DefaultCatalogMigration(
                    "피팅 근거",
                    "Fit evidence")
            },
            {
                "PipelineReview.ScaleCalibration.Preview",
                new DefaultCatalogMigration(
                    "점 A/B 근거",
                    "Point A/B evidence")
            },
            {
                "PipelineReview.ScaleCalibration.Inputs",
                new DefaultCatalogMigration(
                    "같은 실행의 점 근거",
                    "Same-run point evidence")
            },
            {
                "PipelineReview.ScaleCalibration.SourceMatches",
                new DefaultCatalogMigration(
                    "저장 근거와 현재 이미지가 일치합니다. 적용할 단계를 선택하세요.",
                    "Saved evidence matches the current image. Select one compatible Step to apply; Apply never runs the pipeline.")
            },
            {
                "PipelineReview.ScaleCalibration.SourceMismatchFormat",
                new DefaultCatalogMigration(
                    "현재 이미지에 저장 근거를 적용할 수 없습니다: {0}",
                    "Saved evidence is not applicable to the current image: {0}")
            },
            {
                "PipelineReview.ScaleCalibration.SaveFailedFormat",
                new DefaultCatalogMigration(
                    "스케일 근거 저장 실패: {0}",
                    "Scale evidence was not saved: {0}")
            },
            {
                "PipelineReview.ScaleCalibration.SavedFormat",
                new DefaultCatalogMigration(
                    "두 점 근거 저장: {0}. 적용할 단계를 선택하세요.",
                    "Saved exact two-point evidence: {0}. Apply remains explicit; no Preview/Run occurred.")
            },
            {
                "PipelineReview.MatcherDiagnostics.Label.Retainededgepoints",
                new DefaultCatalogMigration(
                    "보존 엣지점 수",
                    "Retained edge points")
            },
            {
                "PipelineReview.MatcherDiagnostics.Label.Noneretained",
                new DefaultCatalogMigration(
                    "보존 후보 없음",
                    "None retained",
                    ("남은 후보 없음", "None retained"))
            },
            {
                "PipelineReview.MatcherDiagnostics.PreviewCaption",
                new DefaultCatalogMigration(
                    "검색 ROI / 보존 주 후보 / 최강 위치 대안",
                    "Search ROI / retained primary hypothesis / strongest spatial alternative")
            },
            {
                "PipelineReview.Guide.Checklist",
                new DefaultCatalogMigration(
                    "검증 습관",
                    "Review Habit")
            },
            {
                "PipelineReview.Guide.NotRunAfterFailureDetail",
                new DefaultCatalogMigration(
                    "앞선 Step이 실패하여 이 Step은 실행되지 않았습니다. 이 tail은 추가 NG가 아닙니다.",
                    "This step was not run because an earlier step failed; its tail is not an additional NG result.",
                    ("앞선 단계가 실패하여 이 단계는 실행되지 않았습니다. 이후 단계는 NG로 따로 세지 않습니다.", "This step was not run because an earlier step failed; its tail is not an additional NG result."))
            },
            {
                "PipelineSamples.CoverageSummary",
                new DefaultCatalogMigration(
                    "카탈로그 커버리지: {0}/{1} 폴더 | 미등록: {2}",
                    "Catalog coverage: {0}/{1} folders covered | Backlog: {2}")
            },
            {
                "PipelineSamples.CoverageEmpty",
                new DefaultCatalogMigration(
                    "카탈로그 커버리지: -",
                    "Catalog coverage: -")
            },
            {
                "Workbench.Validate.InputMissingFormat",
                new DefaultCatalogMigration(
                    "입력 이미지 ‘{0}’를 만드는 앞 단계가 없습니다.",
                    "No earlier step creates input ‘{0}’.",
                    ("‘{0}’ 레이어를 만드는 앞 단계가 없습니다.", "No earlier step creates input ‘{0}’."))
            },
            // 2026-11-28 3차: 조사 오류({0}는 → {0} 값은)와 레거시 표기를 고친 행. 이전 기본값은 d8be8bb4 기준입니다.
            {
                "Workbench.Validate.Detail.08RoiRequired",
                new DefaultCatalogMigration(
                    "USE_ROI=true이면 {0}가 필요합니다.", "{0} is required when USE_ROI=true.",
                    ("USE_ROI=true이면 {0} 값이 필요합니다.", "{0} is required when USE_ROI=true."))
            },
            {
                "Workbench.Validate.Detail.28TwoRequired",
                new DefaultCatalogMigration("{0}와 {1}가 필요합니다.", "{0} and {1} are required.")
            },
            {
                "Workbench.Validate.Detail.44FrameName",
                new DefaultCatalogMigration("좌표 기준 생성 단계에는 {0}가 필요합니다.", "{0} is required for a fixture producer.")
            },
            {
                "Workbench.Validate.Detail.53Ratio",
                new DefaultCatalogMigration("{0}는 0보다 크고 1 이하여야 합니다.", "{0} must be greater than zero and no more than one.")
            },
            {
                "Workbench.Validate.Detail.79GreaterZero",
                new DefaultCatalogMigration("{0}는 0보다 커야 합니다.", "{0} must be greater than zero.")
            },
            {
                "Workbench.Validate.Detail.80GreaterThan",
                new DefaultCatalogMigration("{0}는 {1}보다 커야 합니다.", "{0} must be greater than {1}.")
            },
            {
                "Workbench.Validate.Detail.81NonNegative",
                new DefaultCatalogMigration("{0}는 0 이상이어야 합니다.", "{0} cannot be negative.")
            },
            {
                "Workbench.Validate.Detail.82AtLeastZero",
                new DefaultCatalogMigration("{0}는 0 이상이어야 합니다.", "{0} must be zero or greater.")
            },
            {
                "Workbench.Validate.Detail.83LessEqual",
                new DefaultCatalogMigration("{0}는 {1} 이하여야 합니다.", "{0} must be {1} or less.")
            },
            {
                "Workbench.Validate.Detail.84Finite",
                new DefaultCatalogMigration("{0}는 유한한 값이어야 합니다.", "{0} must be finite.")
            },
            {
                "Workbench.Validate.Detail.85MinMax",
                new DefaultCatalogMigration("{0}가 {1}보다 큽니다.", "{0} is greater than {1}.")
            },
            {
                "Workbench.Validate.Detail.87ZeroPair",
                new DefaultCatalogMigration("{0}와 {1}가 모두 0일 수 없습니다.", "{0} and {1} cannot both be 0.")
            },
            {
                "Workbench.Validate.Detail.99Required",
                new DefaultCatalogMigration("{0}가 필요합니다.", "{0} is required.")
            },
            {
                "PropertyGrid.Category.Compatibility",
                new DefaultCatalogMigration("호환 / 레거시 (읽기 전용)", "Compatibility / legacy (read-only)")
            },
            // 2026-11-28 3차 용어 통일(툴·단계·에지·일괄 검사·예제 이미지, …하세요). 이전 기본값은 d8be8bb4 기준입니다.
            {
                "PropertyGrid.Type.EdgeBasedMatchingProperty.ShowAdvancedSettings.Description",
                new DefaultCatalogMigration("고유성 검증, 엣지 모델, Auto MPoint와 검색 최적화처럼 자주 쓰지 않는 항목을 펼칩니다.", "Show less frequently used uniqueness, edge-model, Auto MPoint, and search optimization controls.")
            },
            {
                "PropertyGrid.Type.EdgeBasedMatchingProperty.AUTO_MPOINT_MIN_FEATURE_QUALITY.Description",
                new DefaultCatalogMigration("정확 매칭 검증 전에 요구하는 대비·엣지 분포·방향 균형의 정규화 품질 하한입니다.", "Minimum normalized contrast, edge coverage, and directional-balance quality required before exact matching checks.")
            },
            {
                "PropertyGrid.Type.EdgeBasedMatchingProperty.AUTO_MPOINT_MIN_UNIQUENESS.Description",
                new DefaultCatalogMigration("학습 위치 점수와 가장 강한 경쟁 위치 점수의 최소 차이입니다. 반복 패턴이 많은 이미지에서는 높이십시오.", "Minimum score margin between the taught location and the strongest competing location. Raise this for repetitive images.")
            },
            {
                "VisionTool.AutoMPoint.RepresentativeLoadedFormat",
                new DefaultCatalogMigration("대표 이미지 {0}장을 선택했습니다. 최적 패턴 찾기를 실행하십시오.", "Selected {0} representative images. Run Find best pattern.")
            },
            {
                "VisionTool.AutoMPoint.NoImage",
                new DefaultCatalogMigration("먼저 입력 이미지를 불러오십시오.", "Load an input image first.")
            },
            {
                "VisionTool.AutoMPoint.NoSelection",
                new DefaultCatalogMigration("적용할 제안 후보를 선택하십시오.", "Select a suggestion to apply.")
            },
            {
                "VisionTool.AutoMPoint.RepresentativeSuccessFormat",
                new DefaultCatalogMigration(
                    "대표 이미지 {0}장 중 {1}장 매칭 성공({2:0.0}%). 최적 후보 #{3}을 자동 선택했습니다. 드로잉을 확인한 뒤 적용하십시오.", "Matched {1} of {0} representative images ({2:0.0}%). Automatically selected best candidate #{3}. Review the drawing before applying it.",
                    ("대표 이미지 {0}장 중 {1}장 매칭 성공({2:0.0}%). 최적 후보 #{3}을 자동 선택했습니다. 드로잉을 확인한 뒤 적용하세요.", "Matched {1} of {0} representative images ({2:0.0}%). Automatically selected best candidate #{3}. Review the drawing before applying it."))
            },
            {
                "VisionTool.AutoMPoint.Changed",
                new DefaultCatalogMigration("입력 이미지 또는 분석 조건이 바뀌었습니다. 후보를 다시 분석하십시오.", "The input image or analysis settings changed. Analyze candidates again.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.ShowAdvancedSettings.Summary",
                new DefaultCatalogMigration("고유성 검증, 엣지 모델, Auto MPoint와 검색 최적화 항목을 펼칩니다.", "Expands uniqueness, edge-model, Auto MPoint, and search optimization settings.")
            },
            {
                "Shell.MainAction.ImageReadyDetail",
                new DefaultCatalogMigration("다음: 도구 선택 -> 미리보기 실행/확인 -> 파이프라인 추가", "Next: select a tool -> run/check preview -> add to pipeline")
            },
            {
                "Shell.WorkspaceEmptyStepPipelineDetail",
                new DefaultCatalogMigration("Preview로 확인한 Step을 검사 순서와 레이어 경로로 연결합니다.", "Connect previewed steps in inspection order with their layer routes.")
            },
            {
                "VisionTool.Verification.LineEdgeReasonFormat",
                new DefaultCatalogMigration("라인 {0}개 / 엣지점 {1}", "Lines {0}, edge {1}.")
            },
            {
                "VisionTool.Verification.LineEdgeFailureReason",
                new DefaultCatalogMigration("현재 기준을 통과한 라인 엣지 없음", "No line edge passed the current criteria.")
            },
            {
                "VisionTool.Review.Label.Edge",
                new DefaultCatalogMigration("엣지", "Edge")
            },
            {
                "VisionTool.Review.NoEdge",
                new DefaultCatalogMigration("엣지 없음", "no edge")
            },
            {
                "VisionTool.Line.Purpose.Edge",
                new DefaultCatalogMigration("엣지", "Edge")
            },
            {
                "VisionTool.Line.Purpose.EdgeHint",
                new DefaultCatalogMigration("선택 라인의 엣지점과 피팅 라인 안정성을 확인합니다.", "Edge points and fitted line stability for the selected line")
            },
            {
                "VisionTool.Line.Purpose.MeasureHint",
                new DefaultCatalogMigration("Line A 스캔 라인과 Line B 엣지 교차 거리 측정입니다.", "Line A scan lines to Line B edge intersections")
            },
            {
                "VisionTool.Review.LineIntersectionSummaryFormat",
                new DefaultCatalogMigration("교차 / 점 {0:0},{1:0} / 교차 {2} / 엣지 {3:0}", "Intersection / Point {0:0},{1:0} / Cross {2} / Edge {3:0}")
            },
            {
                "VisionTool.Review.LineIntersectionNoCrossSummaryFormat",
                new DefaultCatalogMigration("교차 / 교차 아니오 / 엣지 {0:0}", "Intersection / Cross No / Edge {0:0}")
            },
            {
                "VisionTool.Review.LineNeedPairSummaryFormat",
                new DefaultCatalogMigration("교차 / 라인 2개 필요 / 엣지 {0}", "Intersection / Need pair / Edge {0}")
            },
            {
                "VisionTool.MatchingGuide.EdgeHeader",
                new DefaultCatalogMigration("엣지 매칭 검증", "Edge Match Verification")
            },
            {
                "VisionTool.MatchingGuide.EdgeReadyState",
                new DefaultCatalogMigration("상태: 템플릿 준비 / 엣지 후보 검증 대기", "State: template ready / waiting for edge candidate verification")
            },
            {
                "VisionTool.MatchingGuide.EdgeReadyNext",
                new DefaultCatalogMigration("미리보기 실행 후 엣지 박스와 출력 레이어 확인", "Run preview, then check edge boxes and the output layer")
            },
            {
                "VisionTool.MatchingGuide.EdgeCriteriaFallback",
                new DefaultCatalogMigration("합격 기준: 엣지 박스, 점수, 출력 레이어 확인", "Pass criteria: check edge boxes, score, and output layer")
            },
            {
                "VisionTool.MatchingGuide.EdgeSuccessNext",
                new DefaultCatalogMigration("엣지 박스와 출력 레이어를 확인한 뒤 파이프라인에 추가", "Check edge boxes and the output layer, then add to pipeline")
            },
            {
                "VisionTool.MatchingReview.EdgeNoCandidateReason",
                new DefaultCatalogMigration("현재 Canny/점수 기준을 통과한 엣지 후보가 없습니다.", "No edge candidate passed the current Canny/score criteria.")
            },
            {
                "VisionTool.MatchingReview.EdgeScoreFailReasonFormat",
                new DefaultCatalogMigration("최고 엣지 점수 {0:0.###}가 기준 {1:0.###}보다 낮습니다.", "Best edge score {0:0.###} is below the criteria {1:0.###}.")
            },
            {
                "VisionTool.MatchingReview.EdgeCountFailReasonFormat",
                new DefaultCatalogMigration("엣지 후보 {0}개가 요구 {1}개보다 적습니다.", "Edge candidate count {0} is below the required {1}.")
            },
            {
                "VisionTool.MatchingReview.EdgeSuccessReason",
                new DefaultCatalogMigration("엣지 점수와 개수 기준을 통과했습니다.", "Edge score and count criteria passed.")
            },
            {
                "VisionTool.MatchingReview.EdgeSuccessNext",
                new DefaultCatalogMigration("엣지 박스와 출력 레이어를 확인한 뒤 파이프라인에 추가", "Check edge boxes and the output layer, then add to pipeline")
            },
            {
                "VisionTool.MatchingReview.EdgeNoCandidateCause",
                new DefaultCatalogMigration("원인 후보: Canny 범위, 엣지 대비, 템플릿 ROI, 최소 점수, 매칭 개수를 확인하세요.", "Cause candidates: Canny range, edge contrast, template ROI, min score, or match count.")
            },
            {
                "VisionTool.MatchingReview.EdgeScorePassFormat",
                new DefaultCatalogMigration("최고 엣지 점수 {0:0.###} >= {1:0.###}", "Best edge score {0:0.###} >= {1:0.###}.")
            },
            {
                "VisionTool.MatchingReview.EdgeScoreFailCause",
                new DefaultCatalogMigration("원인 후보: 엣지 대비가 약하거나 Canny 범위가 좁거나 ROI에 방해 패턴이 있습니다.", "Cause candidates: edge contrast is weak, Canny range is too narrow, or ROI contains distractors.")
            },
            {
                "VisionTool.MatchingReview.EdgeCountFailCause",
                new DefaultCatalogMigration("원인 후보: 검색 ROI가 좁거나 검색 간격이 크거나 엣지 모델 포인트가 부족합니다.", "Cause candidates: search ROI is too small, search step is too coarse, or edge model points are insufficient.")
            },
            {
                "VisionTool.MatchingReview.EdgeFailureReason",
                new DefaultCatalogMigration("엣지 매칭 실패: Canny 범위, 엣지 대비, ROI, 최소 점수를 확인하세요.", "Edge matching failed; check Canny range, edge contrast, ROI, and min score.")
            },
            {
                "VisionTool.LineReview.EdgeSuccessFormat",
                new DefaultCatalogMigration("라인 {0}개 / 엣지점 {1}개 / 피팅 길이 {2:0.#} px", "Lines {0} / edge points {1} / fit length {2:0.#} px.")
            },
            {
                "VisionTool.LineReview.EdgeSuccessHint",
                new DefaultCatalogMigration("엣지점이 검출되었습니다. 파이프라인 추가 전 피팅 라인 길이와 안정성을 확인하세요.", "Edge points were found; check fitted line length and stability before adding to the pipeline.")
            },
            {
                "VisionTool.LineReview.MeasureSuccessHint",
                new DefaultCatalogMigration("엣지 지지가 확인되었습니다. 측정 모드는 Line A 스캔 라인과 Line B 엣지의 거리를 비교합니다.", "Edge support was found; distance mode will compare Line A scan lines with Line B edges.")
            },
            {
                "VisionTool.LineReview.DistanceSuccessHint",
                new DefaultCatalogMigration("Line A/B 스캔 방향에서 엣지 간 거리를 측정했습니다.", "Line A/B scan directions produced a measurable edge-to-edge distance.")
            },
            {
                "VisionTool.LineReview.IntersectionSuccessHint",
                new DefaultCatalogMigration(
                    "Line A/B 피팅 라인이 교차했습니다. 교차점 위치와 엣지 지지를 확인하세요.", "Line A/B fitted lines crossed; check the point position and edge support.",
                    ("Line A/B 피팅 라인이 교차했습니다. 교차점 위치와 에지 지지를 확인하세요.", "Line A/B fitted lines crossed; check the point position and edge support."))
            },
            {
                "VisionTool.LineReview.IntersectionFailureCause",
                new DefaultCatalogMigration(
                    "원인 후보: Line A/B 엣지 누락, 평행한 피팅 라인, ROI 불일치, 낮은 대비를 확인하세요.", "Cause candidates: missing Line A/B edges, parallel fitted lines, ROI mismatch, or low contrast.",
                    ("원인 후보: Line A/B 에지 누락, 평행한 피팅 라인, ROI 불일치, 낮은 대비를 확인하세요.", "Cause candidates: missing Line A/B edges, parallel fitted lines, ROI mismatch, or low contrast."))
            },
            {
                "VisionTool.Preset.EdgeMatching.Basic.Description",
                new DefaultCatalogMigration("엣지 기본 검사: 안전한 Canny와 2px 검색 간격", "One edge match with safe Canny and 2 px search step.")
            },
            {
                "VisionTool.Preset.EdgeMatching.Fast.Description",
                new DefaultCatalogMigration("빠른 엣지 확인: 모델 포인트 축소, 거친 검색, 엄격한 점수", "Fewer model points, coarse search, and strict score for quick screening.")
            },
            {
                "VisionTool.Preset.EdgeMatching.Precise.Description",
                new DefaultCatalogMigration("정밀 엣지 확인: 더 많은 포인트, 1px 검색, 좁은 각도와 하이브리드 검증", "More edge points, 1 px search, narrow angle scan, and hybrid verification.")
            },
            {
                "VisionTool.Preset.Line.Fast.Description",
                new DefaultCatalogMigration("Line 빠른 검사: 빠른 엣지 확인을 위해 대비를 높이고 스캔 간격을 넓힘", "Higher contrast and wider scan interval for quick edge checks.")
            },
            {
                "PipelineReview.Guide.Current",
                new DefaultCatalogMigration("현재 Step", "Current Step")
            },
            {
                "PipelineReview.Guide.EmptyCurrentFormat",
                new DefaultCatalogMigration("{0}에 리뷰할 Step이 없습니다", "{0} has no review steps")
            },
            {
                "PipelineReview.Guide.RunningDecision",
                new DefaultCatalogMigration("Step 결과 대기", "Waiting for step result")
            },
            {
                "PipelineReview.Guide.RunningDetail",
                new DefaultCatalogMigration("선택한 Step의 리뷰 결과를 기다리는 중입니다.", "The selected step is waiting for the review result.")
            },
            {
                "PipelineReview.Guide.ValidationDetail",
                new DefaultCatalogMigration(
                    "검증 상세를 열어 라우트 또는 파라미터를 먼저 수정하십시오.", "Open the validation detail and fix the route or parameters first.",
                    ("검증 상세를 열어 라우트 또는 파라미터를 먼저 수정하세요.", "Open the validation detail and fix the route or parameters first."))
            },
            {
                "PipelineReview.Guide.DisabledNext",
                new DefaultCatalogMigration("Step을 켠 뒤 판정", "Enable this step before judging it")
            },
            {
                "PipelineReview.Guide.DisabledDetail",
                new DefaultCatalogMigration("이 Step은 꺼져 있어서 리뷰 중 건너뜁니다.", "This step is skipped during review because it is disabled.")
            },
            {
                "PipelineReview.Guide.CancelledNext",
                new DefaultCatalogMigration("리뷰를 다시 실행해 이 Step 판정", "Rerun review to evaluate this step")
            },
            {
                "PipelineReview.Guide.CancelledDetail",
                new DefaultCatalogMigration("리뷰 실행이 취소되어 이 Step은 판정되지 않았습니다.", "This step was not evaluated because the review run was cancelled.")
            },
            {
                "PipelineReview.Guide.InputMissingDetail",
                new DefaultCatalogMigration("선택한 입력 레이어에 이미지가 없어 아직 이 Step을 판정할 수 없습니다.", "The selected input layer has no image, so this step cannot be judged yet.")
            },
            {
                "PipelineReview.Guide.BeforeRunNext",
                new DefaultCatalogMigration("리뷰 실행으로 Step 출력 생성", "Run Review to create the step output")
            },
            {
                "PipelineReview.Guide.BeforeRunDetail",
                new DefaultCatalogMigration("리뷰 실행으로 이 Step의 출력 이미지와 측정 결과를 생성합니다.", "Run Review creates the output image and measured result for this step.")
            },
            {
                "PipelineReview.Guide.ThresholdFix",
                new DefaultCatalogMigration("입력 레이어, ROI, Threshold mode/값/범위, Adaptive Block/Weight를 먼저 확인하십시오.", "Check input layer, ROI, threshold mode, value/range, adaptive block size, and weight.")
            },
            {
                "PipelineReview.Guide.BlobFix",
                new DefaultCatalogMigration(
                    "입력 레이어 연결, threshold 극성, morphology 정리, ROI, 면적 제한, connectivity를 먼저 확인하십시오.", "Check input layer chaining, threshold polarity, morphology cleanup, ROI, area limits, and connectivity.",
                    ("입력 레이어 연결, threshold 극성, morphology 정리, ROI, 면적 제한, connectivity를 먼저 확인하세요.", "Check input layer chaining, threshold polarity, morphology cleanup, ROI, area limits, and connectivity."))
            },
            {
                "PipelineReview.Guide.ContourFix",
                new DefaultCatalogMigration("입력 레이어 연결, threshold 극성, morphology 정리, ROI, 면적 제한을 먼저 확인하십시오.", "Check input layer chaining, threshold polarity, morphology cleanup, ROI, and area limits.")
            },
            {
                "PipelineReview.Guide.LineFix",
                new DefaultCatalogMigration(
                    "ROI 위치, edge layer, polarity/contrast, sampling interval, projection direction, Pixel/mm를 먼저 확인하십시오.", "Check ROI placement, edge layer selection, polarity/contrast, sampling interval, projection direction, and Pixel/mm.",
                    ("ROI 위치, edge layer, polarity/contrast, sampling interval, projection direction, Pixel/mm를 먼저 확인하세요.", "Check ROI placement, edge layer selection, polarity/contrast, sampling interval, projection direction, and Pixel/mm."))
            },
            {
                "PipelineReview.Guide.MeanFix",
                new DefaultCatalogMigration("입력 레이어, ROI, Mean type, 조명/밝기 변화, 기준 범위를 먼저 확인하십시오.", "Check input layer, ROI, mean type, lighting or brightness drift, and target range.")
            },
            {
                "PipelineReview.Guide.MatchingFix",
                new DefaultCatalogMigration(
                    "template 이미지, 입력 레이어, ROI, score threshold, angle search, scale search를 먼저 확인하십시오.", "Check template image, input layer, ROI, score threshold, angle search, and scale search.",
                    ("template 이미지, 입력 레이어, ROI, score threshold, angle search, scale search를 먼저 확인하세요.", "Check template image, input layer, ROI, score threshold, angle search, and scale search."))
            },
            {
                "PipelineReview.Guide.GenericFix",
                new DefaultCatalogMigration("acceptance 기준을 바꾸기 전에 입력 레이어, 라우트, ROI, 파라미터를 먼저 확인하십시오.", "Check the input layer, route, ROI, and parameters before changing acceptance limits.")
            },
            {
                "PipelineReview.Guide.BranchDetailFormat",
                new DefaultCatalogMigration("분기: 이 Step은 이전 출력 {1} 대신 {0}을 입력으로 사용합니다.", "Branch: this step reads {0} instead of previous output {1}.")
            },
            {
                "PipelineReview.Guide.OkContinueDetailFormat",
                new DefaultCatalogMigration(
                    "이 Step은 통과했습니다. Step {0}/{1}로 이동해 다음 출력을 확인하십시오.", "This step passed. Move to Step {0}/{1} and confirm the next output.",
                    ("이 단계는 통과했습니다. 단계 {0}/{1}로 이동해 다음 출력을 확인하세요.", "This step passed. Move to Step {0}/{1} and confirm the next output."))
            },
            {
                "PipelineReview.Guide.OkFinalDetail",
                new DefaultCatalogMigration(
                    "마지막 Step이 통과했습니다. Pipeline 승인 전에 출력 이미지, 지표, 같은 Good/Bad 쌍을 비교하십시오.", "Final step passed. Compare the output image, metrics, and matching Good/Bad pair before accepting the pipeline.",
                    ("마지막 단계가 통과했습니다. Pipeline 승인 전에 출력 이미지, 지표, 같은 Good/Bad 쌍을 비교하세요.", "Final step passed. Compare the output image, metrics, and matching Good/Bad pair before accepting the pipeline."))
            },
            {
                "VisionTool.Affine.SuccessGuidance",
                new DefaultCatalogMigration("Destination 삼각형, 변환된 Source 프레임, 행렬, 유효 픽셀 비율을 확인한 뒤 Step을 추가하세요.", "Review the destination triangle, transformed source frame, matrix, and valid-pixel coverage before adding the Step.")
            },
            {
                "Pipeline.ResultRow.Cachedsteps",
                new DefaultCatalogMigration("캐시 Step", "Cached steps")
            },
            {
                "Pipeline.ResultAction.PreviewInput",
                new DefaultCatalogMigration("클릭하면 이 Step의 입력 이미지를 표시하고, 더블클릭하면 확대 보기로 엽니다.", "Click to show this step's input image. Double-click to open it.")
            },
            {
                "Pipeline.ResultAction.PreviewOutput",
                new DefaultCatalogMigration("클릭하면 이 Step의 출력 이미지를 표시하고, 더블클릭하면 확대 보기로 엽니다.", "Click to show this step's output image. Double-click to open it.")
            },
            {
                "Pipeline.ResultAction.PreviewOverlay",
                new DefaultCatalogMigration("클릭하면 이 Step의 Overlay 미리보기를 표시하고, 더블클릭하면 확대 보기로 엽니다.", "Click to show this step's overlay preview. Double-click to open it.")
            },
            {
                "PropertyGrid.DisplayName.Step_Name",
                new DefaultCatalogMigration("Step 이름", "Step Name")
            },
            {
                "VisionTest.SelectInputLayer",
                new DefaultCatalogMigration("입력 레이어를 선택하십시오.", "Select an input layer.")
            },
            {
                "PipelineBatch.Text",
                new DefaultCatalogMigration("파이프라인 배치 실행", "Pipeline Batch Run")
            },
            {
                "PipelineBatch.batchResultsLabel.Text",
                new DefaultCatalogMigration("배치 결과", "Batch Results")
            },
            {
                "PipelineBatch.stepPreviewLabel.Text",
                new DefaultCatalogMigration("Step 미리보기", "Step Preview")
            },
            {
                "PipelineBatch.NoSampleSets",
                new DefaultCatalogMigration("샘플 세트가 없습니다. 먼저 Pipeline Samples 창에서 샘플 세트를 저장하십시오.", "No sample sets. Save sample sets from the Pipeline Samples window first.")
            },
            {
                "PipelineBatch.MessageTitle",
                new DefaultCatalogMigration("파이프라인 배치", "Pipeline Batch")
            },
            {
                "PipelineBatch.CancelRequested",
                new DefaultCatalogMigration("취소 요청됨. 현재 Step이 중지될 때까지 대기합니다.", "Cancel requested. Waiting for the current step to stop.")
            },
            {
                "PipelineBatch.BatchFinished",
                new DefaultCatalogMigration("배치 완료. 전체: {0}, Pass: {1}, Fail: {2}", "Batch finished. Total: {0}, Pass: {1}, Fail: {2}")
            },
            {
                "PipelineBatch.SummarySaveFailedDetail",
                new DefaultCatalogMigration("배치 요약 저장 실패: {0}", "Batch summary save failed: {0}")
            },
            {
                "PipelineBatch.BatchCanceled",
                new DefaultCatalogMigration("배치가 취소되었습니다.", "Batch canceled.")
            },
            {
                "PipelineBatch.NoBatchResultSelected",
                new DefaultCatalogMigration("선택된 배치 결과가 없습니다.", "No batch result selected.")
            },
            {
                "PipelineBatch.NoBatchResult",
                new DefaultCatalogMigration("배치 결과가 없습니다.", "No batch result.")
            },
            {
                "PipelineBatchHistory.Text",
                new DefaultCatalogMigration("파이프라인 배치 이력", "Pipeline Batch History")
            },
            {
                "PipelineBatchHistory.batchRunsLabel.Text",
                new DefaultCatalogMigration("배치 실행 이력", "Batch Runs")
            },
            {
                "PipelineBatchHistory.stepPreviewLabel.Text",
                new DefaultCatalogMigration("Step 미리보기", "Step Preview")
            },
            {
                "PipelineBatchHistory.NoBatchSummary",
                new DefaultCatalogMigration("배치 요약이 없습니다.", "No batch summary.")
            },
            {
                "PipelineSamples.SelectRecipeSample",
                new DefaultCatalogMigration("샘플 이미지, 파이프라인, 기대 결과를 확인할 레시피 샘플을 선택하십시오.", "Select a recipe sample to load its image, pipeline, and expected result.")
            },
            {
                "PipelineSamples.StepFlow",
                new DefaultCatalogMigration("Step 흐름: {0}", "Step flow: {0}")
            },
            {
                "PipelineSamples.SelectSample",
                new DefaultCatalogMigration("샘플을 선택하십시오", "Select a sample")
            },
            {
                "PipelineAddStep.Text",
                new DefaultCatalogMigration("파이프라인 Step 추가", "Add Pipeline Step")
            },
            {
                "PipelineAddStep.captionLabel.Text",
                new DefaultCatalogMigration("파이프라인 Step 추가", "Add Pipeline Step")
            },
            {
                "PipelineAddStep.stepNameLabel.Text",
                new DefaultCatalogMigration("2. Step 이름", "2. Step Name")
            },
            {
                "PipelineAddStep.btnAdd.Text",
                new DefaultCatalogMigration("Step 추가", "Add Step")
            },
            {
                "PipelineAddStep.insertPositionValue.ToolTip",
                new DefaultCatalogMigration("새 Step이 삽입될 위치입니다.", "Where the new step will be inserted.")
            },
            {
                "PipelineAddStep.tbStepName.ToolTip",
                new DefaultCatalogMigration("Step 목록과 로그에 표시될 이름입니다.", "Name shown in the step list and run log.")
            },
            {
                "PipelineAddStep.cbInputLayer.ToolTip",
                new DefaultCatalogMigration("이 Step이 읽을 이미지입니다. 기본값은 이전 Step 출력이며, 다른 레이어를 고르면 분기 흐름입니다.", "Image source used by this step. The previous output is selected by default; choosing another layer creates a branch.")
            },
            {
                "PipelineAddStep.tbOutputLayer.ToolTip",
                new DefaultCatalogMigration("이 Step이 생성할 결과 레이어입니다. 입력과 다른 이름을 사용해야 합니다.", "Result layer created by this step. Keep it different from the input source.")
            },
            {
                "PipelineAddStep.flowPreviewPanel.ToolTip",
                new DefaultCatalogMigration("새 Step이 파이프라인 흐름에 어떻게 연결되는지 보여줍니다.", "Shows how this new step will connect to the pipeline.")
            },
            {
                "PipelineAddStep.chkAllowBranch.ToolTip",
                new DefaultCatalogMigration("이전 Step 출력이 아닌 별도 레이어를 의도적으로 읽을 때만 켭니다.", "Turn this on only when this step should intentionally read from a layer other than the previous output.")
            },
            {
                "PipelineAddStep.Validation.SelectTool",
                new DefaultCatalogMigration("Tool을 선택하십시오.", "Select a tool.")
            },
            {
                "PipelineAddStep.Validation.EnterStepName",
                new DefaultCatalogMigration("Step 이름을 입력하십시오.", "Enter a step name.")
            },
            {
                "PipelineAddStep.Validation.StepNameExists",
                new DefaultCatalogMigration("Step 이름 '{0}'이 이미 있습니다.", "Step name '{0}' already exists.")
            },
            {
                "PipelineAddStep.Validation.SelectInputLayer",
                new DefaultCatalogMigration("입력 이미지를 선택하십시오.", "Select an input layer.")
            },
            {
                "PipelineAddStep.Validation.EnterOutputLayer",
                new DefaultCatalogMigration("출력 이미지를 입력하십시오.", "Enter an output layer.")
            },
            {
                "PipelineAddStep.Validation.BranchInputSelected",
                new DefaultCatalogMigration("분기 입력입니다. 이전 출력 '{1}' 대신 '{0}'을 읽으려면 '분기 입력 허용'을 켜십시오.", "Branch input selected. Turn on 'Allow branch input' to read '{0}' instead of previous output '{1}'.")
            },
            {
                "PipelineAddStep.Flow.DefaultReady",
                new DefaultCatalogMigration("이전 출력 '{0}'이 이 Step의 입력이 됩니다.", "Default link: previous output '{0}' becomes this step input.")
            },
            {
                "Shell.ToolPreview",
                new DefaultCatalogMigration("도구 미리보기", "Tool Preview")
            },
            {
                "ToolView.NoInputImageDetail",
                new DefaultCatalogMigration(
                    "이미지를 로드해 이 도구의 테스트를 시작하십시오.", "Load an image to start testing this tool.",
                    ("이미지를 로드해 이 툴의 테스트를 시작하세요.", "Load an image to start testing this tool."))
            },
            {
                "PipelineReview.StepFlow",
                new DefaultCatalogMigration("Step 흐름", "Step Flow")
            },
            {
                "PipelineReview.StepFlow.HideToolTip",
                new DefaultCatalogMigration("Step 흐름 접기", "Collapse Step Flow")
            },
            {
                "PipelineReview.StepFlow.ShowToolTip",
                new DefaultCatalogMigration("Step 흐름 펼치기", "Expand Step Flow")
            },
            {
                "PipelineReview.Readiness.Route",
                new DefaultCatalogMigration("Step / 경로", "Steps / routes")
            },
            {
                "PipelineReview.Readiness.StepsReadyFormat",
                new DefaultCatalogMigration("Step {0}개 연결", "{0} step(s) connected")
            },
            {
                "PipelineReview.Readiness.AcceptanceReadyFormat",
                new DefaultCatalogMigration("판정 Step {0}개", "{0} judgment step(s)")
            },
            {
                "PipelineReview.Readiness.CalibrationMissingFormat",
                new DefaultCatalogMigration("mm Step {0}개 스케일 없음", "Scale missing in {0} mm step(s)")
            },
            {
                "PipelineReview.RunRequiredDetail",
                new DefaultCatalogMigration("리뷰 실행을 눌러 Step 결과를 갱신하십시오.", "Click Run Review to refresh step results.")
            },
            {
                "PipelineReview.OpenSelectedToolLearnButton",
                new DefaultCatalogMigration("도구 배우기", "Learn Tool")
            },
            {
                "PipelineReview.EditSelectedStepToolTip",
                new DefaultCatalogMigration("선택한 Step을 Recipe Manager 파라미터 편집기에서 엽니다.", "Open the selected step in the Recipe Manager parameter editor.")
            },
            {
                "PipelineReview.PreviousStepToolTip",
                new DefaultCatalogMigration("이전 Pipeline Step 선택", "Select the previous pipeline step")
            },
            {
                "PipelineReview.NextStepToolTip",
                new DefaultCatalogMigration("다음 Pipeline Step 선택", "Select the next pipeline step")
            },
            {
                "PipelineReview.FirstIssueStepToolTip",
                new DefaultCatalogMigration("첫 NG Pipeline Step 선택", "Select the first NG pipeline step")
            },
            {
                "PipelineReview.OpenSelectedToolLearnToolTip",
                new DefaultCatalogMigration("선택한 도구의 Learn 항목 열기", "Open the Learn topic for the selected tool")
            },
            {
                "PipelineReview.FixtureDesigner.EditProducerToolTip",
                new DefaultCatalogMigration("Fixture Matching Step을 Recipe Manager PropertyGrid에서 엽니다.", "Open the fixture Matching Step in the authoritative Recipe Manager PropertyGrid")
            },
            {
                "PipelineReview.FixtureDesigner.EditMeasurementToolTip",
                new DefaultCatalogMigration("후속 기준좌표 ROI Step을 Recipe Manager PropertyGrid에서 엽니다.", "Open the downstream reference-coordinate ROI Step in the authoritative Recipe Manager PropertyGrid")
            },
            {
                "PipelineReview.FixtureDesigner.Tool",
                new DefaultCatalogMigration("도구", "Tool")
            },
            {
                "PipelineReview.EmptyFlow",
                new DefaultCatalogMigration("Pipeline Step이 없습니다.", "No pipeline steps.")
            },
            {
                "PipelineReview.EmptyHint",
                new DefaultCatalogMigration("Tool View 또는 Pipeline 편집기에서 Step을 추가하십시오.", "Add steps from a tool view or the Pipeline editor.")
            },
            {
                "PipelineReview.NoStepsStatus",
                new DefaultCatalogMigration("Pipeline에 Step이 없습니다.", "Pipeline has no steps.")
            },
            {
                "PipelineReview.Execution.CompletedFormat",
                new DefaultCatalogMigration("완료 / {0} Step 결과", "Completed / {0} step results")
            },
            {
                "PipelineReview.Flow.DisabledStep",
                new DefaultCatalogMigration("비활성 Step", "Disabled step")
            },
            {
                "PipelineReview.StepDetails.Title",
                new DefaultCatalogMigration("Step 상세", "Step Details")
            },
            {
                "Shell.TutorialNotFoundMessage",
                new DefaultCatalogMigration("사용 설명서 파일이 없거나 손상되었습니다. OpenVisionLab의 Guide 폴더를 복원하거나 프로그램을 다시 받으십시오.\\n확인한 경로: {0}", "The user manual is missing or damaged. Restore the OpenVisionLab Guide folder or download the program again.\\nChecked path: {0}")
            },
            {
                "Main.Tooltip.RunStep",
                new DefaultCatalogMigration("선택한 검사 Step만 실행합니다.", "Run only the selected inspection step.")
            },
            {
                "Pipeline.AddStep",
                new DefaultCatalogMigration("Step 추가", "Add Step")
            },
            {
                "Pipeline.StepFlow",
                new DefaultCatalogMigration("Step 흐름", "Step Flow")
            },
            {
                "Pipeline.SelectStepFlow",
                new DefaultCatalogMigration("Step을 선택하면 이미지 흐름을 수정할 수 있습니다.", "Select a step to edit image flow.")
            },
            {
                "Pipeline.Menu.CopyStep",
                new DefaultCatalogMigration("Step 복사", "Copy Step")
            },
            {
                "Pipeline.Menu.PasteStepAfter",
                new DefaultCatalogMigration("복사한 Step 뒤에 붙여넣기", "Paste Step After")
            },
            {
                "Pipeline.Menu.DuplicateStep",
                new DefaultCatalogMigration("Step 복제", "Duplicate Step")
            },
            {
                "Pipeline.Menu.DisableStep",
                new DefaultCatalogMigration("Step 비활성", "Disable Step")
            },
            {
                "Pipeline.Menu.EnableStep",
                new DefaultCatalogMigration("Step 활성", "Enable Step")
            },
            {
                "Pipeline.Menu.RemoveStep",
                new DefaultCatalogMigration("Step 삭제", "Remove Step")
            },
            {
                "Pipeline.Menu.SampleImages",
                new DefaultCatalogMigration("샘플 이미지", "Sample Images")
            },
            {
                "Pipeline.Tooltip.ToolType",
                new DefaultCatalogMigration("다음에 추가할 Tool을 선택합니다. 입력/출력은 Add Step에서 확정합니다.", "Choose the tool for the next step. Input and output are confirmed in Add Step.")
            },
            {
                "Pipeline.Tooltip.DefaultInput",
                new DefaultCatalogMigration("Add Step을 열 때 기본 입력으로 사용할 레이어입니다.", "Default input used when Add Step opens.")
            },
            {
                "Pipeline.Tooltip.DefaultOutput",
                new DefaultCatalogMigration("Add Step을 열 때 제안할 출력 레이어입니다.", "Default output suggestion used when Add Step opens.")
            },
            {
                "Pipeline.Tooltip.Flow",
                new DefaultCatalogMigration("Step을 클릭하면 입력, 출력, 파라미터, 미리보기를 확인합니다.", "Click a step to inspect its input, output, parameters, and preview.")
            },
            {
                "Pipeline.Tooltip.ChainInput",
                new DefaultCatalogMigration("이전 활성 Step의 출력을 현재 Step 입력으로 연결합니다.", "Use the previous enabled step's output as this step's input.")
            },
            {
                "Pipeline.Tooltip.AddStep",
                new DefaultCatalogMigration("Tool, Step 이름, 입력, 출력을 확인하고 Step을 추가합니다.", "Open Add Step to confirm tool, step name, input, and output.")
            },
            {
                "Pipeline.Tooltip.AiRecipe",
                new DefaultCatalogMigration("AI Recipe에서 Pipeline Step을 생성합니다.", "Create pipeline steps from an AI recipe.")
            },
            {
                "Pipeline.Tooltip.PreviewLabel",
                new DefaultCatalogMigration("현재 미리보기 모드입니다. Pipeline Flow의 Step, IN, OUT을 클릭해 바꿀 수 있습니다.", "Current preview mode. Click Step, IN, or OUT in Pipeline Flow to change it.")
            },
            {
                "Pipeline.Tooltip.SaveProject",
                new DefaultCatalogMigration("Pipeline XML, 작업 이미지, Step 미리보기 이미지를 저장합니다.", "Save pipeline XML, workspace images, and step preview images.")
            },
            {
                "Pipeline.Tooltip.PublishAll",
                new DefaultCatalogMigration("선택/최신 결과만이 아니라 캐시된 모든 Step 출력을 반영합니다.", "Publish every cached step output instead of only the selected or latest result.")
            },
            {
                "Pipeline.Tooltip.SampleContext",
                new DefaultCatalogMigration("Sample Catalog에서 연 샘플 이미지와 Recipe를 표시합니다.", "Shows the sample image and recipe currently opened from Sample Catalog.")
            },
            {
                "Pipeline.Hint.CheckFailed",
                new DefaultCatalogMigration("검증 실패. 선택된 Step을 수정한 뒤 미리보기를 다시 실행하십시오.", "Check failed. Fix the selected step before Run Preview.")
            },
            {
                "Pipeline.Hint.CheckPassedReview",
                new DefaultCatalogMigration("검증 완료. 미리보기 전에 선택 항목을 확인하십시오.", "Check passed. Review the selected item before Run Preview.")
            },
            {
                "Pipeline.Hint.PreviewFailed",
                new DefaultCatalogMigration("미리보기 실패. 선택된 Step 상세를 확인하십시오.", "Preview failed. Check the selected step details.")
            },
            {
                "Pipeline.Hint.PublishRunPreviewFirst",
                new DefaultCatalogMigration("결과 반영 전에 미리보기를 먼저 실행하십시오.", "Run Preview before Publish Result.")
            },
            {
                "Pipeline.Hint.PublishRunPreviewBeforeSummary",
                new DefaultCatalogMigration("요약 결과 반영 전에 미리보기를 먼저 실행하십시오.", "Run Preview before publishing Summary.")
            },
            {
                "Pipeline.Hint.PublishNothing",
                new DefaultCatalogMigration("반영된 출력이 없습니다. 각 출력 레이어를 확인하십시오.", "Nothing was published. Check each output layer.")
            },
            {
                "Pipeline.Hint.ChainSelectPrevious",
                new DefaultCatalogMigration("첫 번째 이후 Step을 선택한 뒤 이전 출력을 연결하십시오.", "Select a step after the first one, then choose a previous output to chain.")
            },
            {
                "Pipeline.Hint.StepIoChanged",
                new DefaultCatalogMigration("Step 입출력이 변경되었습니다. 미리보기를 다시 실행하십시오.", "Step I/O changed. Run Preview again.")
            },
            {
                "Pipeline.Hint.ViewDetectedCropMissing",
                new DefaultCatalogMigration("검출 Crop이 없습니다. 미리보기를 먼저 실행하십시오.", "Detected crop is not available. Run Preview first.")
            },
            {
                "Pipeline.Hint.ViewSummaryMissing",
                new DefaultCatalogMigration("요약 미리보기 이미지가 없습니다. 미리보기를 먼저 실행하십시오.", "Summary has no preview image. Run Preview first.")
            },
            {
                "Pipeline.Hint.MetricsMissing",
                new DefaultCatalogMigration("Metric이 없습니다. 미리보기를 먼저 실행하십시오.", "No metrics are available. Run Preview first.")
            },
            {
                "Pipeline.Message.PublishRunPreviewFirst",
                new DefaultCatalogMigration("먼저 미리보기를 실행한 뒤 결과 반영으로 메인 작업영역의 출력 레이어를 업데이트하십시오.", "Run Preview first, then Publish Result to update the output layer in the main workspace.")
            },
            {
                "Pipeline.Message.PublishRunPreviewBeforeSummary",
                new DefaultCatalogMigration("먼저 미리보기를 실행한 뒤 요약 결과를 반영하십시오.", "Run Preview first, then publish the Summary result.")
            },
            {
                "Pipeline.Message.PublishNothing",
                new DefaultCatalogMigration("반영할 수 있는 출력 레이어가 없습니다. 각 Step의 출력 레이어를 확인하십시오.", "No output layer could be published. Check each step output layer.")
            },
            {
                "Pipeline.SummaryBadgeFormat",
                new DefaultCatalogMigration("요약 | Step {0} | Overlay {1}", "SUMMARY | Steps {0} | Overlays {1}")
            },
            {
                "Pipeline.SelectStep",
                new DefaultCatalogMigration("Step 선택", "Select a step")
            },
            {
                "Pipeline.SelectStepPreview",
                new DefaultCatalogMigration("결과를 보려면 Pipeline Step을 선택하십시오.", "Select a pipeline step to view its result.")
            },
            {
                "Pipeline.LinkedInputStatus",
                new DefaultCatalogMigration("연결 입력: 이 Step은 이전 출력 '{0}'을 사용합니다.", "Linked input: this step uses previous output '{0}'.")
            },
            {
                "Pipeline.SourceInputStatus",
                new DefaultCatalogMigration("원본 입력: 이 Step은 '{0}'에서 시작합니다.", "Source input: this step starts from '{0}'.")
            },
            {
                "Pipeline.FlowDisabledStep",
                new DefaultCatalogMigration("비활성 Step", "Disabled step")
            },
            {
                "Pipeline.FlowBranchMain",
                new DefaultCatalogMigration("분기: Main을 읽고 있습니다. 의도하지 않았다면 이전 출력 {0}을 연결하십시오.", "Branch: reads Main instead of {0}. Link Prev if this is not intentional.")
            },
            {
                "PipelineFlow.BranchStepTooltip",
                new DefaultCatalogMigration("분기 Step입니다. 이 Step은 이전 출력 '{1}' 대신 '{0}'을 읽습니다. 의도하지 않았다면 이전 출력 연결을 사용하십시오.", "Branch step. This step reads '{0}' instead of previous output '{1}'. Use Link Prev if this was not intentional.")
            },
            {
                "Threshold.AddStep",
                new DefaultCatalogMigration("+ {0} Step 추가", "+ Add {0} Step")
            },
            {
                "PropertyGrid.Property.InputLayer.Description",
                new DefaultCatalogMigration("이 Step에서 사용할 입력 이미지 레이어입니다. 연결된 Step은 보통 이전 Step의 출력 레이어를 입력으로 사용합니다.", "Layer image used as this step input. Linked steps normally use the previous step output.")
            },
            {
                "PropertyGrid.Property.OutputLayer.Description",
                new DefaultCatalogMigration("이 Step 결과를 저장할 레이어 이름입니다. 결과를 나중에 확인해야 하면 고유한 이름을 사용합니다.", "Layer name that stores this step result. Use a unique name when the result must be reviewed later.")
            },
            {
                "PropertyGrid.Property.USE_AS_FIXTURE_FRAME.Description",
                new DefaultCatalogMigration("단일 매칭 결과를 후속 Step이 사용할 위치·각도·균일 배율 기준으로 등록합니다. 매칭 개수는 1이어야 합니다.", "Publish this single Matching result as a center, angle, and uniform-scale fixture frame. NUM_MATCH must be 1.")
            },
            {
                "PropertyGrid.Property.USE_FIXTURE_FRAME.Description",
                new DefaultCatalogMigration("앞선 Matching Step의 기준을 사용합니다. 기본 모드는 단일 ROI의 X/Y 이동이며, RotateScale의 NormalizeImage 모드는 기준 좌표 영상으로 보정합니다. Preview와 Run은 명시적으로 실행해야 합니다.", "Use a previously published Matching fixture. The default mode translates one ROI in X/Y; RotateScale NormalizeImage maps the image into reference coordinates. Preview and Run remain explicit.")
            },
            {
                "PropertyGrid.Property.FIXTURE_FRAME_NAME.Description",
                new DefaultCatalogMigration("기준을 등록하는 Matching Step과 사용하는 검사 Step에서 같은 이름을 지정합니다.", "Use the same name on the Matching producer and each fixture consumer.")
            },
            {
                "PropertyGrid.Property.ALLOW_BRANCH_INPUT.Description",
                new DefaultCatalogMigration("Matching Step과 같은 원본 레이어를 의도적으로 다시 읽는 분기임을 명시합니다.", "Explicitly allow this step to read the same source layer as the Matching fixture producer.")
            },
            {
                "PropertyGrid.Property.USE_CANNY.Description",
                new DefaultCatalogMigration(
                    "매칭 전에 Canny 엣지 이미지를 사용할지 결정합니다.", "Use a Canny edge image before matching.",
                    ("매칭 전에 Canny 에지 이미지를 사용할지 결정합니다.", "Use a Canny edge image before matching."))
            },
            {
                "Shell.ToolRailCollapse",
                new DefaultCatalogMigration(
                    "도구 접기", "Collapse tools",
                    ("툴 접기", "Collapse tools"))
            },
            {
                "Shell.ToolRailExpand",
                new DefaultCatalogMigration(
                    "도구 펼치기", "Expand tools",
                    ("툴 펼치기", "Expand tools"))
            },
            {
                "Shell.ToolSearch.Hint",
                new DefaultCatalogMigration("도구·검사·파라미터·결과 검색", "Search tool, intent, parameter, or result")
            },
            {
                "Shell.ToolSearch.ClearToolTip",
                new DefaultCatalogMigration("도구 검색 지우기", "Clear tool search")
            },
            {
                "Shell.ToolSearch.OpenLearnToolTip",
                new DefaultCatalogMigration("이 도구의 Learn 주제 열기", "Open this tool's Learn topic")
            },
            {
                "Shell.ToolSearch.OpenSamplesToolTip",
                new DefaultCatalogMigration("이 도구의 공개 샘플 열기", "Open samples for this tool")
            },
            {
                "Shell.ToolSearch.OpenGuidedSetupToolTip",
                new DefaultCatalogMigration("이 도구의 Guided Setup 열기", "Open Guided Setup for this tool")
            },
            {
                "Shell.ToolSearch.AllFormat",
                new DefaultCatalogMigration("전체 {0}개 도구", "All {0} tools")
            },
            {
                "Shell.ToolSearch.ResultFormat",
                new DefaultCatalogMigration("{0}개 도구 찾음", "{0} tools found")
            },
            {
                "VisionTool.ParameterGuide.FallbackLineRisk",
                new DefaultCatalogMigration("다른 경계나 노이즈를 먼저 선택할 수 있으므로 선택된 엣지와 피팅선을 확인하세요.", "The first selected transition can be noise or another boundary, so review the selected edge and fitted line.")
            },
            {
                "VisionTool.ParameterGuide.FallbackLineCheck",
                new DefaultCatalogMigration("명시적 미리보기 후 신호 응답, 선택된 엣지, 피팅선, EdgeCount와 거리·각도 지표를 확인하세요.", "After explicit Preview, check the signal response, selected edge, fitted line, EdgeCount, and distance/angle metrics.")
            },
            {
                "VisionTool.ParameterGuide.Matching.UseCanny.Summary",
                new DefaultCatalogMigration("밝기 영상 대신 Canny 엣지 영상으로 템플릿 매칭할지 결정합니다.", "Controls whether template matching uses a Canny edge image instead of intensity.")
            },
            {
                "VisionTool.ParameterGuide.Matching.UseCanny.Impact",
                new DefaultCatalogMigration("형상 경계가 안정적일 때 유용할 수 있지만 약한 엣지가 끊기거나 배경 엣지가 많으면 불안정해질 수 있습니다.", "It can help when shape boundaries are stable, but weak broken edges or cluttered background edges can make matching unstable.")
            },
            {
                "VisionTool.ParameterGuide.Matching.UseCanny.Check",
                new DefaultCatalogMigration("템플릿과 입력의 엣지가 같은 물리 경계를 유지하는지와 최종 박스 위치를 확인하세요.", "Check that template and input edges retain the same physical boundary and verify the final box position.")
            },
            {
                "VisionTool.ParameterGuide.Matching.CannyRange.Summary",
                new DefaultCatalogMigration("Canny 전처리에서 약한 엣지와 강한 엣지를 구분하는 Low/High 범위입니다.", "The Canny Low/High range separating weak and strong edges during preprocessing.")
            },
            {
                "VisionTool.ParameterGuide.Matching.CannyRange.Impact",
                new DefaultCatalogMigration("올리면 약한 노이즈 엣지가 줄지만 대상 경계가 끊길 수 있습니다. 내리면 약한 경계를 살리지만 배경 엣지가 늘 수 있습니다.", "Raising suppresses weak noisy edges but can break the target boundary. Lowering retains weak boundaries but can add background edges.")
            },
            {
                "VisionTool.ParameterGuide.Matching.CannyRange.Check",
                new DefaultCatalogMigration("엣지 영상에서 대상 윤곽의 연속성과 배경 노이즈를 확인한 뒤 매칭 위치와 점수를 비교하세요.", "Check target-outline continuity and background noise in the edge image, then compare match position and score.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.ScoreMin.Summary",
                new DefaultCatalogMigration("엣지 방향 점수를 결과로 인정할 최소값입니다.", "The minimum edge-direction score required to accept a result.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.ScoreMin.Check",
                new DefaultCatalogMigration("엣지 박스와 중심, 실제 물리 특징, ScoreMax와 고유 매칭 상태를 함께 확인하세요.", "Check the edge box and center, physical feature, ScoreMax, and unique-match state together.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.CannyRange.Summary",
                new DefaultCatalogMigration("템플릿 엣지 모델과 입력 그래디언트에 사용할 Canny Low/High 범위입니다.", "The Canny Low/High range used to build the template edge model and source gradients.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.CannyRange.Impact",
                new DefaultCatalogMigration("올리면 약한 노이즈를 줄이지만 템플릿 윤곽이 끊길 수 있습니다. 내리면 약한 형상을 유지하지만 잡음 엣지가 늘 수 있습니다.", "Raising reduces weak noise but can break the template outline. Lowering retains weak shape detail but can add noisy edges.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.CannyRange.Check",
                new DefaultCatalogMigration("템플릿 윤곽의 연속성, 입력 엣지 박스와 중심, 최종 점수와 경쟁 후보를 확인하세요.", "Check template-outline continuity, source edge box and center, final score, and competing candidates.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.SearchStep.Summary",
                new DefaultCatalogMigration("검색 이미지에서 엣지 모델 후보 위치를 평가하는 픽셀 간격입니다.", "The pixel interval used to evaluate edge-model candidate positions in the search image.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.Pattern.Impact",
                new DefaultCatalogMigration("템플릿 크롭이 매칭할 물리 특징과 모델 엣지를 결정합니다. 작고 고유한 안정 특징은 경쟁 후보를 줄이고, 반복 무늬·배경·잘린 특징은 오선택과 NoMatch를 늘립니다.", "The crop defines both the physical feature and model edges. A compact, distinctive, stable feature reduces competitors; repetition, background, or clipping increases wrong selections and NoMatch.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.PolarityReversal.Summary",
                new DefaultCatalogMigration("한 후보의 모든 엣지 방향을 원본 그대로 또는 전체 반전 중 하나로만 비교하는 선택 옵션입니다.", "An opt-in mode that compares each candidate with either all taught edge directions unchanged or all directions globally reversed.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.AutoMPointPatternWidth.Impact",
                new DefaultCatalogMigration("넓히면 문맥과 엣지가 늘지만 배경·반복 부분·처리 시간이 늘고, 줄이면 국부 특징에 집중하지만 고유성이 약해질 수 있습니다.", "Wider windows add context and edges but also background, repeated content, and runtime; narrower windows focus locally but can weaken uniqueness.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.AutoMPointPatternHeight.Impact",
                new DefaultCatalogMigration("높이면 수직 문맥과 엣지가 늘지만 배경·처리 시간이 늘고, 낮추면 국부 특징에 집중하지만 잘리거나 반복될 수 있습니다.", "Taller windows add vertical context and edges but also background and runtime; shorter windows focus locally but can clip or repeat.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.AutoMPointFeatureQuality.Summary",
                new DefaultCatalogMigration("정확 매칭 검사 전에 대비·엣지 분포·방향 균형으로 후보 창을 선별하는 0..1 최소 품질입니다.", "The 0..1 minimum quality used to screen candidate windows by contrast, edge distribution, and directional balance before exact matching checks.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.AutoMPointFeatureQuality.Check",
                new DefaultCatalogMigration("탈락 이유, Suggested 창의 대비·엣지 분포와 Min uniqueness 및 대표 이미지 결과를 함께 확인하세요.", "Check reject reasons, contrast and edge distribution in Suggested windows, Min uniqueness, and representative-image results together.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.CannyAperture.Impact",
                new DefaultCatalogMigration("큰 커널은 노이즈를 넓게 평활화하지만 가는 엣지와 위치를 흐릴 수 있습니다. 3은 가장 국부적이고 빠른 시작값입니다.", "A larger aperture smooths noise over a wider area but can blur thin edges and position. Three is the most local and fastest starting value.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.UseL2Gradient.Check",
                new DefaultCatalogMigration("모델 윤곽·점 수, 약한 엣지 포함, Good/Bad 점수 분리와 실행 시간을 같은 Canny 범위에서 비교하세요.", "At the same Canny range, compare model outline and point count, weak-edge inclusion, Good/Bad score separation, and runtime.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.ContourRetrieval.Summary",
                new DefaultCatalogMigration("Canny 템플릿 엣지에서 모델 점을 수집할 윤곽 계층 방식을 선택합니다.", "Selects the contour hierarchy mode used to collect model points from the template Canny edges.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.ContourRetrieval.Risk",
                new DefaultCatalogMigration("내부 엣지가 조명·인쇄·표면 변화에 불안정하면 더 많은 윤곽이 오히려 재현성을 낮춥니다.", "When inner edges vary with lighting, print, or surface condition, collecting more contours can reduce repeatability.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.MaxTemplatePoints.Summary",
                new DefaultCatalogMigration("엣지 점 수집 후 실제 후보 점수 계산에 남길 템플릿 점의 최대 개수입니다.", "The maximum number of template points retained for actual candidate scoring after edge collection.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.MinGradient.Impact",
                new DefaultCatalogMigration("높이면 약한 노이즈 반응을 줄이지만 저대비 특징 점을 잃고, 낮추면 더 많은 약한 엣지가 점수에 참여합니다.", "Raising removes weak noise response but loses low-contrast feature points; lowering lets more weak edges participate in scoring.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.PyramidMinScore.Summary",
                new DefaultCatalogMigration("원본 해상도 검증 후보가 이 엣지 점수 이상일 때 Pyramid 제안을 채택하고 전체 검색 fallback을 생략하는 기준입니다.", "The edge-score threshold at original-resolution verification above which pyramid proposals are accepted without full-search fallback.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.UseHybrid.Summary",
                new DefaultCatalogMigration("상위 엣지 후보를 템플릿 영상 유사도로 다시 순위화하는 선택 검증 단계입니다.", "An optional verification stage that re-ranks top edge candidates using template-image similarity.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.UseHybrid.Impact",
                new DefaultCatalogMigration("반복되거나 비슷한 엣지 형상 사이 선택을 바꿀 수 있지만 공개 ScoreMax는 호환성을 위해 엣지 점수로 유지됩니다.", "It can change selection among repeated or similar edge shapes, while public ScoreMax remains the edge score for compatibility.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.UseHybrid.Check",
                new DefaultCatalogMigration("사용 전후 선택 위치·엣지 점수·내부 선택 점수·경쟁 후보와 Good/Bad·조명 변동 재현성을 확인하세요.", "Compare selected position, edge score, internal selection score, competitors, and Good/Bad plus lighting repeatability with Hybrid On and Off.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.HybridTopN.Summary",
                new DefaultCatalogMigration("영상 유사도로 다시 검사할 상위 엣지 후보 개수입니다.", "The number of top edge candidates rechecked with image similarity.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.HybridImageWeight.Summary",
                new DefaultCatalogMigration("상위 후보 선택 점수에서 영상 유사도가 차지하는 0..1 가중치입니다. 공개 결과 점수는 계속 엣지 점수입니다.", "The 0..1 weight of image similarity in top-candidate selection. The public result score remains the edge score.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.HybridImageWeight.Impact",
                new DefaultCatalogMigration("높이면 회색값·텍스처 유사성이 선택에 더 강하게 작용하고, 낮추면 엣지 방향 점수가 지배합니다.", "Raising gives gray-value and texture similarity more influence; lowering lets directed-edge score dominate.")
            },
            {
                "VisionTool.ParameterGuide.EdgeMatching.HybridImageWeight.Check",
                new DefaultCatalogMigration("동일 후보들의 엣지 점수, 내부 선택 순위, 실제 물리 위치와 조명·표면 변동 샘플의 안정성을 비교하세요.", "Compare candidate edge scores, internal selection order, actual physical location, and stability across lighting and surface variation.")
            },
            {
                "VisionTool.ParameterGuide.Line.Polarity.Check",
                new DefaultCatalogMigration("신호 응답 부호와 선택된 엣지 점, 이후 안정 후보, 피팅선을 확인하세요.", "Check signed signal response, selected edge point, later stable alternatives, and fitted line.")
            },
            {
                "VisionTool.ParameterGuide.Line.ProjectionDirection.Summary",
                new DefaultCatalogMigration("각 프로파일을 어느 방향으로 진행하며 첫 안정 엣지를 선택할지 결정합니다.", "Controls the profile traversal direction and therefore which first stable edge is selected.")
            },
            {
                "VisionTool.ParameterGuide.Line.ProjectionDirection.Check",
                new DefaultCatalogMigration("스캔 시작·끝 좌표, 선택 엣지와 이후 후보가 의도한 물리 경계에 놓이는지 확인하세요.", "Check scan start/end coordinates and verify the selected edge and later candidates lie on the intended physical boundary.")
            },
            {
                "VisionTool.ParameterGuide.Line.Contrast.Summary",
                new DefaultCatalogMigration("연속 픽셀 응답을 엣지 후보로 인정할 최소 밝기 차이입니다.", "The minimum brightness response required to treat a transition as an edge candidate.")
            },
            {
                "VisionTool.ParameterGuide.Line.SamplingStep.Impact",
                new DefaultCatalogMigration("작게 하면 더 많은 엣지 점을 수집해 세밀하지만 느리고 노이즈 영향이 늘 수 있습니다. 크게 하면 빠르지만 점이 부족해질 수 있습니다.", "A smaller step collects more edge points and detail but is slower and can include more noise. A larger step is faster but may leave too few points.")
            },
            {
                "VisionTool.ParameterGuide.Line.ScanDirection.Impact",
                new DefaultCatalogMigration("대상 경계와 맞지 않는 방향은 필요한 교차 프로파일을 만들지 못해 엣지 점이 부족하거나 다른 경계를 선택할 수 있습니다.", "A direction misaligned with the target boundary can produce too few useful crossings or select another boundary.")
            },
            {
                "VisionTool.ParameterGuide.Line.UseManualAngle.Summary",
                new DefaultCatalogMigration("LineDistance가 Line A의 엣지에서 거리 샘플 라인을 만들 때 자동 POINT_RANGE 방향 대신 수동 각도를 사용할지 결정합니다. 엣지 검색 방향이나 엣지 피팅 자체를 바꾸는 옵션은 아닙니다.", "Controls whether LineDistance builds distance-sampling lines from Line A with a manual angle instead of the automatic POINT_RANGE path. It does not change edge-search direction or edge fitting.")
            },
            {
                "VisionTool.ParameterGuide.Line.UseManualAngle.Risk",
                new DefaultCatalogMigration("잘못된 각도는 샘플 라인이 ROI 밖으로 나가거나 다른 경계를 교차하게 해 거리 수와 분포를 왜곡할 수 있습니다. 직접 Line 엣지 검출력을 높이는 설정으로 사용하지 마세요.", "A wrong angle can send samples outside the ROI or across another boundary, distorting distance count and distribution. Do not use it as an edge-detection-strength setting.")
            },
            {
                "VisionTool.ParameterGuide.Line.ManualAngle.Summary",
                new DefaultCatalogMigration("LineDistance가 Line A 엣지에서 거리 샘플 라인을 생성할 절대 각도(deg)입니다. 엣지 스캔 각도나 피팅선 각도가 아닙니다.", "The absolute angle in degrees used by LineDistance to generate distance-sampling lines from Line A. It is not the edge-scan angle or fitted-line angle.")
            },
            {
                "VisionTool.ParameterGuide.Line.ManualAngle.Impact",
                new DefaultCatalogMigration("값을 바꾸면 두 경계와 만나는 위치·샘플 수·거리 분포가 바뀔 수 있지만, LineGauge가 검출한 엣지 점과 피팅선은 그대로입니다.", "Changing it can alter boundary-intersection positions, sample count, and distance distribution, while LineGauge edge points and fitted edges remain unchanged.")
            },
            {
                "VisionTool.ParameterGuide.Line.ExtendFitLine.Summary",
                new DefaultCatalogMigration("직접 Line 결과의 피팅선 표시를 연장합니다. LineDistance에서는 Line A와 Line B가 모두 켜진 경우에만 엣지점 교차 대신 두 피팅선의 무한선 교차점으로 거리를 계산합니다.", "Extends the fitted-line drawing in a direct Line result. In LineDistance, fitted-edge distance replaces edge-point intersection only when both Line A and Line B enable it.")
            },
            {
                "VisionTool.ParameterGuide.Line.ExtendFitLine.Impact",
                new DefaultCatalogMigration("검출된 엣지 점은 바뀌지 않습니다. A/B 둘 다 켜면 거리 계산 방식이 피팅선 기반으로 바뀌어 DistancePx 분포가 달라질 수 있고, 한쪽만 켜면 그 전환은 일어나지 않습니다.", "Detected edge points do not change. Enabling both A and B switches distance construction to fitted edges and can change DistancePx distribution; enabling only one side does not switch the pair.")
            },
            {
                "VisionTool.ParameterGuide.Line.ExtendFitLine.BestWhen",
                new DefaultCatalogMigration("국부 엣지점의 흔들림보다 전체 직선 피팅을 기준으로 두 경계 사이 거리를 평가해야 하고 두 선이 충분히 직선일 때 사용하세요.", "Use it when distance between two sufficiently straight boundaries should follow the global line fits rather than local edge-point variation.")
            },
            {
                "VisionTool.ParameterGuide.Line.ExtendFitLine.Risk",
                new DefaultCatalogMigration("곡선·짧은 엣지·잘못 피팅된 선에서는 무한선 교차가 실제 표면과 다른 거리를 만들 수 있습니다. 한쪽만 설정하고 피팅 거리라고 오해하지 마세요.", "On curved, short, or poorly fitted edges, infinite-line intersections can produce distances away from the physical surfaces. Do not enable only one side and assume fitted-edge distance is active.")
            },
            {
                "VisionTool.ParameterGuide.Line.ExtendFitLine.Check",
                new DefaultCatalogMigration("A/B 엣지점과 피팅선이 같은 물리 경계를 지지하는지 확대 확인하고, 두 옵션 상태와 DistancePxMin/Max/Avg/Range를 함께 기록하세요.", "Zoom in to verify that A/B edge points support the same physical boundaries as their fits, and record both toggle states with DistancePxMin/Max/Avg/Range.")
            },
            {
                "VisionTool.ParameterGuide.Line.ExtendLength.Impact",
                new DefaultCatalogMigration("직접 Line의 피팅선 표시 길이는 달라지지만 엣지점과 피팅 방향은 바뀌지 않습니다. 동일한 A/B 피팅선에서는 LineDistance 수치도 바뀌지 않아야 합니다.", "It changes the visible fitted-line extent but not edge points or fit direction. With the same A/B fits, LineDistance values should remain unchanged.")
            },
            {
                "VisionTool.ParameterGuide.Line.UseAverageFilter.Risk",
                new DefaultCatalogMigration("켜져 있다는 표시만 보고 이상 엣지가 제거된다고 판단하면 검증되지 않은 Recipe를 승인할 수 있습니다.", "Assuming outlier edges are removed merely because this displays enabled can cause approval of an unverified Recipe.")
            },
            {
                "VisionTool.ParameterGuide.Line.UseAverageFilter.Check",
                new DefaultCatalogMigration("명시적 미리보기 전후 결과가 동일한지 확인하고, 실제 엣지 선택은 Contrast·Thickness·Sampling step·ROI·극성으로 검증하세요.", "Confirm explicit Preview results remain identical, and validate actual edge selection with Contrast, Thickness, Sampling step, ROI, and polarity.")
            },
            {
                "VisionTool.ParameterGuide.Line.AverageDifference.Impact",
                new DefaultCatalogMigration("값을 바꿔도 현재 엣지 점, 피팅선, 거리 수치가 바뀌지 않습니다. 현재 동작하는 GV 임계값으로 해석하지 마세요.", "Changing it does not alter current edge points, fitted lines, or distance metrics. Do not interpret it as an active GV threshold.")
            },
            {
                "VisionTool.ParameterGuide.Line.AverageFilterType.Impact",
                new DefaultCatalogMigration("X와 Y를 바꿔도 현재 엣지 점, 피팅선, 거리 결과가 바뀌지 않습니다.", "Changing X to Y does not alter current edge points, fitted lines, or distance results.")
            },
            {
                "VisionTool.ParameterGuide.Line.ShowEdges.Impact",
                new DefaultCatalogMigration("현재 WPF/Pipeline에서 바꿔도 엣지 검출, EdgePointCount, 수치와 드로잉은 달라지지 않습니다.", "In current WPF/Pipeline, changing it does not alter edge detection, EdgePointCount, metrics, or drawings.")
            },
            {
                "VisionTool.ParameterGuide.Line.ShowEdges.Check",
                new DefaultCatalogMigration("EdgePointCount가 변하지 않는지와 현재 WPF/Pipeline 엣지 오버레이가 유지되는지 확인하세요.", "Verify that EdgePointCount is unchanged and current WPF/Pipeline edge overlays remain visible.")
            },
            {
                "VisionTool.ParameterGuide.Affine.BorderType.Impact",
                new DefaultCatalogMigration("Constant는 BorderValue로 채우고, Replicate/Reflect/Wrap 계열은 가장자리 값을 연장하거나 반복해 서로 다른 인공 무늬와 엣지를 만들 수 있습니다.", "Constant fills with BorderValue; Replicate, Reflect, and Wrap variants extend or repeat edge values and can create different artificial patterns and edges.")
            },
            {
                "VisionTool.ParameterGuide.Affine.BorderType.Check",
                new DefaultCatalogMigration("Preview 외곽의 채움 무늬와 인공 엣지, AffineValidPixelRatio, 후속 Threshold/Blob/Contour 후보가 프레임 밖 채움에서 생기지 않는지 확인하세요.", "Check Preview border patterns and artificial edges, AffineValidPixelRatio, and whether downstream Threshold, Blob, or Contour candidates arise from frame-exterior filling.")
            },
            {
                "VisionTool.ParameterGuide.Affine.BorderValue.Check",
                new DefaultCatalogMigration("Constant Preview에서 경계 밝기와 후속 이진화/엣지 후보를 확인하고, 다른 BorderType에서는 값을 바꿔도 결과가 변하지 않는지 확인하세요.", "In a Constant-border Preview, check border brightness and downstream binary or edge candidates; with another BorderType, verify changing the value does not change the result.")
            },
            {
                "VisionTool.ParameterGuide.Common.Name.Summary",
                new DefaultCatalogMigration("Recipe와 결과에서 이 Tool 또는 Step을 식별하는 이름입니다.", "The name that identifies this Tool or Step in the recipe and results.")
            },
            {
                "VisionTool.ParameterGuide.Common.Name.Impact",
                new DefaultCatalogMigration("이름은 결과 검색과 Step 식별을 바꾸지만 영상처리 계산은 바꾸지 않습니다.", "The name changes result lookup and Step identity, not the image-processing calculation.")
            },
            {
                "VisionTool.ParameterGuide.Common.AdaptiveThresholdValue.Check",
                new DefaultCatalogMigration("전경 위치와 다음 Step에 전달되는 밝기를 확인하세요.", "Check foreground locations and intensity passed to the next Step.")
            },
            {
                "VisionTool.ParameterGuide.Threshold.MaxValue.Impact",
                new DefaultCatalogMigration("전경 위치보다 출력 강도와 후속 밝기 기반 Step에 영향을 줍니다.", "It affects foreground intensity and downstream intensity-based Steps more than location.")
            },
            {
                "VisionTool.ParameterGuide.Threshold.MaxValue.Check",
                new DefaultCatalogMigration("전경 위치와 다음 Step에 전달되는 밝기 범위를 확인하세요.", "Check foreground locations and the intensity range passed to the next Step.")
            },
            {
                "VisionTool.ParameterGuide.EdgeDetection.Type.Summary",
                new DefaultCatalogMigration("Canny·Sobel·Scharr·Laplacian 중 사용할 엣지 계산 방식을 선택합니다.", "Selects the edge calculation method: Canny, Sobel, Scharr, or Laplacian.")
            },
            {
                "VisionTool.ParameterGuide.EdgeDetection.Type.Impact",
                new DefaultCatalogMigration("방식에 따라 출력이 이진 엣지 또는 미분 강도 영상이 되고 활성 파라미터도 바뀝니다.", "The method changes the output between binary edges and derivative-magnitude images and changes the active parameters.")
            },
            {
                "VisionTool.ParameterGuide.EdgeDetection.Type.Check",
                new DefaultCatalogMigration("동일 샘플에서 엣지 위치·연속성·두께, EdgePointCount와 후속 Contour/Line 안정성을 비교하세요.", "On the same samples, compare edge location, continuity, thickness, EdgePointCount, and downstream Contour or Line stability.")
            },
            {
                "VisionTool.ParameterGuide.EdgeDetection.CannyLow.Summary",
                new DefaultCatalogMigration("Canny에서 강한 엣지에 연결된 약한 엣지를 유지할지 결정하는 낮은 밝기 기울기 기준입니다.", "The lower Canny gradient threshold deciding which weak edges connected to strong edges are retained.")
            },
            {
                "VisionTool.ParameterGuide.EdgeDetection.CannyLow.Impact",
                new DefaultCatalogMigration("낮추면 약한 경계가 더 이어지지만 질감과 노이즈 엣지도 늘고, 높이면 약한 경계가 끊길 수 있습니다.", "Lower values connect more weak boundaries but add texture and noise edges; higher values can break weak boundaries.")
            },
            {
                "VisionTool.ParameterGuide.EdgeDetection.CannyHigh.Summary",
                new DefaultCatalogMigration("Canny 이력 임계처리에서 강한 엣지 시작점을 정하는 높은 밝기 기울기 기준입니다.", "The upper Canny gradient threshold that defines strong edge seeds for hysteresis.")
            },
            {
                "VisionTool.ParameterGuide.EdgeDetection.CannyHigh.Check",
                new DefaultCatalogMigration("Low보다 크거나 같은지 확인하고 저대비 경계 보존, 노이즈와 엣지 연속성을 비교하세요.", "Verify it is not below Low, then compare low-contrast retention, noise, and edge continuity.")
            },
            {
                "VisionTool.ParameterGuide.EdgeDetection.CannyAperture.Check",
                new DefaultCatalogMigration("3·5·7 중에서 최소 특징 보존, 엣지 위치·두께와 처리 시간을 비교하세요.", "Among 3, 5, and 7, compare minimum-feature retention, edge location and thickness, and runtime.")
            },
            {
                "VisionTool.ParameterGuide.EdgeDetection.UseL2.Impact",
                new DefaultCatalogMigration("켜면 경계선 근처 기울기 크기가 더 정확해져 임계값 부근 엣지와 처리 시간이 달라질 수 있습니다.", "Enabling gives more accurate gradient magnitude, which can change near-threshold edges and runtime.")
            },
            {
                "VisionTool.ParameterGuide.EdgeDetection.UseL2.Check",
                new DefaultCatalogMigration("동일 Low/High에서 경계 연속성, 불필요한 엣지와 처리 시간을 켜기 전후로 비교하세요.", "With the same Low and High values, compare continuity, unwanted edges, and runtime on and off.")
            },
            {
                "VisionTool.ParameterGuide.EdgeDetection.SobelKernel.Check",
                new DefaultCatalogMigration("홀수 값인지 확인하고 최소 특징, 엣지 위치·두께, EdgePointCount와 처리 시간을 비교하세요.", "Verify an odd value, then compare minimum features, edge location and thickness, EdgePointCount, and runtime.")
            },
            {
                "VisionTool.ParameterGuide.EdgeDetection.LaplacianKernel.Check",
                new DefaultCatalogMigration("홀수 값인지 확인하고 엣지 위치·이중선·노이즈, 최소 특징과 후속 Contour 안정성을 확인하세요.", "Verify an odd value, then inspect edge location, double lines, noise, minimum features, and downstream Contour stability.")
            },
            {
                "VisionTool.ParameterGuide.RotateScale.Border.Check",
                new DefaultCatalogMigration("회전된 Preview 외곽의 검정 띠·반복 무늬·인공 엣지와 후속 Blob/Contour 후보를 확인하세요.", "Check black bands, repeated patterns, artificial edges, and downstream Blob or Contour candidates near the rotated Preview border.")
            },
            {
                "RoiArray.InvalidRows",
                new DefaultCatalogMigration("행 수는 1 이상의 정수로 입력하십시오.", "Rows must be a positive whole number.")
            },
            {
                "RoiArray.InvalidColumns",
                new DefaultCatalogMigration("열 수는 1 이상의 정수로 입력하십시오.", "Columns must be a positive whole number.")
            },
            {
                "RoiArray.InvalidRowGap",
                new DefaultCatalogMigration("행 간격(mm)은 유한한 숫자로 입력하십시오.", "Row gap (mm) must be a finite number.")
            },
            {
                "RoiArray.InvalidColumnGap",
                new DefaultCatalogMigration("열 간격(mm)은 유한한 숫자로 입력하십시오.", "Column gap (mm) must be a finite number.")
            },
            {
                "PipelineReview.MatcherDiagnostics.ModelCaption",
                new DefaultCatalogMigration("학습 엣지 모델", "Trained edge model")
            },
            {
                "PipelineReview.DetailColumn.EdgeGv",
                new DefaultCatalogMigration("엣지 GV", "Edge GV")
            },
            {
                "PipelineReview.MatcherDiagnostics.Label.Rawedgepoints",
                new DefaultCatalogMigration("원본 엣지점 수", "Raw edge points")
            },
            {
                "PipelineReview.MatcherDiagnostics.Label.Edgecoverage",
                new DefaultCatalogMigration("엣지 분포 면적", "Edge coverage")
            },
            {
                "PipelineReview.MatcherDiagnostics.Label.Edgeseeds",
                new DefaultCatalogMigration("엣지 시작점 수", "Edge seeds")
            },
            {
                "PipelineReview.MatcherDiagnostics.LevelEvidenceFormat",
                new DefaultCatalogMigration("{0:0}x{1:0} / 엣지 {2:0} / 분포 면적 {3:0.###} / {4}", "{0:0}x{1:0} / edges {2:0} / coverage {3:0.###} / {4}")
            },
            {
                "PipelineReview.MatcherDiagnostics.ModelFormat",
                new DefaultCatalogMigration("학습 엣지 모델 — {0}x{1}, {2}점", "Trained edge model — {0}x{1}, {2} points")
            },
            {
                "PipelineReview.CircleEvidence.SelectedEdge",
                new DefaultCatalogMigration("선택 엣지", "Selected edge")
            },
            {
                "PipelineReview.CircleEvidence.ResponseSeries",
                new DefaultCatalogMigration("부호 있는 엣지 응답(ΔGV)", "Signed edge response (ΔGV)")
            },
            {
                "PipelineReview.CircleEvidence.ProfileGuideFormat",
                new DefaultCatalogMigration("상태 {0}. 엣지 강도 {1:0.###} GV; 대비 기준 {2:0.###} GV. {3}", "State {0}. Edge strength {1:0.###} GV; contrast gate {2:0.###} GV. {3}")
            },
            {
                "PipelineReview.CircleEvidence.State.Edgecandidate",
                new DefaultCatalogMigration("엣지 후보", "Edge candidate")
            },
            {
                "PipelineReview.CircleEvidence.FitSummaryFormat",
                new DefaultCatalogMigration("스캔 {0} | 엣지 {1} | 유효점 {2} | S {3:0.###} >= {4:0.###} | R {5:0.###} px | RMS {6:0.###} <= {7:0.###} px", "{0} scans | edge {1} | inlier {2} | S {3:0.###} >= {4:0.###} | R {5:0.###} px | RMS {6:0.###} <= {7:0.###} px")
            },
            {
                "PipelineReview.CircleEvidence.NoFitSummaryFormat",
                new DefaultCatalogMigration("스캔 {0} | 엣지 {1} | S 기준 >= {2:0.###} | 피팅된 원 없음", "{0} scans | edge {1} | S gate >= {2:0.###} | no fitted circle")
            },
            {
                "Workbench.Pending.CountFormat",
                new DefaultCatalogMigration("변경 {0}건", "{0} changes")
            },
            {
                "Workbench.Status.Previous",
                new DefaultCatalogMigration("이전 결과", "Previous")
            },
            {
                "Workbench.Command.BatchAll",
                new DefaultCatalogMigration("일괄 검사 (전체 이미지)", "Batch (all images)")
            },
            {
                "Workbench.Tool.NTest",
                new DefaultCatalogMigration("N장 테스트", "Test on N images")
            },
            {
                "Workbench.Action.NImageProgressFormat",
                new DefaultCatalogMigration("N장 테스트 {0}/{1} · {2}", "N-image test {0}/{1} · {2}")
            },
            {
                "Workbench.Action.NImageCompletedFormat",
                new DefaultCatalogMigration("N장 테스트 완료 · {0}장 (앞 단계 {3}개 포함)", "N-image test completed · {0} images ({3} predecessors included)")
            },
            {
                "Workbench.Action.NImageStoppedFormat",
                new DefaultCatalogMigration("N장 테스트 중지 · {0}장 (계획 {1}장 · 앞 단계 {3}개 포함)", "N-image test stopped · {0} images (planned {1} · {3} predecessors included)")
            },
            {
                "VisionTool.Status.PreviewNg",
                new DefaultCatalogMigration("미리보기 NG", "Preview NG")
            },
            // 중지가 실행 중인 단계까지 바로 취소하도록 바뀌어 "현재 이미지 처리 후" 문구를 고쳤습니다.
            {
                "Workbench.Shortcuts.Stop",
                new DefaultCatalogMigration("중지 (현재 이미지 처리 후)", "Stop after the current image")
            },
            {
                "Workbench.Command.StopTooltip",
                new DefaultCatalogMigration(
                    "중지 (Shift+F5) — 현재 이미지 처리 후 멈춤", "Stop (Shift+F5) — after the current image",
                    ("중지 (Shift+F5) — 실행 중인 단계에서 멈춤", "Stop (Shift+F5) — at the running step"))
            },
            {
                "Workbench.Batch.Stopping",
                new DefaultCatalogMigration("현재 이미지 처리 후 중지…", "Stopping after the current image…")
            },
            // Prior shipped defaults for the operator wording and LineFixture updates.
            {
                "VisionTool.AreaReview.BoxFormat",
                new DefaultCatalogMigration("최대 박스 {0:0.#}x{1:0.#}", "Max box {0:0.#}x{1:0.#}.")
            },
            {
                "VisionTool.Verification.LineDistanceReasonFormat",
                new DefaultCatalogMigration("거리 {0:0.#} px / 검출 {1:0}개", "Distance {0:0.#} px, count {1:0}.")
            },
            {
                "VisionTool.Review.Label.Count",
                new DefaultCatalogMigration("검출", "Count")
            },
            {
                "VisionTool.MatchingReview.FeatureSuccessReason",
                new DefaultCatalogMigration("Ratio/RANSAC 기준과 특징 기하가 통과했습니다.", "Feature geometry passed the Ratio/RANSAC criteria.")
            },
            {
                "VisionTool.LineReview.DistanceSuccessWithMmFormat",
                new DefaultCatalogMigration("거리 {0:0.#} px / {1:0.###} mm / 검출 {2:0}개", "Distance {0:0.#} px / {1:0.###} mm / detected {2:0}.")
            },
            {
                "PipelineReview.Guide.ValidationDecision",
                new DefaultCatalogMigration("아직 Pipeline 판정 불가", "Pipeline cannot be judged yet")
            },
            {
                "PipelineReview.Guide.FailedDetailFormat",
                new DefaultCatalogMigration("NG 원인: {0}", "NG reason: {0}")
            },
            {
                "PipelineReview.Guide.OkDecisionFormat",
                new DefaultCatalogMigration("{0}: 출력 승인", "{0}: output accepted")
            },
            {
                "Log.Tooltip.Copy",
                new DefaultCatalogMigration("현재 세션의 모든 로그를 복사합니다.", "Copy all logs in the current session.")
            },
            {
                "Log.FiltersOff",
                new DefaultCatalogMigration("필터 없음", "Filters off")
            },
            {
                "Log.Tooltip.AllLogs",
                new DefaultCatalogMigration("모든 로그를 표시합니다. 켜져 있으면 레벨/영역 필터가 비활성화됩니다.", "Show every log line. Level and Area filters are disabled while this is on.")
            },
            {
                "Shell.ToolReadiness.LineScalePixelOnlyDescription",
                new DefaultCatalogMigration("Line A/B의 Pixel / mm가 0입니다. 픽셀 결과는 설정할 수 있지만 mm 결과를 사용하면 안 됩니다. Preview를 직접 실행하세요.", "Line A/B Pixel / mm is 0. Pixel results can be configured, but mm results must not be used. Run Preview explicitly.")
            },
            {
                "Shell.ToolReadiness.LineScaleReviewDescription",
                new DefaultCatalogMigration("Line A/B의 Pixel / mm 값이 없거나 유효하지 않거나 서로 다릅니다. mm 결과를 사용하기 전에 두 값을 확인하고 Preview를 직접 실행하세요.", "Line A/B Pixel / mm values are missing, invalid, or inconsistent. Review both values before using mm results, then run Preview explicitly.")
            },
            {
                "Shell.ToolReadiness.LineScaleConfiguredBadgeFormat",
                new DefaultCatalogMigration("mm {0}", "mm {0}")
            },
            {
                "Shell.ToolReadiness.LineScaleConfiguredDescriptionFormat",
                new DefaultCatalogMigration("Line A/B의 Pixel / mm 값이 {0} mm/px로 일치합니다. mm 결과를 신뢰하기 전에 실제 교정 근거를 확인하고 Preview를 직접 실행하세요.", "Line A/B Pixel / mm values match at {0} mm/px. Verify the real calibration evidence before trusting mm results, then run Preview explicitly.")
            },
            {
                "VisionTool.ParameterGuide.Matching.ScaleStep.Impact",
                new DefaultCatalogMigration("작게 하면 더 세밀하지만 느려집니다. 크게 하면 빠르지만 최적 크기 사이를 건너뛸 수 있습니다.", "A smaller step is finer but slower. A larger step is faster but can skip the best target size.")
            },
            {
                "VisionTool.ParameterGuide.Affine.OutputWidth.Check",
                new DefaultCatalogMigration("ResultImageWidth, 목표 점/프레임의 좌우 잘림, AffineValidPixelRatio, 처리 시간과 후속 ROI가 모두 캔버스 안에 있는지 확인하세요.", "Check ResultImageWidth, left/right clipping of destination points and frame, AffineValidPixelRatio, runtime, and whether all downstream ROIs remain inside the canvas.")
            },
            {
                "Workbench.Failure.Detail.06LineFitInvalid",
                new DefaultCatalogMigration("Fitting Line을 만들지 못했습니다(#{0}). 에지 점 {1}개, 방향 {2}", "LineGauge fit line is invalid in result #{0}. EdgeCount={1}, Direction={2}.")
            },
            {
                "Workbench.Validate.InputBMissing",
                new DefaultCatalogMigration("입력 B를 만드는 앞 단계가 없습니다.", "No earlier step creates input B.")
            },
            {
                "Workbench.Metric.LineLengthMax",
                new DefaultCatalogMigration("직선 길이", "Line length")
            },
            {
                "Workbench.Metric.LineAngleAvg",
                new DefaultCatalogMigration("직선 각도", "Line angle")
            },
            {
                "Workbench.Metric.DistanceMmRange",
                new DefaultCatalogMigration("거리 편차", "Distance range")
            },
            {
                "Workbench.Metric.ResultImageWidth",
                new DefaultCatalogMigration("결과 폭", "Result width")
            },
            {
                "Workbench.Validate.Detail.06Time",
                new DefaultCatalogMigration("처리 시간 상한은 0 이상이어야 합니다.", "MaxElapsedMilliseconds cannot be negative.")
            },
            {
                "Workbench.Validate.Detail.40Calibration",
                new DefaultCatalogMigration("mm 판정에는 PIXELPERMM > 0이어야 합니다.", "PIXELPERMM must be greater than 0 when an mm acceptance metric is used.")
            },
            {
                "Workbench.Validate.Detail.51NormalizeRoi",
                new DefaultCatalogMigration("NormalizeImage는 원본 전체를 사용합니다. ROI와 마스크는 사용할 수 없습니다.", "NormalizeImage works on the complete source image and does not accept ROI or masks.")
            },
            {
                "Workbench.Validate.Detail.56FixtureInput",
                new DefaultCatalogMigration("입력 이미지 ‘{0}’는 좌표 기준의 원본 이미지 ‘{1}’와 같아야 합니다.", "input layer '{0}' must match fixture source layer '{1}'.")
            },
            {
                "Workbench.Batch.Unlabeled",
                new DefaultCatalogMigration("양불 미지정", "Labels unspecified")
            },
            {
                "Workbench.ValidationSet.HashMissing",
                new DefaultCatalogMigration("저장된 이미지 내용 정보가 없습니다: {0}", "Saved image content identity is missing: {0}")
            },
            {
                "Workbench.History.Match",
                new DefaultCatalogMigration("정합/라벨", "Match/labeled")
            },
            {
                "Workbench.Llm.ContextChanged",
                new DefaultCatalogMigration("현재 작업 대상이 바뀌었습니다. 창을 닫고 다시 열어 검증하세요.", "The current work context changed. Close and reopen this dialog, then validate again.")
            },
            {
                "PropertyGrid.ProfileCorner.InvalidScale",
                new DefaultCatalogMigration("배율은 0 이상의 유한한 값이어야 합니다.", "Resolution must be finite and nonnegative.")
            },
            {
                "PropertyGrid.Type.EdgeBasedMatchingProperty.USE_UNIQUE_MATCH_VALIDATION.DisplayName",
                new DefaultCatalogMigration("고유 매칭 요구", "Require unique match")
            },
            {
                "PropertyGrid.Type.EdgeBasedMatchingProperty.USE_UNIQUE_MATCH_VALIDATION.Description",
                new DefaultCatalogMigration("공간적으로 분리된 후보가 정확히 하나일 때만 통과합니다. 내부 후보 Top-K를 유지하며 점수 여유 기준을 통과하지 못하면 결과 없이 Ambiguous로 종료합니다.", "Require exactly one spatially distinct candidate. This opt-in mode keeps internal Top-K candidates and returns Ambiguous with no match when the score-margin gate fails.")
            },
            {
                "PropertyGrid.Type.EdgeBasedMatchingProperty.UNIQUE_MATCH_MIN_SCORE_MARGIN.DisplayName",
                new DefaultCatalogMigration("최소 고유 점수 여유", "Min unique margin")
            },
            {
                "PropertyGrid.Type.EdgeBasedMatchingProperty.UNIQUE_MATCH_MIN_SCORE_MARGIN.Description",
                new DefaultCatalogMigration("선택 후보와 가장 강한 공간 분리 후보 사이에 요구하는 정규화 0..1 점수 차이입니다. 고유 매칭 요구를 켰을 때만 사용합니다.", "Minimum normalized 0..1 score difference between the selected candidate and the strongest spatially distinct candidate. Used only when Require unique match is enabled.")
            },
            {
                "VisionTool.Verification.CheckResultThenAddPipeline",
                new DefaultCatalogMigration("결과 확인 후 파이프라인 추가", "Check the result, then add to pipeline")
            },
            {
                "VisionTool.Verification.ResultGuidanceFormat",
                new DefaultCatalogMigration("{0} / 합격 기준: {1} / {2} / 다음: {3}", "{0} / Criteria: {1} / {2} / Next: {3}")
            },
            {
                "VisionTool.AreaReview.BlobSuccessHint",
                new DefaultCatalogMigration("블랍 면적/이진화/ROI 기준을 통과했습니다. 영역 개수와 최대 면적을 확인하세요.", "Blob area/threshold/ROI criteria passed; check region count and largest area.")
            },
            {
                "VisionTool.AreaReview.BlobFailureCause",
                new DefaultCatalogMigration("원인 후보: 이진화 범위, ROI, 면적 제한, 마스킹, 모폴로지 크기를 확인하세요.", "Cause candidates: threshold range, ROI, area limits, masking, or morphology size.")
            },
            {
                "VisionTool.Verification.PreviewNotRunCurrentParameters",
                new DefaultCatalogMigration("미리보기 전 / 현재 파라미터 확인은 미리보기 실행", "Preview not run / Run Preview to verify current parameters.")
            },
            {
                "VisionTool.Verification.PreviewNotRunCurrentRoute",
                new DefaultCatalogMigration("미리보기 전 / 현재 입력과 출력 레이어 확인은 미리보기 실행", "Preview not run / Run Preview to verify the current input and output layer.")
            },
            {
                "VisionTool.Review.Label.Tact",
                new DefaultCatalogMigration("처리", "Tact")
            },
            {
                "VisionTool.MatchingGuide.EdgeNotReadyState",
                new DefaultCatalogMigration("상태: 템플릿 필요 / 패턴 경로 등록 필요", "State: template required / register a pattern path")
            },
            {
                "VisionTool.MatchingGuide.CriteriaFormat",
                new DefaultCatalogMigration("합격 기준: {0}", "Pass criteria: {0}")
            },
            {
                "VisionTool.MatchingReview.FeatureNoCandidateCause",
                new DefaultCatalogMigration("원인 후보: 특징 텍스처, 템플릿 ROI, Ratio, RANSAC 허용 오차, 이미지 블러를 확인하세요.", "Cause candidates: feature texture, template ROI, Ratio, RANSAC tolerance, or image blur.")
            },
            {
                "VisionTool.MatchingReview.PyramidReviewHint",
                new DefaultCatalogMigration("피라미드 제안은 속도 옵션입니다. 최종 박스는 원본 이미지에서 확인하세요.", "Pyramid proposal is a speed aid; verify final boxes on the original image.")
            },
            {
                "PipelineReview.Guide.NotRunAfterFailureDecision",
                new DefaultCatalogMigration("앞선 실패 이후 미실행", "Not run after an earlier failure")
            },
            {
                "PipelineReview.Guide.InputPendingNext",
                new DefaultCatalogMigration("리뷰 실행으로 이전 Step 입력 생성", "Run Review to create this input from the earlier step")
            },
            {
                "PipelineReview.Guide.InputPendingDetail",
                new DefaultCatalogMigration("이 입력은 이전 활성 Step이 리뷰 실행 중 생성합니다.", "An earlier enabled step will create this input when Review runs.")
            },
            {
                "PipelineReview.Guide.ChecklistText",
                new DefaultCatalogMigration("검증 순서: Good 먼저 실행 -> 같은 PairGroup의 Bad를 같은 Pipeline으로 실행 -> 출력 이미지, 오버레이, 지표, 로그를 함께 비교합니다.", "Review habit: run Good first -> run Bad in the same PairGroup with the same pipeline -> compare output image, overlay, metrics, and log.")
            },
            {
                "Arithmetic.CopyAByOffset",
                new DefaultCatalogMigration("A를 오프셋으로 복사", "Copy A by offset")
            },
            {
                "Arithmetic.Gray",
                new DefaultCatalogMigration("그레이", "Gray")
            },
            {
                "Arithmetic.Type",
                new DefaultCatalogMigration("산술 연산 타입", "Arithmetic Type")
            },
            {
                "PropertyGrid.DisplayName.High_threshold",
                new DefaultCatalogMigration("High 기준값", "High threshold")
            },
            {
                "PropertyGrid.DisplayName.Low_threshold",
                new DefaultCatalogMigration("Low 기준값", "Low threshold")
            },
            {
                "VisionTest.OutputLayerWriteTargetTooltip",
                new DefaultCatalogMigration("미리보기/실행 결과를 쓸 레이어입니다. 기존 레이어를 선택하면 해당 레이어를 덮어쓰고, 새 이름을 입력하거나 + 버튼을 누르면 새 출력 레이어를 사용합니다.", "Preview/Run writes results to this layer. Select an existing layer to overwrite it, or type a new name / press + to use a new output layer.")
            },
            {
                "VisionTest.Error.ToolReturnedNoResult",
                new DefaultCatalogMigration("Vision Tool이 결과 객체를 반환하지 않았습니다.", "Vision tool returned no result.")
            },
            {
                "ToolView.NImageVerification",
                new DefaultCatalogMigration("N장 검증", "N-image verification")
            },
            {
                "Shell.WorkspaceLoadImage",
                new DefaultCatalogMigration("이미지 로드...", "Load Image...")
            },
            {
                "Shell.WorkspaceLoadImageStatusFormat",
                new DefaultCatalogMigration("Main 이미지 로드됨: {0}", "Main image loaded: {0}")
            },
            {
                "ToolView.LoadImage",
                new DefaultCatalogMigration("이미지 로드...", "Load Image...")
            },
            {
                "SimplePreprocess.ClipLimit",
                new DefaultCatalogMigration("Clip 제한", "Clip limit")
            },
            {
                "SimplePreprocess.MeanType",
                new DefaultCatalogMigration("평균 타입", "Mean type")
            },
            {
                "VisionTool.SimplePreprocess.MeanFailReasonFormat",
                new DefaultCatalogMigration("평균 결과가 없거나 설정 범위 {0}을 통과하지 못했습니다. 원인 후보: ROI, 밝기 변화, 범위 기준.", "Mean result is missing or outside the configured range {0}. Cause candidates: ROI, brightness drift, or range limits.")
            },
            {
                "VisionTool.SimplePreprocess.MeanPassNext",
                new DefaultCatalogMigration("Good/Bad 샘플에서 값을 비교한 뒤 파이프라인에 추가하세요", "Compare the value on Good/Bad samples, then add to pipeline")
            },
            {
                "VisionTool.SimplePreprocess.HsvNext",
                new DefaultCatalogMigration("배경까지 많이 남으면 H/S/V 범위를 좁히고 Good/Bad 샘플에서 마스크를 비교하세요", "If background remains, narrow H/S/V ranges and compare the mask on Good/Bad samples")
            },
            {
                "VisionMenu.Morphology",
                new DefaultCatalogMigration("모폴로지", "Morphology")
            },
            {
                "VisionMenu.Contour",
                new DefaultCatalogMigration("컨투어", "Contour")
            },
            {
                "Log.Tooltip.Clear",
                new DefaultCatalogMigration("현재 로그 목록을 지웁니다.", "Clear the current log list.")
            },
            {
                "PropertyGrid.Category.Contour",
                new DefaultCatalogMigration("컨투어", "Contour")
            },
            {
                "PropertyGrid.Category.Fit_Line",
                new DefaultCatalogMigration("피팅 라인", "Fit Line")
            },
            {
                "PropertyGrid.Property.MaxElapsedMilliseconds.DisplayName",
                new DefaultCatalogMigration("최대 시간(ms)", "Max Elapsed (ms)")
            },
            {
                "PropertyGrid.Property.BorderType.DisplayName",
                new DefaultCatalogMigration("외곽 처리", "Border type")
            },
            {
                "PropertyGrid.Property.CANNY_HIGH.Description",
                new DefaultCatalogMigration("Canny 전처리의 High 임계값입니다.", "High threshold for Canny preprocessing.")
            },
            {
                "PropertyGrid.Property.CANNY_LOW.DisplayName",
                new DefaultCatalogMigration("Canny Low", "Canny low")
            },
            {
                "PropertyGrid.Property.CANNY_LOW.Description",
                new DefaultCatalogMigration("Canny 전처리의 Low 임계값입니다.", "Low threshold for Canny preprocessing.")
            },
            {
                "Shell.ToolReadiness.InputBMissingBadge",
                new DefaultCatalogMigration("B 입력 필요", "B needed")
            },
            {
                "Shell.ToolReadiness.InputBMissingDescription",
                new DefaultCatalogMigration("이 산술 연산 설정에는 Input B로 사용할 다른 이미지 레이어가 필요합니다. 해당 레이어를 로드하거나 만든 뒤 Preview를 직접 실행하세요.", "This Arithmetic setting needs another image layer for Input B. Load or create that layer, then run Preview explicitly.")
            },
            {
                "VisionTool.ParameterGuide.Matching.Magnification.Check",
                new DefaultCatalogMigration("같은 대표 OK/NG에서 ResultCount, ScoreMax, 박스·중심 위치와 Tact를 1 기준값과 비교하고 작은 특징이 유지되는지 확대해 확인하세요.", "On the same representative OK/NG samples, compare ResultCount, ScoreMax, box/center position, and Tact against the value-1 baseline, and zoom in to verify small features remain.")
            },
            {
                "VisionTool.ParameterGuide.Matching.PyramidPositionMinScore.Check",
                new DefaultCatalogMigration("최종 ScoreMax와 혼동하지 말고 proposal 사용/fallback 여부, 최종 물리 위치, ResultCount와 Tact를 함께 비교하세요.", "Do not confuse it with final ScoreMax; compare proposal use/fallback, final physical location, ResultCount, and Tact together.")
            },
            {
                "Workbench.Command.RunToStep",
                new DefaultCatalogMigration("이 단계까지", "Run to here")
            },
            {
                "Workbench.Action.RunPrevious",
                new DefaultCatalogMigration("실행 결과가 이전 상태입니다.", "The run result is previous.")
            },
            {
                "Workbench.Pane.NotMade",
                new DefaultCatalogMigration("‘{0}’ 생성 전", "‘{0}’ has not been produced.")
            },
            {
                "Workbench.Failure.Detail.01BlobNoResult",
                new DefaultCatalogMigration("조건에 맞는 Blob이 없습니다. Area {0}~{1}, ROI {2}", "Blob found no result. Area={0}..{1}, ROI={2}")
            },
            {
                "Workbench.Failure.Detail.05LineNoEdge",
                new DefaultCatalogMigration("에지를 찾지 못했습니다(#{0}). 방향 {1}, 극성 {2}, Contrast {3}, ROI {4}", "LineGauge found no stable edge in result #{0}. Direction={1}, Polarity={2}, Contrast={3}, ROI={4}")
            },
            {
                "Workbench.Validate.OutputInvalid",
                new DefaultCatalogMigration("출력 이름이 없거나 원본(Main)입니다.", "The output name is empty or Main.")
            },
            {
                "Workbench.Metric.MaskPixelCount",
                new DefaultCatalogMigration("마스크 픽셀", "Mask pixels")
            },
            {
                "Workbench.Validate.Detail.13SourceTriangle",
                new DefaultCatalogMigration("원본 삼각형 면적 {0} · 기준 {1} 미달", "source point triangle area {0} is below MinimumSourceTriangleArea {1}.")
            },
            {
                "Workbench.Validate.Detail.15InstanceLimits",
                new DefaultCatalogMigration("MIN_INSTANCES ≤ MAX_INSTANCES ≤ 64이어야 합니다.", "instance limits must satisfy MIN_INSTANCES <= MAX_INSTANCES <= 64.")
            },
            {
                "Workbench.Validate.Detail.16PassCount",
                new DefaultCatalogMigration("MIN_PASS_COUNT는 MAX_INSTANCES 이하여야 합니다.", "MIN_PASS_COUNT cannot exceed MAX_INSTANCES.")
            },
            {
                "Workbench.Validate.Detail.42UniqueRoi",
                new DefaultCatalogMigration("{0}에는 USE_MULTI_ROI=false여야 합니다.", "{0} requires USE_MULTI_ROI=false.")
            },
            {
                "Workbench.Validate.Detail.47ReferenceSize",
                new DefaultCatalogMigration("{0}와 {1}를 모두 지정하거나, 평행 이동 v1에서는 둘 다 비워야 합니다.", "set both {0} and {1}, or leave both unset for translation-only v1.")
            },
            {
                "Workbench.Validate.Detail.49FrameEarlier",
                new DefaultCatalogMigration("좌표 기준 ‘{0}’를 만드는 앞의 사용 단계가 없습니다.", "fixture frame '{0}' must be published by an earlier enabled fixture producer.")
            },
            {
                "Workbench.Tool.LineEditingFormat",
                new DefaultCatalogMigration("편집: Line {0}", "Editing: Line {0}")
            },
            {
                "Workbench.Results.ObjectsFormat",
                new DefaultCatalogMigration("객체 목록 · 검출 {0} · 제외 {1}", "Objects · detected {0} · rejected {1}")
            },
            {
                "Workbench.Results.Time",
                new DefaultCatalogMigration("시간", "Time")
            },
            {
                "Workbench.Results.No",
                new DefaultCatalogMigration("No", "No")
            },
            {
                "Workbench.Batch.Times",
                new DefaultCatalogMigration("처리 시간 평균 {0} · p95 {1} · 최대 {2}", "Processing time average {0} · p95 {1} · Maximum {2}")
            },
            {
                "Workbench.ValidationSet.ImageChanged",
                new DefaultCatalogMigration("이미지 파일이 저장된 내용과 다릅니다: {0}", "The image file differs from its saved content: {0}")
            },
            {
                "Workbench.History.N",
                new DefaultCatalogMigration("N", "N")
            },
            {
                "Workbench.History.Average",
                new DefaultCatalogMigration("평균", "Average")
            },
            {
                "Workbench.History.P95",
                new DefaultCatalogMigration("p95", "p95")
            },
            {
                "Workbench.Llm.ImageBoundary",
                new DefaultCatalogMigration("이미지 픽셀은 포함하지 않습니다. 밝기 통계는 현재 제공되지 않습니다.", "No image pixels are included. Brightness statistics are not currently available.")
            },
            {
                "Workbench.Llm.CompareBoundary",
                new DefaultCatalogMigration("현재 저장된 파이프라인과 비교합니다. 저장하지 않은 편집 내용은 비교에 포함되지 않습니다.", "Compared with the current saved pipeline. Unsaved edits are not included in this comparison.")
            },
            {
                "Workbench.Llm.PendingPromptBoundary",
                new DefaultCatalogMigration("반영 대기 중인 편집값은 요청문에서 제외됩니다.", "The request excludes pending edits.")
            },
            {
                "Learn.Binary.Morphology.IntroBody1",
                new DefaultCatalogMigration("Threshold 후에는 작은 흰 점, 끊어진 선, 구멍이 남을 수 있습니다. 모폴로지는 3x3 같은 커널을 움직이며 흰 영역을 줄이거나 키워 Blob과 Contour가 더 안정적으로 보게 만듭니다.", "After Threshold, small white dots, broken lines and holes can remain. Morphology slides a kernel such as 3x3 across the image to shrink or grow white regions, so Blob and Contour see them more reliably.")
            },
            {
                "Learn.Binary.Morphology.LocationTitle",
                new DefaultCatalogMigration("찾을 위치: Input/Output Layer, Operation, Kernel Width/Height, Shape", "Where to look: Input/Output Layer, Operation, Kernel Width/Height, Shape")
            },
            {
                "Learn.Binary.Blob.PracticeSteps",
                new DefaultCatalogMigration("상단 실습 샘플 버튼으로 두 장을 연 뒤 Blob Tool에서 MIN_AREA와 MAX_AREA를 확인하고, Preview 또는 Pipeline Review를 직접 실행해 후보 box와 최종 개수를 비교합니다.", "Open both images with the sample buttons at the top. In the Blob Tool, check MIN_AREA and MAX_AREA, then run Preview or Pipeline Review yourself and compare the candidate boxes and the final count.")
            },
            {
                "Learn.Binary.Blob.DecisionCheck",
                new DefaultCatalogMigration("먼저 볼 것: polarity, ROI, MIN_AREA/MAX_AREA. ResultCount만 보지 말고 AreaMin/AreaMax와 box metric을 같이 확인합니다.", "Check first: polarity, ROI, MIN_AREA/MAX_AREA. Do not look at ResultCount alone; check AreaMin/AreaMax and the box metrics too.")
            },
            {
                "Learn.Binary.Contour.IntroTitle",
                new DefaultCatalogMigration("Contour는 통과한 영역의 경계선을 따라갑니다", "Contour follows the boundary of the regions that passed")
            },
            {
                "Learn.Binary.Contour.DecisionUse",
                new DefaultCatalogMigration("쓸 때: 통과한 후보의 경계, 중심, 폭/높이, shape 개수, DrawMode 표시를 확인할 때.", "Use it to check the boundary, center, width/height, shape count and DrawMode display of the accepted candidates.")
            },
            {
                "Workbench.Failure.Detail.12MissingDetection",
                new DefaultCatalogMigration("앞 단계 ‘{0}’에서 검출된 것이 없어 이 단계를 계산할 수 없습니다.", "No detection from earlier step '{0}'. This step needs that result.")
            },
            {
                "Workbench.Failure.Detail.15LineIntersectionNoCross",
                new DefaultCatalogMigration("두 Line의 맞춤선이 평행하거나 없어 교점을 구하지 못했습니다. 두 Line의 ROI와 방향을 확인하세요.", "LineIntersection found no intersection point; the fitted lines are parallel or missing.")
            },
            {
                "Workbench.Failure.Detail.18CircleGaugeTooFewEdges",
                new DefaultCatalogMigration("원을 맞출 에지 점을 {0}개만 찾았습니다({1}). 원을 맞추려면 3개 이상 필요합니다. ROI, 극성, Contrast를 확인하세요.", "CircleGauge found {0} edge points ({1}); at least 3 are needed to fit a circle.")
            },
            {
                "Workbench.Failure.Detail.25MatchingMagnificationTooSmall",
                new DefaultCatalogMigration("패턴 매칭 배율 {0}이 최솟값 {1}보다 작아 실행하지 않았습니다. 배율은 작업 이미지를 나누는 값이라 1보다 작으면 이미지가 커지고 메모리를 크게 씁니다.", "Matching magnification {0} is below the minimum {1}; native allocation was skipped.")
            },
            {
                "PropertyGrid.Property.CaliperParallel.DisplayName",
                new DefaultCatalogMigration("평행 오차 (°)", "Parallel limit (°)")
            },
            {
                "PropertyGrid.Property.CaliperSupport.DisplayName",
                new DefaultCatalogMigration("지지 거리 (px)", "Support limit (px)")
            },
            {
                "PropertyGrid.Property.CaliperEquivalent.DisplayName",
                new DefaultCatalogMigration("동일 교점 (px)", "Merge radius (px)")
            },
            {
                "PropertyGrid.HsvRange.WrapHelp",
                new DefaultCatalogMigration("색상(H)은 최소가 최대보다 크면 0을 지나 이어집니다.", "Hue wraps through 0 when Min is greater than Max.")
            },
            {
                "VisionTool.AutoMPoint.CandidateList",
                new DefaultCatalogMigration("Auto MPoint 제안 후보 목록", "Auto MPoint suggestion list")
            },
            {
                "VisionTest.Error.ResultImageEmpty",
                new DefaultCatalogMigration("Vision Tool 결과 이미지가 비어 있습니다.", "Vision tool result image is empty.")
            },
            {
                "Workbench.Images.NestedIgnored",
                new DefaultCatalogMigration("하위 폴더 이미지 {0}장은 목록에 넣지 않았습니다.", "{0} images in subfolders were excluded.")
            },
            {
                "Workbench.Results.Summary",
                new DefaultCatalogMigration("판정 값 / 요약", "Value / summary")
            },
            {
                "Learn.Binary.Common.RelatedToolView",
                new DefaultCatalogMigration("관련 Tool View", "Related Tool View")
            },
            {
                "Workbench.Validate.Detail.22LineSource",
                new DefaultCatalogMigration("LineFixture의 입력 단계 ‘{0}’는 Line 또는 LineGauge여야 합니다.", "LineFixture source '{0}' must use Line or LineGauge.")
            },
            {
                "PropertyGrid.Type.LineFixtureProperty.SourceA.Description",
                new DefaultCatalogMigration("앞선 Line 단계에서 통과한 Segment입니다. Datum A가 Fixture의 X축을 정합니다.", "Segment from an earlier accepted Line Step. Datum A defines the fixture X axis.")
            },
            {
                "PropertyGrid.Type.LineFixtureProperty.SourceB.Description",
                new DefaultCatalogMigration("앞선 Line 단계에서 통과한 Segment 중 Datum A와 다른 Segment입니다.", "Segment from an earlier accepted Line Step, different from Datum A.")
            },
            {
                "PipelineReview.MatcherDiagnostics.SearchCaption",
                new DefaultCatalogMigration("검색 / 후보", "Search / candidates")
            },
            {
                "PipelineReview.MatcherDiagnostics.Label.Alternative",
                new DefaultCatalogMigration("대안", "Alternative")
            },
            {
                "PipelineReview.MatcherDiagnostics.Label.Score",
                new DefaultCatalogMigration("점수", "Score")
            },
            {
                "PipelineReview.MatcherDiagnostics.Label.Bestobservedbelowgate",
                new DefaultCatalogMigration("관측 최상위(기준 미달)", "Best observed (below gate)")
            },
            {
                "PipelineReview.MatcherDiagnostics.Label.Rejectedprimaryhypothesis",
                new DefaultCatalogMigration("제외된 주 후보", "Rejected primary hypothesis")
            },
            {
                "PipelineReview.MatcherDiagnostics.SummaryFormat",
                new DefaultCatalogMigration("{0} | 모델 {1}x{2}, {3}점 | {4} {5} | 대안 {6}", "{0} | model {1}x{2}, {3} points | {4} {5} | alternative {6}")
            },
            {
                "PipelineReview.MatcherDiagnostics.PoseFormat",
                new DefaultCatalogMigration("중심 ({0:0.##}, {1:0.##}) / 각도 {2:0.###}° / 배율 {3:0.###}", "center ({0:0.##}, {1:0.##}) / angle {2:0.###}° / scale {3:0.###}")
            },
            {
                "PipelineReview.MatcherDiagnostics.Match.ReportedScore",
                new DefaultCatalogMigration("보고 점수 (%)", "Reported score (%)")
            }
        };
        private static bool loaded;

        public static event EventHandler LanguageChanged;

        public static OpenVisionLanguage CurrentLanguage { get; private set; } = OpenVisionLanguage.Korean;

        public static string CatalogPath => Path.Combine(GetConfigDirectory(), CatalogFileName);

        public static void ConfigureDataDirectory(string configDirectory)
        {
            if (string.IsNullOrWhiteSpace(configDirectory))
            {
                throw new ArgumentException(
                    "Localization config directory is required.",
                    nameof(configDirectory));
            }

            string resolved = Path.GetFullPath(configDirectory);
            lock (SyncRoot)
            {
                if (loaded
                    && !string.Equals(
                        configuredConfigDirectory,
                        resolved,
                        StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        "Localization data directory cannot change after loading.");
                }

                configuredConfigDirectory = resolved;
            }
        }

        public static void Load()
        {
            EnsureCatalogFile();
            LoadCatalog();
            LoadLanguage();
        }

        public static void ReloadCatalog(bool notify = true)
        {
            EnsureCatalogFile();
            LoadCatalog();
            if (notify)
            {
                LanguageChanged?.Invoke(null, EventArgs.Empty);
            }
        }

        public static void SetLanguage(OpenVisionLanguage language, bool save = true)
        {
            if (CurrentLanguage == language)
            {
                return;
            }

            CurrentLanguage = language;
            if (save)
            {
                SaveLanguage(language);
            }

            LanguageChanged?.Invoke(null, EventArgs.Empty);
        }

        public static string T(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return string.Empty;
            }

            EnsureLoaded();
            lock (SyncRoot)
            {
                if (!Entries.TryGetValue(key, out OpenVisionLocalizationEntry entry))
                {
                    return key;
                }

                string text = CurrentLanguage == OpenVisionLanguage.English ? entry.English : entry.Korean;
                if (!string.IsNullOrWhiteSpace(text))
                {
                    return text;
                }

                string fallback = CurrentLanguage == OpenVisionLanguage.English ? entry.Korean : entry.English;
                return string.IsNullOrWhiteSpace(fallback) ? key : fallback;
            }
        }

        // 두 언어의 문구를 함께 돌려줍니다. 저장된 값이 어느 언어로 기록됐는지 비교할 때 씁니다(예: 단계의 기본 이름).
        public static bool TryGetEntry(string key, out string korean, out string english)
        {
            korean = string.Empty;
            english = string.Empty;
            if (string.IsNullOrWhiteSpace(key))
            {
                return false;
            }

            EnsureLoaded();
            lock (SyncRoot)
            {
                if (!Entries.TryGetValue(key, out OpenVisionLocalizationEntry entry))
                {
                    return false;
                }

                korean = entry.Korean ?? string.Empty;
                english = entry.English ?? string.Empty;
                return true;
            }
        }

        public static bool TryT(string key, out string text)
        {
            text = string.Empty;
            if (string.IsNullOrWhiteSpace(key))
            {
                return false;
            }

            EnsureLoaded();
            lock (SyncRoot)
            {
                if (!Entries.TryGetValue(key, out OpenVisionLocalizationEntry entry))
                {
                    return false;
                }

                text = CurrentLanguage == OpenVisionLanguage.English ? entry.English : entry.Korean;
                if (!string.IsNullOrWhiteSpace(text))
                {
                    return true;
                }

                text = CurrentLanguage == OpenVisionLanguage.English ? entry.Korean : entry.English;
                return !string.IsNullOrWhiteSpace(text);
            }
        }

        public static IReadOnlyList<OpenVisionLocalizationEntry> GetEntries()
        {
            EnsureLoaded();
            lock (SyncRoot)
            {
                return Entries.Values
                    .OrderBy(entry => entry.Key, StringComparer.OrdinalIgnoreCase)
                    .Select(entry => new OpenVisionLocalizationEntry
                    {
                        Key = entry.Key,
                        Korean = entry.Korean,
                        English = entry.English
                    })
                    .ToList();
            }
        }

        public static IReadOnlyList<OpenVisionLocalizationEntry> GetDefaultEntries(string keyPrefix)
        {
            return ParseCatalogText(ReadEmbeddedCatalog()).Values
                .Where(entry => entry.Key.StartsWith(keyPrefix, StringComparison.Ordinal))
                .OrderBy(entry => entry.Key, StringComparer.Ordinal)
                .ToList();
        }

        public static void SaveEntries(IEnumerable<OpenVisionLocalizationEntry> entries)
        {
            if (entries == null)
            {
                throw new ArgumentNullException(nameof(entries));
            }

            List<OpenVisionLocalizationEntry> normalized = entries
                .Where(entry => !string.IsNullOrWhiteSpace(entry?.Key))
                .Select(entry => new OpenVisionLocalizationEntry
                {
                    Key = entry.Key.Trim(),
                    Korean = entry.Korean ?? string.Empty,
                    English = entry.English ?? string.Empty
                })
                .GroupBy(entry => entry.Key, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.Last())
                .OrderBy(entry => entry.Key, StringComparer.OrdinalIgnoreCase)
                .ToList();

            Directory.CreateDirectory(GetConfigDirectory());
            File.WriteAllText(CatalogPath, BuildCatalogText(normalized), Encoding.UTF8);
            LoadCatalog();
            LanguageChanged?.Invoke(null, EventArgs.Empty);
        }

        public static IReadOnlyList<OpenVisionLanguageOption> GetLanguageOptions()
        {
            return new[]
            {
                new OpenVisionLanguageOption(OpenVisionLanguage.Korean, "\uD55C\uAD6D\uC5B4"),
                new OpenVisionLanguageOption(OpenVisionLanguage.English, "English")
            };
        }

        private static void EnsureCatalogFile()
        {
            string path = CatalogPath;
            Directory.CreateDirectory(GetConfigDirectory());
            string defaultCatalog = ReadEmbeddedCatalog();
            if (!File.Exists(path))
            {
                File.WriteAllText(path, defaultCatalog, Encoding.UTF8);
                return;
            }

            Dictionary<string, OpenVisionLocalizationEntry> currentEntries = ParseCatalogText(File.ReadAllText(path, Encoding.UTF8));
            Dictionary<string, OpenVisionLocalizationEntry> defaultEntries = ParseCatalogText(defaultCatalog);
            bool changed = false;

            foreach (KeyValuePair<string, OpenVisionLocalizationEntry> pair in defaultEntries)
            {
                if (currentEntries.TryGetValue(pair.Key, out OpenVisionLocalizationEntry currentEntry))
                {
                    if (TryMigrateDefaultCatalogValue(pair.Key, currentEntry, pair.Value))
                    {
                        changed = true;
                    }

                    continue;
                }

                currentEntries[pair.Key] = pair.Value;
                changed = true;
            }

            if (changed)
            {
                File.WriteAllText(path, BuildCatalogText(currentEntries.Values.OrderBy(entry => entry.Key, StringComparer.OrdinalIgnoreCase)), Encoding.UTF8);
            }
        }

        private static bool TryMigrateDefaultCatalogValue(string key, OpenVisionLocalizationEntry currentEntry, OpenVisionLocalizationEntry defaultEntry)
        {
            if (currentEntry == null || defaultEntry == null)
            {
                return false;
            }

            if (!DefaultCatalogMigrations.TryGetValue(key, out DefaultCatalogMigration migration))
            {
                return false;
            }

            if (!migration.IsDefaultPair(currentEntry.Korean, currentEntry.English))
            {
                return false;
            }

            currentEntry.Korean = defaultEntry.Korean;
            currentEntry.English = defaultEntry.English;
            return true;
        }

        private static void LoadCatalog()
        {
            Dictionary<string, OpenVisionLocalizationEntry> loaded = File.Exists(CatalogPath)
                ? ParseCatalogText(File.ReadAllText(CatalogPath, Encoding.UTF8))
                : ParseCatalogText(ReadEmbeddedCatalog());

            lock (SyncRoot)
            {
                Entries.Clear();
                foreach (KeyValuePair<string, OpenVisionLocalizationEntry> pair in loaded)
                {
                    Entries[pair.Key] = pair.Value;
                }

                OpenVisionLanguageService.loaded = true;
            }
        }

        private static void EnsureLoaded()
        {
            if (loaded)
            {
                return;
            }

            Load();
        }

        private static string ReadEmbeddedCatalog()
        {
            Assembly assembly = typeof(OpenVisionLanguageService).Assembly;
            string resourceName = assembly.GetManifestResourceNames()
                .FirstOrDefault(name => name.EndsWith("LocalizationCatalog.tsv", StringComparison.OrdinalIgnoreCase));
            if (resourceName == null)
            {
                return "Key\tKorean\tEnglish\r\n";
            }

            using Stream stream = assembly.GetManifestResourceStream(resourceName);
            using StreamReader reader = new StreamReader(stream, Encoding.UTF8);
            return reader.ReadToEnd();
        }

        private static Dictionary<string, OpenVisionLocalizationEntry> ParseCatalogText(string catalogText)
        {
            Dictionary<string, OpenVisionLocalizationEntry> loaded = new Dictionary<string, OpenVisionLocalizationEntry>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(catalogText))
            {
                return loaded;
            }

            string[] lines = catalogText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            foreach (string line in lines.Skip(1))
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                string[] parts = line.Split('\t');
                if (parts.Length < 1 || string.IsNullOrWhiteSpace(parts[0]))
                {
                    continue;
                }

                string key = Unescape(parts[0]).Trim();
                loaded[key] = new OpenVisionLocalizationEntry
                {
                    Key = key,
                    Korean = parts.Length > 1 ? Unescape(parts[1]) : string.Empty,
                    English = parts.Length > 2 ? Unescape(parts[2]) : string.Empty
                };
            }

            return loaded;
        }

        private static string BuildCatalogText(IEnumerable<OpenVisionLocalizationEntry> entries)
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Key\tKorean\tEnglish");
            foreach (OpenVisionLocalizationEntry entry in entries)
            {
                builder
                    .Append(Escape(entry.Key))
                    .Append('\t')
                    .Append(Escape(entry.Korean))
                    .Append('\t')
                    .Append(Escape(entry.English))
                    .AppendLine();
            }

            return builder.ToString();
        }

        private static void LoadLanguage()
        {
            try
            {
                string path = GetLanguagePath();
                if (!File.Exists(path))
                {
                    return;
                }

                if (TryParseLanguage(File.ReadAllText(path).Trim(), out OpenVisionLanguage language))
                {
                    CurrentLanguage = language;
                }
            }
            catch
            {
                CurrentLanguage = OpenVisionLanguage.Korean;
            }
        }

        private static void SaveLanguage(OpenVisionLanguage language)
        {
            try
            {
                Directory.CreateDirectory(GetConfigDirectory());
                File.WriteAllText(GetLanguagePath(), language == OpenVisionLanguage.English ? "en" : "ko", Encoding.UTF8);
            }
            catch
            {
            }
        }

        private static bool TryParseLanguage(string text, out OpenVisionLanguage language)
        {
            language = OpenVisionLanguage.Korean;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            if (text.Equals("ko", StringComparison.OrdinalIgnoreCase)
                || text.Equals("kor", StringComparison.OrdinalIgnoreCase)
                || text.Equals("korean", StringComparison.OrdinalIgnoreCase)
                || text.Equals("한국어", StringComparison.OrdinalIgnoreCase))
            {
                language = OpenVisionLanguage.Korean;
                return true;
            }

            if (text.Equals("en", StringComparison.OrdinalIgnoreCase)
                || text.Equals("eng", StringComparison.OrdinalIgnoreCase)
                || text.Equals("english", StringComparison.OrdinalIgnoreCase))
            {
                language = OpenVisionLanguage.English;
                return true;
            }

            return Enum.TryParse(text, true, out language);
        }

        private static string Escape(string value)
        {
            return (value ?? string.Empty)
                .Replace("\\", "\\\\")
                .Replace("\r\n", "\\n")
                .Replace("\n", "\\n")
                .Replace("\t", " ");
        }

        private static string Unescape(string value)
        {
            return (value ?? string.Empty)
                .Replace("\\n", Environment.NewLine)
                .Replace("\\\\", "\\");
        }

        private static string GetConfigDirectory()
        {
            lock (SyncRoot)
            {
                if (!string.IsNullOrWhiteSpace(configuredConfigDirectory))
                {
                    return configuredConfigDirectory;
                }
            }

            string resolvedDataRoot = Environment.GetEnvironmentVariable(
                "OPENVISIONLAB_DATA_ROOT_RESOLVED");
            if (!string.IsNullOrWhiteSpace(resolvedDataRoot)
                && Path.IsPathRooted(resolvedDataRoot))
            {
                return Path.Combine(
                    Path.GetFullPath(resolvedDataRoot),
                    ConfigDirectoryName);
            }

            return Path.Combine(
                AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                ConfigDirectoryName);
        }

        private static string GetLanguagePath()
        {
            return Path.Combine(GetConfigDirectory(), LanguageFileName);
        }
    }

    public sealed class OpenVisionLanguageOption
    {
        public OpenVisionLanguageOption(OpenVisionLanguage language, string displayName)
        {
            Language = language;
            DisplayName = displayName ?? string.Empty;
        }

        public OpenVisionLanguage Language { get; }

        public string DisplayName { get; }

        public override string ToString()
        {
            return DisplayName;
        }
    }

    internal sealed class DefaultCatalogMigration
    {
        private readonly (string Korean, string English)[] additionalDefaults;

        public DefaultCatalogMigration(string oldKorean, string oldEnglish, params (string Korean, string English)[] additionalDefaults)
        {
            OldKorean = oldKorean ?? string.Empty;
            OldEnglish = oldEnglish ?? string.Empty;
            this.additionalDefaults = additionalDefaults ?? Array.Empty<(string Korean, string English)>();
        }

        public string OldKorean { get; }

        public string OldEnglish { get; }

        public bool IsDefaultPair(string korean, string english) =>
            string.Equals(korean, OldKorean, StringComparison.Ordinal) && string.Equals(english, OldEnglish, StringComparison.Ordinal)
                || additionalDefaults.Any(pair => string.Equals(korean, pair.Korean, StringComparison.Ordinal) && string.Equals(english, pair.English, StringComparison.Ordinal));
    }
}
