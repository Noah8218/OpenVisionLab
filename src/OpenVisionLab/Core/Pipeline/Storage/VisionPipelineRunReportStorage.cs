using OpenVisionLab.Common;
using OpenVisionLab.Core;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Result;
using OpenVisionLab.Vision2D.Tool;
using OpenCvSharp;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace OpenVisionLab
{
    public sealed class VisionPipelineRunReport
    {
        public int SchemaVersion { get; set; }
        public string RecipeName { get; set; } = string.Empty;
        public string PipelineName { get; set; } = string.Empty;
        public string StartedAt { get; set; } = string.Empty;
        public string FinishedAt { get; set; } = string.Empty;
        public double TotalMilliseconds { get; set; }
        public bool Success { get; set; }
        public bool PublishAllOutputs { get; set; }
        public string PipelineSnapshotFile { get; set; } = string.Empty;
        public string SourceImageFile { get; set; } = string.Empty;
        public string SourceImageSha256 { get; set; } = string.Empty;
        public VisionPipelineExecutionProvenance ExecutionProvenance { get; set; }
        public List<VisionPipelineStepRunReport> Steps { get; set; } = new List<VisionPipelineStepRunReport>();
    }

    public sealed class VisionPipelineStepRunReport
    {
        public int Index { get; set; }
        public string Name { get; set; } = string.Empty;
        public string ToolType { get; set; } = string.Empty;
        public bool Enabled { get; set; }
        public bool Skipped { get; set; }
        public bool Executed { get; set; }
        public string ExecutionState { get; set; } = string.Empty;
        public string InputLayer { get; set; } = string.Empty;
        public string OutputLayer { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public bool ToolSuccess { get; set; }
        public bool AcceptanceEvaluated { get; set; }
        public bool AcceptancePassed { get; set; }
        public string AcceptanceMessage { get; set; } = string.Empty;
        public double ElapsedMilliseconds { get; set; }
        public string Message { get; set; } = string.Empty;
        public int ErrorCode { get; set; }
        public string ErrorName { get; set; } = string.Empty;
        public string ResultStatus { get; set; } = string.Empty;
        public string DiagnosticHint { get; set; } = string.Empty;
        public string SuggestedFix { get; set; } = string.Empty;
        public string ResultImageFile { get; set; } = string.Empty;
        public string OverlayImageFile { get; set; } = string.Empty;
        public int ResultImageWidth { get; set; }
        public int ResultImageHeight { get; set; }
        public string ResultImageSize { get; set; } = string.Empty;
        public int OverlayCount { get; set; }
        public int MetricCount { get; set; }
        public int ParameterCount { get; set; }
        public List<VisionPipelineMetricRunReport> Metrics { get; set; } = new List<VisionPipelineMetricRunReport>();
        public List<VisionPipelineParameter> Parameters { get; set; } = new List<VisionPipelineParameter>();
        public List<VisionPipelineObjectRunReport> Objects { get; set; } = new List<VisionPipelineObjectRunReport>();
        public List<VisionPipelineInstanceRunReport> Instances { get; set; } = new List<VisionPipelineInstanceRunReport>();
        public List<VisionPipelineGeometryFeatureResult> GeometryFeatures { get; set; } = new List<VisionPipelineGeometryFeatureResult>();
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public List<VisionPipelineMeasurementItemRunReport> MeasurementItems { get; set; }
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public List<VisionPipelineLineGaugeSubpixelRunReport> LineGaugeSubpixel { get; set; }

        public bool ShouldSerializeMeasurementItems() => MeasurementItems?.Count > 0;
        public bool ShouldSerializeLineGaugeSubpixel() => LineGaugeSubpixel?.Count > 0;
    }

    public sealed class VisionPipelineMeasurementItemRunReport
    {
        public string Id { get; set; }
        public string SourceId { get; set; }
        public string SiteId { get; set; }
        public string State { get; set; }
        public string Metric { get; set; }
        public string Unit { get; set; }
        public double? Value { get; set; }
        public string Reason { get; set; }
    }

    public sealed class VisionPipelineLineGaugeSubpixelRunReport
    {
        public int Index { get; set; }
        public bool HasFit { get; set; }
        public bool ProjectsX { get; set; }
        public int SampleCount { get; set; }
        public int RejectedPointCount { get; set; }
        public List<VisionPipelineLineGaugeSubpixelSampleRunReport> Samples { get; set; } = new List<VisionPipelineLineGaugeSubpixelSampleRunReport>();
    }

    public sealed class VisionPipelineLineGaugeSubpixelSampleRunReport
    {
        public string Status { get; set; } = string.Empty;
        public int SeedX { get; set; }
        public int SeedY { get; set; }
        public double? PositionX { get; set; }
        public double? PositionY { get; set; }
        public double? SignedContrast { get; set; }
    }

    public sealed class VisionPipelineObjectRunReport
    {
        public int Number { get; set; }
        public string CandidateId { get; set; } = string.Empty;
        public int RegionIndex { get; set; }
        public int NativeIndex { get; set; }
        public bool Accepted { get; set; }
        public double Area { get; set; }
        public double CenterX { get; set; }
        public double CenterY { get; set; }
        public int BoundsX { get; set; }
        public int BoundsY { get; set; }
        public int BoundsWidth { get; set; }
        public int BoundsHeight { get; set; }
        public double Angle { get; set; }
        public string RejectReasonCode { get; set; } = string.Empty;
        public string RejectReason { get; set; } = string.Empty;
        public int AppliedMinimumArea { get; set; }
        public int AppliedMaximumArea { get; set; }
        public int AppliedMinimumWidth { get; set; }
        public int AppliedMaximumWidth { get; set; }
        public int AppliedMinimumHeight { get; set; }
        public int AppliedMaximumHeight { get; set; }
        public string GenerationStage { get; set; } = string.Empty;
        public string CoordinateFrame { get; set; } = string.Empty;
    }

    public sealed class VisionPipelineMetricRunReport
    {
        public string Name { get; set; } = string.Empty;
        public double Value { get; set; }
    }

    public sealed class VisionPipelineInstanceRunReport
    {
        public int Number { get; set; }
        public string InstanceId { get; set; } = string.Empty;
        public string SourceStep { get; set; } = string.Empty;
        public bool Accepted { get; set; }
        public double Score { get; set; }
        public double CenterX { get; set; }
        public double CenterY { get; set; }
        public double Angle { get; set; }
        public double Scale { get; set; }
        public double RoiCenterX { get; set; }
        public double RoiCenterY { get; set; }
        public double RoiWidth { get; set; }
        public double RoiHeight { get; set; }
        public double RoiAngle { get; set; }
        public double MeanValue { get; set; }
        public double ValidPixelRatio { get; set; }
        public string RejectReason { get; set; } = string.Empty;
    }

    internal static class VisionPipelineRunReportStorage
    {
        internal const int CurrentSchemaVersion = 1;
        private const string OriginalPipelineSnapshotFile = "pipeline.original.xml";
        private const string EffectivePipelineSnapshotFile = "pipeline.xml";

        public sealed class RunReportInfo
        {
            public string Name { get; set; } = string.Empty;
            public string DirectoryPath { get; set; } = string.Empty;
            public string ReportPath { get; set; } = string.Empty;
            public DateTime StartedAt { get; set; }
            public bool Success { get; set; }

            public override string ToString()
            {
                string status = Success ? "OK" : "NG";
                return $"{StartedAt:yyyy-MM-dd HH:mm:ss.fff} [{status}]";
            }
        }

        public static string Save(
            string recipeName,
            VisionPipeline pipeline,
            VisionPipelineRunResult result,
            DateTime startedAt,
            DateTime finishedAt,
            bool publishAllOutputs,
            string runLabel = null)
        {
            string pipelineName = string.IsNullOrWhiteSpace(pipeline?.Name) ? "Pipeline" : pipeline.Name;
            string runName = CreateUniqueRunName(recipeName, pipelineName, startedAt, runLabel);
            string directory = RecipeWorkspaceService.GetVisionPipelineRunDirectory(recipeName, pipelineName, runName);

            VisionPipeline snapshotPipeline = pipeline ?? new VisionPipeline { Name = pipelineName };
            VisionPipelineExecutionProvenance provenance = VisionPipelineExecutionPlan.CreateIdentityOnly(snapshotPipeline);
            VisionPipelineExecutionProvenance persistedProvenance = SavePipelineSnapshots(
                directory,
                snapshotPipeline,
                snapshotPipeline,
                provenance,
                VisionPipelineExecutionPlan.SerializePipeline(snapshotPipeline),
                VisionPipelineExecutionPlan.SerializePipeline(snapshotPipeline));

            VisionPipelineRunReport report = new VisionPipelineRunReport
            {
                SchemaVersion = CurrentSchemaVersion,
                RecipeName = recipeName ?? string.Empty,
                PipelineName = pipelineName,
                StartedAt = startedAt.ToString("o"),
                FinishedAt = finishedAt.ToString("o"),
                TotalMilliseconds = (finishedAt - startedAt).TotalMilliseconds,
                Success = result?.Success == true,
                PublishAllOutputs = publishAllOutputs,
                PipelineSnapshotFile = persistedProvenance.EffectivePipelineSnapshotFile,
                ExecutionProvenance = persistedProvenance
            };

            List<VisionPipelineStepResult> stepResults = result?.StepResults ?? new List<VisionPipelineStepResult>();
            for (int i = 0; i < stepResults.Count; i++)
            {
                VisionPipelineStepResult stepResult = stepResults[i];
                report.Steps.Add(CreateStepReport(directory, i + 1, stepResult));
            }

            string reportPath = RecipeWorkspaceService.GetContainedStoragePath(
                directory,
                "report.xml",
                "Run report path");
            SerializeHelper.SaveXmlFile(reportPath, report);
            return reportPath;
        }

        public static string Save(
            string recipeName,
            VisionPipeline pipeline,
            VisionRecipeRunResult result,
            DateTime startedAt,
            DateTime finishedAt,
            string runLabel = null,
            Mat sourceImage = null,
            string reportRoot = null,
            FileStream sourceSnapshot = null)
        {
            string pipelineName = string.IsNullOrWhiteSpace(pipeline?.Name) ? "Pipeline" : pipeline.Name;
            string runName = CreateUniqueRunName(recipeName, pipelineName, startedAt, runLabel, reportRoot);
            string directory = reportRoot == null ? RecipeWorkspaceService.GetVisionPipelineRunDirectory(recipeName, pipelineName, runName)
                : RecipeWorkspaceService.GetContainedStoragePath(Path.GetFullPath(reportRoot), runName, "Transient run directory");

            VisionPipeline originalPipeline = pipeline ?? new VisionPipeline { Name = pipelineName };
            VisionPipeline effectivePipeline = result?.EffectivePipeline ?? originalPipeline;
            VisionPipelineExecutionProvenance provenance = result?.ExecutionProvenance
                ?? VisionPipelineExecutionPlan.CreateIdentityOnly(originalPipeline);
            VisionPipelineExecutionProvenance persistedProvenance = SavePipelineSnapshots(
                directory,
                originalPipeline,
                effectivePipeline,
                provenance,
                result?.OriginalPipelineXmlBytes ?? VisionPipelineExecutionPlan.SerializePipeline(originalPipeline),
                result?.EffectivePipelineXmlBytes ?? VisionPipelineExecutionPlan.SerializePipeline(effectivePipeline));
            string sourceImageFile = sourceSnapshot == null
                ? SaveSourceImage(directory, sourceImage)
                : SaveSourceSnapshot(directory, sourceSnapshot);
            string sourceImagePath = string.IsNullOrWhiteSpace(sourceImageFile)
                ? string.Empty
                : RecipeWorkspaceService.GetContainedStoragePath(
                    directory,
                    sourceImageFile,
                    "Run source image path");

            List<VisionRecipeStepRunSummary> summaries = (result?.Steps ?? new List<VisionRecipeStepRunSummary>())
                .Where(step => step != null)
                .ToList();
            VisionRecipeStepRunSummary reviewEvidenceStep = ResolveReviewEvidenceStep(result, summaries);
            bool saveEveryPinArrayGapDrawing = summaries.Count(IsExecutedPinArrayGapStep) > 1;
            VisionPipelineRunReport report = new VisionPipelineRunReport
            {
                SchemaVersion = CurrentSchemaVersion,
                RecipeName = recipeName ?? string.Empty,
                PipelineName = pipelineName,
                StartedAt = startedAt.ToString("o"),
                FinishedAt = finishedAt.ToString("o"),
                TotalMilliseconds = result?.TotalMilliseconds ?? 0D,
                Success = result?.Success == true,
                PublishAllOutputs = false,
                PipelineSnapshotFile = persistedProvenance.EffectivePipelineSnapshotFile,
                SourceImageFile = sourceImageFile,
                SourceImageSha256 = ComputeFileSha256(sourceImagePath),
                ExecutionProvenance = persistedProvenance,
                Steps = summaries
                    .Select(summary => CreateStepReport(
                        directory,
                        summary,
                        ResolvePipelineStep(effectivePipeline, summary),
                        ReferenceEquals(summary, reviewEvidenceStep),
                        ReferenceEquals(summary, reviewEvidenceStep)
                            || (saveEveryPinArrayGapDrawing && IsExecutedPinArrayGapStep(summary)),
                        result?.ResultImage,
                        sourceImage))
                    .ToList()
            };

            string reportPath = RecipeWorkspaceService.GetContainedStoragePath(
                directory,
                "report.xml",
                "Run report path");
            SerializeHelper.SaveXmlFile(reportPath, report);
            return reportPath;
        }

        private static VisionPipelineExecutionProvenance SavePipelineSnapshots(
            string directory,
            VisionPipeline originalPipeline,
            VisionPipeline effectivePipeline,
            VisionPipelineExecutionProvenance provenance,
            byte[] originalPipelineBytes,
            byte[] effectivePipelineBytes)
        {
            byte[] originalBytes = originalPipelineBytes ?? VisionPipelineExecutionPlan.SerializePipeline(originalPipeline);
            byte[] effectiveBytes = effectivePipelineBytes ?? VisionPipelineExecutionPlan.SerializePipeline(effectivePipeline);
            string originalPath = RecipeWorkspaceService.GetContainedStoragePath(
                directory,
                OriginalPipelineSnapshotFile,
                "Original run pipeline snapshot path");
            string effectivePath = RecipeWorkspaceService.GetContainedStoragePath(
                directory,
                EffectivePipelineSnapshotFile,
                "Effective run pipeline snapshot path");
            VisionPipelineExecutionPlan.SaveSnapshot(originalPath, originalBytes);
            VisionPipelineExecutionPlan.SaveSnapshot(effectivePath, effectiveBytes);

            VisionPipelineExecutionProvenance persisted = VisionPipelineExecutionPlan.CopyForStorage(
                provenance ?? VisionPipelineExecutionPlan.CreateIdentityOnly(originalPipeline),
                OriginalPipelineSnapshotFile,
                EffectivePipelineSnapshotFile);
            persisted.OriginalPipelineSha256 = Convert.ToHexString(SHA256.HashData(originalBytes));
            persisted.EffectivePipelineSha256 = Convert.ToHexString(SHA256.HashData(effectiveBytes));
            return persisted;
        }

        private static string CreateUniqueRunName(string recipeName, string pipelineName, DateTime startedAt, string runLabel, string reportRoot = null)
        {
            string baseName = startedAt.ToString("yyyyMMdd_HHmmssfff");
            if (!string.IsNullOrWhiteSpace(runLabel))
            {
                baseName = $"{baseName}_{SanitizeFileName(runLabel)}";
            }

            string rootDirectory = reportRoot ?? RecipeWorkspaceService.GetVisionPipelineRunRootDirectory(recipeName, pipelineName);
            string candidate = baseName;
            int suffix = 2;
            while (Directory.Exists(
                RecipeWorkspaceService.GetContainedStoragePath(
                    rootDirectory,
                    candidate,
                    "Pipeline run directory")))
            {
                candidate = $"{baseName}_{suffix++}";
            }

            return candidate;
        }

        public static List<RunReportInfo> List(string recipeName, string pipelineName)
        {
            string rootDirectory = RecipeWorkspaceService.GetVisionPipelineRunRootDirectory(recipeName, pipelineName);
            if (!Directory.Exists(rootDirectory))
            {
                return new List<RunReportInfo>();
            }

            List<RunReportInfo> reports = new List<RunReportInfo>();
            foreach (string directory in Directory.EnumerateDirectories(rootDirectory))
            {
                string reportPath = RecipeWorkspaceService.GetContainedStoragePath(
                    directory,
                    "report.xml",
                    "Run report path");
                if (!File.Exists(reportPath))
                {
                    continue;
                }

                VisionPipelineRunReport report = Load(reportPath);
                if (report == null)
                {
                    continue;
                }

                DateTime.TryParse(report.StartedAt, out DateTime startedAt);
                reports.Add(new RunReportInfo
                {
                    Name = Path.GetFileName(directory),
                    DirectoryPath = directory,
                    ReportPath = reportPath,
                    StartedAt = startedAt == default ? File.GetCreationTime(directory) : startedAt,
                    Success = report.Success
                });
            }

            return reports
                .OrderByDescending(report => report.StartedAt)
                .ToList();
        }

        public static VisionPipelineRunReport Load(string reportPath)
        {
            return SerializeHelper.TryLoadFromXmlFile(reportPath, out VisionPipelineRunReport report)
                ? report
                : null;
        }

        public static bool IsFileSha256Match(string path, string expectedSha256)
        {
            return !string.IsNullOrWhiteSpace(expectedSha256)
                && string.Equals(
                    ComputeFileSha256(path),
                    expectedSha256.Trim(),
                    StringComparison.OrdinalIgnoreCase);
        }

        private static VisionPipelineStepRunReport CreateStepReport(string directory, int index, VisionPipelineStepResult stepResult)
        {
            VisionPipelineStep step = stepResult?.Step;
            VisionToolResult toolResult = stepResult?.ToolResult;
            VisionPipelineStepResultSummary summary = VisionPipelineResultSummaryService.CreateStepSummary(index, stepResult);
            string imageFile = SaveResultImage(directory, index, step, toolResult?.ResultImage);
            string overlayImageFile = SaveOverlayImage(directory, index, stepResult);

            return new VisionPipelineStepRunReport
            {
                Index = index,
                Name = step?.Name ?? string.Empty,
                ToolType = step?.ToolType ?? string.Empty,
                Enabled = step?.Enabled == true,
                // 앞 단계 NG로 실행하지 않은 단계도 SDK 결과에서는 Skipped라서, 비활성과 구분하는 요약 값을 씁니다.
                Skipped = summary.Skipped,
                Executed = summary.Executed,
                ExecutionState = summary.ExecutionState,
                InputLayer = step?.InputLayer ?? string.Empty,
                OutputLayer = step?.OutputLayer ?? string.Empty,
                Status = summary.Status,
                ToolSuccess = toolResult?.Success == true,
                // 툴 게이트 NG·앞 단계 결과 없음 NG는 판정 조건이 없어도 판정이 내려진 것입니다(VisionRecipeRunner와 같은 규칙).
                AcceptanceEvaluated = summary.Executed && (step?.UseAcceptance == true || summary.IsAcceptanceNg),
                AcceptancePassed = stepResult?.AcceptancePassed == true,
                AcceptanceMessage = stepResult?.AcceptanceMessage ?? string.Empty,
                ElapsedMilliseconds = summary.ElapsedMilliseconds,
                Message = summary.Message,
                ErrorCode = summary.ErrorCode,
                ErrorName = summary.ErrorName,
                ResultStatus = summary.ResultStatus,
                DiagnosticHint = summary.DiagnosticHint,
                SuggestedFix = summary.SuggestedFix,
                ResultImageFile = imageFile,
                OverlayImageFile = overlayImageFile,
                ResultImageWidth = summary.ResultImageWidth,
                ResultImageHeight = summary.ResultImageHeight,
                ResultImageSize = summary.ResultImageSizeText,
                OverlayCount = summary.OverlayCount,
                MetricCount = summary.MetricCount,
                ParameterCount = summary.ParameterCount,
                Metrics = (toolResult?.Metrics ?? new Dictionary<string, double>())
                    .OrderBy(metric => metric.Key, StringComparer.OrdinalIgnoreCase)
                    .Select(metric => new VisionPipelineMetricRunReport
                    {
                        Name = metric.Key,
                        Value = metric.Value
                    })
                    .ToList(),
                Parameters = (step?.Parameters ?? new Dictionary<string, string>())
                    .OrderBy(parameter => parameter.Key, StringComparer.OrdinalIgnoreCase)
                    .Select(parameter => new VisionPipelineParameter(parameter.Key, parameter.Value))
                    .ToList(),
                Objects = CreateObjectReports(summary.ObjectResults),
                Instances = CreateInstanceReports(summary.InstanceResults),
                GeometryFeatures = CreateGeometryReports(summary.GeometryFeatures),
                MeasurementItems = CreateMeasurementItemReports(summary.MeasurementItems),
                LineGaugeSubpixel = CreateLineGaugeSubpixelReports(summary.LineGaugeSubpixelObservations)
            };
        }

        private static VisionPipelineStepRunReport CreateStepReport(
            string directory,
            VisionRecipeStepRunSummary summary,
            VisionPipelineStep pipelineStep,
            bool saveResultImage,
            bool saveOverlayImage,
            Mat resultImage,
            Mat sourceImage)
        {
            string imageFile = saveResultImage
                ? SaveResultImage(directory, summary.Index, pipelineStep, resultImage)
                : string.Empty;
            string overlayImageFile = saveOverlayImage
                ? SaveRecipeOverlayImage(directory, summary, pipelineStep, sourceImage)
                : string.Empty;
            return new VisionPipelineStepRunReport
            {
                Index = summary.Index,
                Name = summary.Name,
                ToolType = summary.ToolType,
                Enabled = summary.Enabled,
                Skipped = summary.Skipped,
                Executed = summary.Executed,
                ExecutionState = summary.ExecutionState,
                InputLayer = summary.InputLayer,
                OutputLayer = summary.OutputLayer,
                Status = summary.Status,
                ToolSuccess = summary.ToolSuccess,
                AcceptanceEvaluated = summary.Executed && (pipelineStep?.UseAcceptance == true || summary.AcceptanceEvaluated),
                AcceptancePassed = summary.AcceptancePassed,
                AcceptanceMessage = summary.AcceptanceMessage,
                ElapsedMilliseconds = summary.ElapsedMilliseconds,
                Message = summary.Message,
                ErrorCode = summary.ErrorCode,
                ErrorName = summary.ErrorName,
                ResultStatus = summary.ResultStatus,
                DiagnosticHint = summary.DiagnosticHint,
                SuggestedFix = summary.SuggestedFix,
                ResultImageFile = imageFile,
                OverlayImageFile = overlayImageFile,
                ResultImageWidth = summary.ResultImageWidth,
                ResultImageHeight = summary.ResultImageHeight,
                ResultImageSize = summary.ResultImageSizeText,
                OverlayCount = summary.OverlayCount,
                MetricCount = summary.MetricCount,
                ParameterCount = summary.ParameterCount,
                Metrics = (summary.Metrics ?? new Dictionary<string, double>())
                    .OrderBy(metric => metric.Key, StringComparer.OrdinalIgnoreCase)
                    .Select(metric => new VisionPipelineMetricRunReport
                    {
                        Name = metric.Key,
                        Value = metric.Value
                    })
                    .ToList(),
                Parameters = (summary.Parameters ?? new Dictionary<string, string>())
                    .OrderBy(parameter => parameter.Key, StringComparer.OrdinalIgnoreCase)
                    .Select(parameter => new VisionPipelineParameter(parameter.Key, parameter.Value))
                    .ToList(),
                Objects = CreateObjectReports(summary.ObjectResults),
                Instances = CreateInstanceReports(summary.InstanceResults),
                GeometryFeatures = CreateGeometryReports(summary.GeometryFeatures),
                MeasurementItems = CreateMeasurementItemReports(summary.MeasurementItems),
                LineGaugeSubpixel = CreateLineGaugeSubpixelReports(summary.LineGaugeSubpixelObservations)
            };
        }

        private static List<VisionPipelineMeasurementItemRunReport> CreateMeasurementItemReports(IReadOnlyList<VisionPipelineMeasurementItem> items)
        {
            if (items.Count == 0) { return null; }

            return items.Select(item => new VisionPipelineMeasurementItemRunReport
            {
                Id = item.Id,
                SourceId = item.SourceId,
                SiteId = item.SiteId,
                State = item.State,
                Metric = item.Metric,
                Unit = item.Unit,
                Value = item.Value,
                Reason = item.Reason
            }).ToList();
        }

        private static List<VisionPipelineLineGaugeSubpixelRunReport> CreateLineGaugeSubpixelReports(IReadOnlyList<LineGaugeObservation> observations)
        {
            if (observations.Count == 0) { return null; }
            return observations.Where(item => item.SubpixelEvidence != null)
                .Select(item => new VisionPipelineLineGaugeSubpixelRunReport
                {
                    Index = item.Index,
                    HasFit = item.SubpixelEvidence.HasFit,
                    ProjectsX = item.SubpixelEvidence.ProjectsX,
                    SampleCount = item.SubpixelEvidence.SampleCount,
                    RejectedPointCount = item.SubpixelEvidence.RejectedPointCount,
                    Samples = item.SubpixelEvidence.Samples.Select(sample => new VisionPipelineLineGaugeSubpixelSampleRunReport
                    {
                        Status = sample.Status.ToString(),
                        SeedX = sample.SourceSeed.X,
                        SeedY = sample.SourceSeed.Y,
                        PositionX = sample.Position?.X,
                        PositionY = sample.Position?.Y,
                        SignedContrast = sample.SignedContrast
                    }).ToList()
                }).ToList();
        }

        private static List<VisionPipelineObjectRunReport> CreateObjectReports(
            IEnumerable<VisionPipelineObjectResult> objects)
        {
            return (objects ?? Enumerable.Empty<VisionPipelineObjectResult>())
                .Select(item => new VisionPipelineObjectRunReport
                {
                    Number = item.Number,
                    CandidateId = item.CandidateId,
                    RegionIndex = item.RegionIndex,
                    NativeIndex = item.NativeIndex,
                    Accepted = item.Accepted,
                    Area = item.Area,
                    CenterX = item.CenterX,
                    CenterY = item.CenterY,
                    BoundsX = item.BoundsX,
                    BoundsY = item.BoundsY,
                    BoundsWidth = item.BoundsWidth,
                    BoundsHeight = item.BoundsHeight,
                    Angle = item.Angle,
                    RejectReasonCode = item.RejectReasonCode,
                    RejectReason = item.RejectReason,
                    AppliedMinimumArea = item.AppliedMinimumArea,
                    AppliedMaximumArea = item.AppliedMaximumArea,
                    AppliedMinimumWidth = item.AppliedMinimumWidth,
                    AppliedMaximumWidth = item.AppliedMaximumWidth,
                    AppliedMinimumHeight = item.AppliedMinimumHeight,
                    AppliedMaximumHeight = item.AppliedMaximumHeight,
                    GenerationStage = item.GenerationStage,
                    CoordinateFrame = item.CoordinateFrame
                })
                .ToList();
        }

        private static List<VisionPipelineGeometryFeatureResult> CreateGeometryReports(
            IEnumerable<VisionPipelineGeometryFeatureResult> features)
        {
            return (features ?? Enumerable.Empty<VisionPipelineGeometryFeatureResult>())
                .Where(item => item != null)
                .Select(item => item.Clone())
                .ToList();
        }

        private static List<VisionPipelineInstanceRunReport> CreateInstanceReports(
            IEnumerable<VisionPipelineInstanceResult> instances)
        {
            return (instances ?? Enumerable.Empty<VisionPipelineInstanceResult>())
                .Where(item => item != null)
                .OrderBy(item => item.Number)
                .Select(item => new VisionPipelineInstanceRunReport
                {
                    Number = item.Number,
                    InstanceId = item.InstanceId,
                    SourceStep = item.SourceStep,
                    Accepted = item.Accepted,
                    Score = item.Score,
                    CenterX = item.CenterX,
                    CenterY = item.CenterY,
                    Angle = item.Angle,
                    Scale = item.Scale,
                    RoiCenterX = item.RoiCenterX,
                    RoiCenterY = item.RoiCenterY,
                    RoiWidth = item.RoiWidth,
                    RoiHeight = item.RoiHeight,
                    RoiAngle = item.RoiAngle,
                    MeanValue = item.MeanValue,
                    ValidPixelRatio = item.ValidPixelRatio,
                    RejectReason = item.RejectReason
                })
                .ToList();
        }

        private static VisionRecipeStepRunSummary ResolveReviewEvidenceStep(
            VisionRecipeRunResult result,
            IReadOnlyList<VisionRecipeStepRunSummary> summaries)
        {
            return result?.FirstFailedStep
                ?? summaries?.LastOrDefault(step => !step.Skipped && (step.Overlays?.Count ?? 0) > 0)
                ?? result?.FinalStepSummary
                ?? summaries?.LastOrDefault(step => !step.Skipped);
        }

        private static bool IsExecutedPinArrayGapStep(VisionRecipeStepRunSummary summary)
        {
            return summary?.Enabled == true
                && !summary.Skipped
                && string.Equals(summary.ToolType, "PinArrayGap", StringComparison.OrdinalIgnoreCase);
        }

        private static VisionPipelineStep ResolvePipelineStep(VisionPipeline pipeline, VisionRecipeStepRunSummary summary)
        {
            if (summary == null || pipeline?.Steps == null)
            {
                return null;
            }

            int index = summary.Index - 1;
            return index >= 0 && index < pipeline.Steps.Count
                ? pipeline.Steps[index]
                : pipeline.Steps.FirstOrDefault(step => string.Equals(step?.Name, summary.Name, StringComparison.OrdinalIgnoreCase));
        }

        private static string SaveRecipeOverlayImage(
            string directory,
            VisionRecipeStepRunSummary summary,
            VisionPipelineStep pipelineStep,
            Mat sourceImage)
        {
            if (sourceImage == null || sourceImage.Empty() || summary == null)
            {
                return string.Empty;
            }

            string fileName = $"{summary.Index:00}_{SanitizeFileName(summary.Name)}_{SanitizeFileName(summary.OutputLayer)}_overlay.png";
            string path = RecipeWorkspaceService.GetContainedStoragePath(
                directory,
                fileName,
                "Run overlay image path");
            try
            {
                Directory.CreateDirectory(directory);
                using (Bitmap bitmap = CreatePngCompatibleBitmap(sourceImage))
                {
                    VisionPipelineRunReportImageRenderer.RenderInPlace(bitmap, summary, pipelineStep);
                    if (!TrySavePng(bitmap, path))
                    {
                        return string.Empty;
                    }
                }
            }
            catch
            {
                return string.Empty;
            }

            return File.Exists(path) ? fileName : string.Empty;
        }

        private static string SaveSourceImage(string directory, Mat image)
        {
            if (image == null || image.Empty())
            {
                return string.Empty;
            }

            const string fileName = "source.png";
            string path = RecipeWorkspaceService.GetContainedStoragePath(
                directory,
                fileName,
                "Run result image path");
            try
            {
                Directory.CreateDirectory(directory);
                using (Bitmap bitmap = CreatePngCompatibleBitmap(image))
                {
                    if (!TrySavePng(bitmap, path))
                    {
                        return string.Empty;
                    }
                }
            }
            catch
            {
                return string.Empty;
            }

            return File.Exists(path) ? fileName : string.Empty;
        }

        private static string SaveSourceSnapshot(string directory, FileStream source)
        {
            // Keep the encoding used by the qualified input, not a re-encoded copy of the Mat.
            string extension = Path.GetExtension(source.Name).ToLowerInvariant();
            if (extension is not (".png" or ".bmp" or ".jpg" or ".jpeg" or ".tif" or ".tiff"))
            {
                extension = ".img";
            }

            string fileName = "source" + extension;
            string path = RecipeWorkspaceService.GetContainedStoragePath(directory, fileName, "Run source image path");
            source.Position = 0;
            using FileStream destination = File.Create(path);
            source.CopyTo(destination);
            return fileName;
        }

        private static string SaveResultImage(string directory, int index, VisionPipelineStep step, Mat image)
        {
            if (image == null || image.Empty())
            {
                return string.Empty;
            }

            string fileName = $"{index:00}_{SanitizeFileName(step?.Name)}_{SanitizeFileName(step?.OutputLayer)}.png";
            string path = RecipeWorkspaceService.GetContainedStoragePath(
                directory,
                fileName,
                "Run overlay image path");
            try
            {
                Directory.CreateDirectory(directory);
                using (Bitmap bitmap = CreatePngCompatibleBitmap(image))
                {
                    if (!TrySavePng(bitmap, path))
                    {
                        return string.Empty;
                    }
                }
            }
            catch
            {
                return string.Empty;
            }

            return fileName;
        }

        private static string SaveOverlayImage(string directory, int index, VisionPipelineStepResult stepResult)
        {
            VisionPipelineStep step = stepResult?.Step;
            Mat image = stepResult?.ToolResult?.ResultImage;
            if (image == null || image.Empty())
            {
                return string.Empty;
            }

            string fileName = $"{index:00}_{SanitizeFileName(step?.Name)}_{SanitizeFileName(step?.OutputLayer)}_overlay.png";
            string path = RecipeWorkspaceService.GetContainedStoragePath(
                directory,
                fileName,
                "Run overlay image path");
            Directory.CreateDirectory(directory);
            using (Bitmap bitmap = CreatePngCompatibleBitmap(image))
            {
                VisionPipelineRunReportImageRenderer.RenderInPlace(bitmap, stepResult, index);
                if (!TrySavePng(bitmap, path))
                {
                    return string.Empty;
                }
            }

            return File.Exists(path) ? fileName : string.Empty;
        }

        private static Bitmap CreatePngCompatibleBitmap(Mat image)
        {
            using (Bitmap source = BitmapImageConverter.ToBitmap(image))
            {
                Bitmap target = new Bitmap(source.Width, source.Height, PixelFormat.Format24bppRgb);
                using (Graphics graphics = Graphics.FromImage(target))
                {
                    graphics.DrawImageUnscaled(source, 0, 0);
                }

                return target;
            }
        }

        private static bool TrySavePng(Bitmap bitmap, string path)
        {
            if (bitmap == null || string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            try
            {
                using (FileStream stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    bitmap.Save(stream, ImageFormat.Png);
                }

                return File.Exists(path);
            }
            catch
            {
                return false;
            }
        }

        internal static string ComputeFileSha256(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return string.Empty;
            }

            try
            {
                using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                using SHA256 sha256 = SHA256.Create();
                return Convert.ToHexString(sha256.ComputeHash(stream));
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string SanitizeFileName(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return "Item";
            }

            char[] invalidChars = Path.GetInvalidFileNameChars();
            string sanitized = new string(value.Select(ch => invalidChars.Contains(ch) ? '_' : ch).ToArray());
            return string.IsNullOrWhiteSpace(sanitized) ? "Item" : sanitized;
        }
    }
}
