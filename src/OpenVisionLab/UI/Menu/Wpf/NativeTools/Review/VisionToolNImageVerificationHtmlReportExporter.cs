using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;

namespace OpenVisionLab
{
    internal static class VisionToolNImageVerificationHtmlReportExporter
    {
        private sealed class EvidenceRow
        {
            public int Index { get; init; }
            public VisionPipelineBatchSampleRunResult Result { get; init; }
            public string SourcePath { get; init; } = string.Empty;
            public string DrawingPath { get; init; } = string.Empty;
            public VisionToolNImageVerificationStep TargetStep { get; init; }
            public string DrawingStepName { get; init; } = string.Empty;
            public string SourceSha256 { get; init; } = string.Empty;
            public string DrawingSha256 { get; init; } = string.Empty;
            public string RunReportIssueKey { get; init; }
            public bool IsLegacy { get; init; }
            public bool DrawingAvailable { get; set; }
            public string EvidenceState { get; set; } = string.Empty;
            public string ReviewReason { get; set; } = string.Empty;
        }

        public static bool TryExport(VisionToolNImageVerificationSession session, string reportPath, OpenVisionLanguage language, out string error)
        {
            return TryExport(session.BatchSummaryPath, session.PipelineXml, session.StepDefinitionSha256, reportPath,
                language, out error, session.AdditionalInputPaths, session.AdditionalInputSha256, session.Rows);
        }

        public static bool TryExport(
            string batchSummaryPath,
            string pipelineXml,
            string stepDefinitionSha256,
            string reportPath,
            OpenVisionLanguage language,
            out string error, IReadOnlyDictionary<string, string> additionalInputPaths = null, IReadOnlyDictionary<string, string> additionalInputSha256 = null)
        {
            return TryExport(batchSummaryPath, pipelineXml, stepDefinitionSha256, reportPath, language, out error,
                additionalInputPaths, additionalInputSha256, null);
        }

        private static bool TryExport(
            string batchSummaryPath, string pipelineXml, string stepDefinitionSha256, string reportPath,
            OpenVisionLanguage language, out string error,
            IReadOnlyDictionary<string, string> additionalInputPaths,
            IReadOnlyDictionary<string, string> additionalInputSha256,
            IReadOnlyList<VisionToolNImageVerificationRow> retainedRows)
        {
            error = string.Empty;
            try
            {
                VisionPipelineBatchRunSummary summary =
                    VisionPipelineBatchRunSummaryStorage.Load(batchSummaryPath)
                    ?? throw new InvalidOperationException(Text(language, "VisionTool.NImage.Report.CouldNotReadTheN"));
                if (summary.Results == null || summary.Results.Count == 0)
                {
                    throw new InvalidOperationException(Text(language, "VisionTool.NImage.Report.ThereAreNoResultsTo"));
                }

                List<EvidenceRow> rows = CreateEvidenceRows(summary, retainedRows);
                ApplyReviewQueue(summary, rows, language);
                string html = BuildHtml(summary, rows, pipelineXml, stepDefinitionSha256, language);
                if (additionalInputPaths?.Count > 0)
                {
                    var inputs = new StringBuilder("<section class=\"panel additional-inputs\"><h2>");
                    inputs.Append(Encode(Text(language, "VisionTool.NImage.Report.FixedAdditionalInputs"))).Append("</h2>");
                    foreach (var input in additionalInputPaths)
                    {
                        byte[] bytes = File.ReadAllBytes(input.Value);
                        string sha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
                        if (additionalInputSha256?.TryGetValue(input.Key, out string expected) != true || sha != expected)
                        {
                            throw new InvalidOperationException(string.Format(Text(language, "VisionTool.NImage.Report.AdditionalInputChanged"), input.Key));
                        }

                        inputs.Append("<h3>").Append(Encode(input.Key)).Append("</h3><p><code>")
                            .Append(Encode(sha)).Append("</code></p><img alt=\"").Append(Encode(input.Key))
                            .Append("\" src=\"data:image/png;base64,").Append(Convert.ToBase64String(bytes)).Append("\" />");
                    }
                    html = html.Replace("</main>", inputs.Append("</section>").ToString() + "</main>");
                }
                string fullPath = Path.GetFullPath(reportPath ?? string.Empty);
                string directory = Path.GetDirectoryName(fullPath)
                    ?? throw new InvalidOperationException(Text(language, "VisionTool.NImage.Report.CouldNotResolveTheReport"));
                Directory.CreateDirectory(directory);
                string temporaryPath = fullPath + ".tmp";
                File.WriteAllText(temporaryPath, html, new UTF8Encoding(false));
                File.Move(temporaryPath, fullPath, true);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.GetBaseException().Message;
                return false;
            }
        }

        private static List<EvidenceRow> CreateEvidenceRows(
            VisionPipelineBatchRunSummary summary,
            IReadOnlyList<VisionToolNImageVerificationRow> retainedRows)
        {
            List<EvidenceRow> rows = new List<EvidenceRow>(summary.Results.Count);
            for (int index = 0; index < summary.Results.Count; index++)
            {
                VisionPipelineBatchSampleRunResult result = summary.Results[index];
                string runReportPath = !string.IsNullOrWhiteSpace(result?.RunReportPath)
                    ? result.RunReportPath
                    : result?.ReportPath;
                if (retainedRows?.Count > 0)
                {
                    rows.Add(CreateRetainedEvidenceRow(index + 1, result, runReportPath, retainedRows.ElementAtOrDefault(index)));
                    continue;
                }

                VisionPipelineRunReport runReport = VisionPipelineRunReportStorage.Load(runReportPath);
                string runDirectory = string.IsNullOrWhiteSpace(runReportPath)
                    ? string.Empty
                    : Path.GetDirectoryName(runReportPath) ?? string.Empty;
                string sourcePath = ResolveExistingPath(runDirectory, runReport?.SourceImageFile);
                // N-image runs put the target last. The retained report includes steps that did not run.
                VisionPipelineStepRunReport targetStep = runReport?.Steps?.LastOrDefault();
                VisionPipelineStepRunReport evidenceStep = runReport?.Steps?
                    .LastOrDefault(step =>
                        !string.IsNullOrWhiteSpace(step?.OverlayImageFile)
                        || !string.IsNullOrWhiteSpace(step?.ResultImageFile));
                string drawingPath = ResolveExistingPath(
                    runDirectory,
                    !string.IsNullOrWhiteSpace(evidenceStep?.OverlayImageFile)
                        ? evidenceStep.OverlayImageFile
                        : evidenceStep?.ResultImageFile);
                rows.Add(new EvidenceRow
                {
                    Index = index + 1,
                    Result = result ?? new VisionPipelineBatchSampleRunResult(),
                    SourcePath = sourcePath,
                    DrawingPath = drawingPath,
                    TargetStep = VisionToolNImageVerificationStep.FromReport(targetStep),
                    DrawingStepName = evidenceStep?.Name,
                    SourceSha256 = runReport?.SourceImageSha256 ?? string.Empty,
                    RunReportIssueKey = runReport == null ? "VisionTool.NImage.Report.RunReportMissing" : null,
                    IsLegacy = true
                });
            }

            return rows;
        }

        private static EvidenceRow CreateRetainedEvidenceRow(
            int index, VisionPipelineBatchSampleRunResult result, string runReportPath, VisionToolNImageVerificationRow retained)
        {
            bool matches = retained?.IsCompleted == true && retained.Index == index && result != null
                && string.Equals(retained.RunReportPath, runReportPath ?? string.Empty, StringComparison.OrdinalIgnoreCase)
                && (string.IsNullOrWhiteSpace(result.SampleImagePath)
                    || string.Equals(retained.ImagePath, result.SampleImagePath, StringComparison.OrdinalIgnoreCase));
            return new EvidenceRow
            {
                Index = index,
                Result = retained == null ? result ?? new VisionPipelineBatchSampleRunResult() : new VisionPipelineBatchSampleRunResult
                {
                    SampleName = retained.FileName,
                    SampleImagePath = retained.ImagePath,
                    Status = retained.Status,
                    TotalMilliseconds = retained.TotalMilliseconds,
                    FailedStep = retained.FailedStep,
                    MetricText = retained.MetricText,
                    Message = retained.Message
                },
                SourcePath = matches ? retained.SourceSnapshotPath : string.Empty,
                DrawingPath = matches ? retained.DrawingPath : string.Empty,
                TargetStep = retained?.TargetStep,
                DrawingStepName = retained?.DrawingStep?.Name,
                SourceSha256 = retained?.SourceSha256 ?? string.Empty,
                DrawingSha256 = retained?.DrawingSha256 ?? string.Empty,
                RunReportIssueKey = !matches
                    ? "VisionTool.NImage.Report.RunReportIdentityMismatch"
                    : !File.Exists(runReportPath) ? "VisionTool.NImage.Report.RunReportMissing" : null
            };
        }

        private static void ApplyReviewQueue(
            VisionPipelineBatchRunSummary summary,
            IReadOnlyList<EvidenceRow> rows,
            OpenVisionLanguage language)
        {
            if (rows.Count <= 24)
            {
                foreach (EvidenceRow row in rows)
                {
                    row.ReviewReason = Text(language, "VisionTool.NImage.Report.AllRowsN24");
                }

                return;
            }

            foreach (VisionPipelineBatchReviewQueueEntry entry in summary.ReviewQueue
                ?? new List<VisionPipelineBatchReviewQueueEntry>())
            {
                if (entry.ResultIndex < 0 || entry.ResultIndex >= rows.Count)
                {
                    continue;
                }

                rows[entry.ResultIndex].ReviewReason = string.Join(
                    ", ",
                    (entry.Reasons ?? new List<string>()).Select(reason => TranslateReason(reason, language)));
            }
        }

        private static string BuildHtml(
            VisionPipelineBatchRunSummary summary,
            IReadOnlyList<EvidenceRow> rows,
            string pipelineXml,
            string stepDefinitionSha256,
            OpenVisionLanguage language)
        {
            List<EvidenceRow> reviewRows = rows
                .Where(row => !string.IsNullOrWhiteSpace(row.ReviewReason))
                .OrderBy(row => row.Index)
                .ToList();
            double averageMilliseconds = rows.Average(row => row.Result.TotalMilliseconds);
            double maximumMilliseconds = rows.Max(row => row.Result.TotalMilliseconds);
            string lang = language == OpenVisionLanguage.Korean ? "ko" : "en";
            StringBuilder html = new StringBuilder();
            html.Append("<!doctype html><html lang=\"").Append(lang).AppendLine("\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">");
            html.Append("<title>").Append(Encode(Text(language, "VisionTool.NImage.Report.OpenVisionLabNImageVerificationReport"))).AppendLine("</title>");
            html.AppendLine("<style>");
            html.AppendLine("body{margin:0;background:#08111f;color:#eef5ff;font-family:'Segoe UI','Malgun Gothic',sans-serif;line-height:1.48}.wrap{max-width:1500px;margin:auto;padding:28px}.panel{background:#111d2e;border:1px solid #2b3d56;border-radius:13px;padding:18px;margin:14px 0}");
            html.AppendLine(".report-header{display:grid;grid-template-columns:minmax(0,1fr) auto;align-items:start;gap:8px 16px}.report-header h1{margin:0;word-break:keep-all;overflow-wrap:anywhere}.report-header p{grid-column:1/-1;margin:0 0 16px;overflow-wrap:anywhere}.print{justify-self:start;background:#24405e;color:#fff;border:1px solid #5e789b;border-radius:9px;padding:9px 13px}");
            html.AppendLine(".cards{display:grid;grid-template-columns:repeat(5,minmax(0,1fr));gap:10px}.card{min-width:0;background:#17263b;border-radius:9px;padding:13px}.value{font-size:22px;font-weight:800;overflow-wrap:anywhere}.label{color:#a9bad0;font-size:12px}.metadata{grid-template-columns:repeat(2,minmax(0,1fr))}.metadata .value{font:400 13px/1.5 monospace}.ok{color:#6ce9bb}.bad{color:#ff7b83}.warn{color:#ffc36c}");
            html.AppendLine(".gallery{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:12px}.shot{background:#050a11;border:1px solid #31445d;border-radius:10px;padding:9px}.pair{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:8px}.pair img{width:100%;height:260px;object-fit:contain;background:#02050a}.caption{padding:8px 2px 0;color:#d7e4f4;font-size:12px;overflow-wrap:anywhere}.additional-inputs h3{overflow-wrap:anywhere}.additional-inputs img{max-width:100%;height:auto}");
            html.AppendLine(".scroll{overflow:auto}table{width:100%;border-collapse:collapse;font-size:12px}th,td{padding:8px;border-bottom:1px solid #2b3d56;text-align:left;white-space:nowrap}.detail{white-space:normal;min-width:14ch;max-width:48ch;overflow-wrap:anywhere}th{background:#1b2b42;position:sticky;top:0}code,pre{color:#c8e2ff;white-space:pre-wrap;overflow-wrap:anywhere}");
            html.AppendLine("@media(max-width:1000px){.cards{grid-template-columns:repeat(4,minmax(0,1fr))}.metadata{grid-template-columns:repeat(2,minmax(0,1fr))}.gallery{grid-template-columns:minmax(0,1fr)}.pair img{height:210px}}");
            html.AppendLine("@media(max-width:600px){.wrap{padding:12px}.report-header{grid-template-columns:minmax(0,1fr)}.report-header h1{font-size:26px}.report-header p,.panel p{font-size:14px}.report-header p{margin-bottom:12px}.print{padding:6px 10px}.panel{margin:10px 0;padding:10px}.panel h2{font-size:19px;margin:0 0 6px}.panel p{margin:0 0 8px}.cards{grid-template-columns:repeat(3,minmax(0,1fr));gap:6px}.card{padding:7px 8px}.value{font-size:16px;line-height:1.3}.metadata{grid-template-columns:minmax(0,1fr)}.gallery{gap:8px}.shot{padding:6px}.pair img{height:auto}.caption{font-size:13px}}");
            html.AppendLine("@media(max-width:420px){.pair{grid-template-columns:minmax(0,1fr)}}@media print{body{background:#fff;color:#111}.panel,.card,.shot{background:#fff;border-color:#aaa}.print{display:none}}</style></head><body><main class=\"wrap\">");
            html.Append("<header class=\"report-header\"><h1>").Append(Encode(Text(language, "VisionTool.NImage.Report.ToolViewNImageVerification"))).AppendLine("</h1>");
            html.Append("<button class=\"print\" onclick=\"window.print()\">").Append(Encode(Text(language, "VisionTool.NImage.Report.PrintSavePDF"))).AppendLine("</button>");
            html.Append("<p>").Append(Encode(summary.SuiteName))
                .Append(" · ")
                .Append(Encode(Text(language, "VisionTool.NImage.Report.RetainedResultsFromSequentialExecution")))
                .AppendLine("</p></header>");
            html.AppendLine("<section class=\"cards\">");
            AppendCard(html, rows.Count.ToString("N0", CultureInfo.InvariantCulture), Text(language, "VisionTool.NImage.Report.Total"));
            foreach ((string status, string labelKey) in new[]
            {
                ("OK", "VisionTool.NImage.Report.OK"),
                ("RUN OK", "VisionTool.NImage.Report.RunOk"),
                ("NG", "VisionTool.NImage.Report.NG"),
                ("ERROR", "VisionTool.NImage.Report.Error")
            })
            {
                int count = rows.Count(row => string.Equals(row.Result.Status, status, StringComparison.OrdinalIgnoreCase));
                AppendCard(html, count.ToString("N0", CultureInfo.InvariantCulture), Text(language, labelKey));
            }
            AppendCard(html, averageMilliseconds.ToString("0.###", CultureInfo.InvariantCulture) + " ms", Text(language, "Workbench.History.Average"));
            AppendCard(html, maximumMilliseconds.ToString("0.###", CultureInfo.InvariantCulture) + " ms", Text(language, "VisionTool.NImage.Report.Maximum"));
            AppendCard(html, reviewRows.Count.ToString("N0", CultureInfo.InvariantCulture), Text(language, "VisionTool.NImage.Report.PriorityReview"));
            html.AppendLine("</section>");

            html.Append("<section class=\"panel\"><h2>").Append(Encode(Text(language, "VisionTool.NImage.Report.PriorityReviewEvidence"))).Append("</h2><p>")
                .Append(Encode(Text(language, "VisionTool.NImage.Report.For24ImagesOrFewer")))
                .AppendLine("</p><div class=\"gallery\">");
            foreach (EvidenceRow row in reviewRows)
            {
                (string source, string drawing) = InspectEvidence(row, language, includeImages: true);
                html.Append("<article class=\"shot\"><div class=\"pair\">")
                    .Append(source)
                    .Append(drawing)
                    .Append("</div><div class=\"caption\"><strong>#")
                    .Append(row.Index.ToString("0000", CultureInfo.InvariantCulture))
                    .Append(" · ")
                    .Append(Encode(string.IsNullOrEmpty(row.Result.SampleImagePath) ? row.Result.SampleName : Path.GetFileName(row.Result.SampleImagePath)))
                    .Append("</strong><br>")
                    .Append(Encode(row.Result.Status)).Append("<br>");
                AppendStepDetails(html, row, language);
                html.Append(Encode(row.Result.MetricText)).Append(" · ")
                    .Append(Encode(row.ReviewReason)).Append("<br>")
                    .Append(Encode(Text(language, "VisionTool.NImage.Report.Evidence") + " "))
                    .Append(Encode(row.EvidenceState))
                    .AppendLine("</div></article>");
            }
            html.AppendLine("</div></section>");

            html.Append("<section class=\"panel\"><h2>").Append(Encode(Text(language, "VisionTool.NImage.Report.DecisionScope"))).Append("</h2><p>")
                .Append(Encode(Text(language, "VisionTool.NImage.Report.StepsWithAnAcceptanceGate")))
                .AppendLine("</p></section>");

            html.Append("<section class=\"panel\"><h2>").Append(Encode(Text(language, "VisionTool.NImage.Report.AllResults"))).Append("</h2><div class=\"scroll\"><table><thead><tr><th>#</th><th>")
                .Append(Encode(Text(language, "VisionTool.NImage.Report.File"))).Append("</th><th>")
                .Append(Encode(Text(language, "VisionTool.NImage.Report.Decision"))).Append("</th><th>")
                .Append(Encode(Text(language, "VisionTool.NImage.Report.StepDetails"))).Append("</th><th>")
                .Append(Encode(Text(language, "Workbench.Results.Metric"))).Append("</th><th>ms</th><th>")
                .Append(Encode(Text(language, "VisionTool.NImage.Report.ReviewReason"))).Append("</th><th>")
                .Append(Encode(Text(language, "VisionTool.NImage.Report.InputSHA256"))).Append("</th><th>")
                .Append(Encode(Text(language, "VisionTool.NImage.Report.EvidenceState"))).Append("</th><th>")
                .Append(Encode(Text(language, "VisionTool.NImage.Report.Message"))).AppendLine("</th></tr></thead><tbody>");
            foreach (EvidenceRow row in rows)
            {
                if (row.EvidenceState.Length == 0) { InspectEvidence(row, language, includeImages: false); }

                html.Append("<tr><td>").Append(row.Index).Append("</td><td title=\"")
                    .Append(Encode(row.Result.SampleImagePath)).Append("\">")
                    .Append(Encode(string.IsNullOrEmpty(row.Result.SampleImagePath) ? row.Result.SampleName : Path.GetFileName(row.Result.SampleImagePath))).Append("</td><td class=\"")
                    .Append(row.Result.Status?.ToUpperInvariant() switch { "OK" => "ok", "NG" or "ERROR" => "bad", _ => string.Empty }).Append("\">")
                    .Append(Encode(row.Result.Status)).Append("</td><td class=\"detail\">");
                AppendStepDetails(html, row, language);
                html.Append("</td><td class=\"detail\">").Append(Encode(row.Result.MetricText)).Append("</td><td>")
                    .Append(row.Result.TotalMilliseconds.ToString("0.###", CultureInfo.InvariantCulture)).Append("</td><td>")
                    .Append(Encode(row.ReviewReason)).Append("</td><td class=\"detail\"><code>")
                    .Append(Encode(row.SourceSha256)).Append("</code></td><td class=\"detail\">")
                    .Append(Encode(row.EvidenceState)).Append("</td><td class=\"detail\">")
                    .Append(Encode(row.Result.Message)).AppendLine("</td></tr>");
            }
            html.AppendLine("</tbody></table></div></section>");

            html.Append("<section class=\"panel\"><h2>").Append(Encode(Text(language, "VisionTool.NImage.Report.FrozenStepPipelineXML"))).AppendLine("</h2><div class=\"cards metadata\">");
            AppendCard(html, summary.SuiteKind, Text(language, "VisionTool.NImage.Report.SuiteKind"));
            AppendCard(html, Text(language, "VisionTool.NImage.Report.Sequential"), Text(language, "VisionTool.NImage.Report.ExecutionMode"));
            AppendCard(html, summary.ReviewQueueSha256, Text(language, "VisionTool.NImage.Report.ReviewQueueSHA256"));
            AppendCard(html, stepDefinitionSha256, Text(language, "VisionTool.NImage.Report.StepDefinitionSHA256"));
            html.Append("</div><pre>").Append(Encode(pipelineXml)).AppendLine("</pre></section>");
            html.Append("<footer>OpenVisionLab · ").Append(Encode(Text(language, "VisionTool.NImage.Report.RetainedResultExport"))).Append(" · ")
                .Append(Encode(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.CurrentCulture)))
                .AppendLine("</footer></main></body></html>");
            return html.ToString();
        }

        private static void AppendStepDetails(StringBuilder html, EvidenceRow row, OpenVisionLanguage language)
        {
            VisionToolNImageVerificationStep target = row.TargetStep;
            if (!string.IsNullOrWhiteSpace(target?.Name))
            {
                html.Append("<div>").Append(Encode(string.Format(Text(language, target.TargetLabelKey), target.Name))).Append("</div>");
            }

            if (row.DrawingAvailable && !string.IsNullOrWhiteSpace(row.DrawingStepName))
            {
                html.Append("<div>").Append(Encode(string.Format(Text(language, "VisionTool.NImage.Report.DrawingStep"), row.DrawingStepName))).Append("</div>");
            }

            if (!string.IsNullOrWhiteSpace(row.Result.FailedStep) && row.Result.FailedStep.Trim() != "-")
            {
                html.Append("<div>").Append(Encode(string.Format(Text(language, "VisionTool.NImage.Report.FailedStep"), row.Result.FailedStep))).Append("</div>");
            }
        }

        private static void AppendCard(StringBuilder html, string value, string label)
        {
            html.Append("<div class=\"card\"><div class=\"value\">")
                .Append(Encode(value))
                .Append("</div><div class=\"label\">")
                .Append(Encode(label))
                .AppendLine("</div></div>");
        }

        private static (string Source, string Drawing) InspectEvidence(EvidenceRow row, OpenVisionLanguage language, bool includeImages)
        {
            using FileStream source = VisionToolNImageVerificationService.TryOpenVerifiedImage(row.SourcePath, row.SourceSha256);
            using FileStream drawing = row.IsLegacy
                ? TryOpenLegacyDrawing(row.DrawingPath)
                : VisionToolNImageVerificationService.TryOpenVerifiedImage(row.DrawingPath, row.DrawingSha256);
            List<string> issues = new List<string>();
            if (row.RunReportIssueKey != null) { issues.Add(Text(language, row.RunReportIssueKey)); }
            if (source == null) { issues.Add(Text(language, "VisionTool.NImage.Report.SourceSnapshotHashMismatch")); }
            if (drawing == null)
            {
                string key = File.Exists(row.DrawingPath) ? "VisionTool.NImage.Report.ResultDrawingHashMismatch" : "VisionTool.NImage.Report.ResultDrawingMissing";
                issues.Add(Text(language, key));
            }
            else if (row.IsLegacy)
            {
                issues.Add(Text(language, "VisionTool.NImage.Report.LegacyDrawingHashUnavailable"));
            }

            row.DrawingAvailable = drawing != null;
            row.EvidenceState = issues.Count == 0
                ? Text(language, "VisionTool.NImage.Report.RetainedEvidenceVerified")
                : string.Join("; ", issues);
            if (!includeImages) { return default; }

            return (CreateImageTag(source, row.SourcePath, "VisionTool.NImage.Report.InputImage", language),
                CreateImageTag(drawing, row.DrawingPath, "VisionTool.NImage.Report.ResultDrawing", language));
        }

        private static FileStream TryOpenLegacyDrawing(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) { return null; }

            try { return File.OpenRead(path); }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        private static string CreateImageTag(FileStream stream, string path, string altKey, OpenVisionLanguage language)
        {
            if (stream == null)
            {
                return "<div class=\"warn\">" + Encode(Text(language, "VisionTool.NImage.Report.RetainedImageUnavailable")) + "</div>";
            }

            byte[] bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            string mime = string.Equals(Path.GetExtension(path), ".jpg", StringComparison.OrdinalIgnoreCase)
                || string.Equals(Path.GetExtension(path), ".jpeg", StringComparison.OrdinalIgnoreCase)
                ? "image/jpeg"
                : "image/png";
            string dataUri = "data:" + mime + ";base64," + Convert.ToBase64String(bytes);
            return "<img alt=\"" + Encode(Text(language, altKey)) + "\" src=\"" + dataUri + "\">";
        }

        private static string TranslateReason(string reason, OpenVisionLanguage language)
        {
            if (language != OpenVisionLanguage.Korean || string.IsNullOrWhiteSpace(reason))
            {
                return reason ?? string.Empty;
            }

            return reason switch
            {
                "execution-error" => Text(language, "VisionTool.NImage.Report.Reason.ExecutionError"),
                "runtime-failure" => Text(language, "VisionTool.NImage.Report.Reason.RuntimeFailure"),
                "evidence-gap" => Text(language, "VisionTool.NImage.Report.Reason.EvidenceGap"),
                _ when reason.StartsWith("metric-min:", StringComparison.Ordinal) => Text(language, "VisionTool.NImage.Report.Reason.MetricMinimum") + reason.Substring("metric-min:".Length),
                _ when reason.StartsWith("metric-max:", StringComparison.Ordinal) => Text(language, "VisionTool.NImage.Report.Reason.MetricMaximum") + reason.Substring("metric-max:".Length),
                _ when reason.StartsWith("hash-audit:", StringComparison.Ordinal) => Text(language, "VisionTool.NImage.Report.Reason.HashAudit") + reason.Substring("hash-audit:".Length),
                _ => reason
            };
        }

        private static string ResolveExistingPath(string directory, string fileName)
        {
            if (string.IsNullOrWhiteSpace(directory) || string.IsNullOrWhiteSpace(fileName))
            {
                return string.Empty;
            }

            string path = Path.Combine(directory, fileName);
            return File.Exists(path) ? path : string.Empty;
        }

        private static string Text(OpenVisionLanguage language, string key)
        {
            if (!OpenVisionLanguageService.TryGetEntry(key, out string korean, out string english)) { return key; }
            return language == OpenVisionLanguage.Korean ? korean : english;
        }

        private static string Encode(string value)
        {
            return WebUtility.HtmlEncode(value ?? string.Empty);
        }
    }
}
