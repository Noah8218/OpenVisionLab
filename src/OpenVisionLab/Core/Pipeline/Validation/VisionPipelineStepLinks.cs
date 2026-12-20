using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace OpenVisionLab
{
    internal static class VisionPipelineStepLinks
    {
        internal static string Text(string key) => OpenVisionLanguageService.T("Workbench.Flow." + key);
        internal static string Format(string key, params object[] args) => string.Format(CultureInfo.CurrentCulture, Text(key), args);
        internal static bool Same(string a, string b) => string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);
        internal static string Read(VisionPipelineStep step, string key) =>
            step?.Parameters?.FirstOrDefault(k => Same(k.Key, key)).Value?.Trim() ?? string.Empty;

        // Resolve layer names at the consumer, before a later writer can replace the same layer.
        internal static int Writer(IList<VisionPipelineStep> steps, int before, string layer)
        {
            for (int i = before - 1; i >= 0; i--)
                if (steps[i]?.Enabled == true && Same(steps[i].OutputLayer, layer)) return i;
            return -1;
        }

        internal static int[][] Resolve(
            IList<VisionPipelineStep> steps,
            bool includeConditions = true,
            bool useLegacyOverlayMergeSkipLinks = false)
        {
            var links = new int[steps.Count][];
            for (int i = 0; i < steps.Count; i++)
            {
                var s = steps[i];
                var set = new HashSet<int>();
                if (s?.Enabled == true)
                {
                    void Layer(string layer)
                    {
                        if (string.IsNullOrWhiteSpace(layer)) return;
                        int writer = Writer(steps, i, layer);
                        if (writer >= 0) set.Add(writer);
                    }
                    void Name(string name)
                    {
                        if (string.IsNullOrWhiteSpace(name)) return;
                        int match = -1;
                        for (int j = 0; j < i; j++)
                        {
                            if (steps[j]?.Enabled != true || !Same(steps[j].Name, name)) continue;
                            if (match >= 0) return;
                            match = j;
                        }
                        if (match >= 0) set.Add(match);
                    }
                    if (includeConditions)
                        foreach (var clause in VisionPipelineRunCondition.Clauses(s)) Name(clause.Step);
                    Name(Read(s, VisionPipelineFeatureRoi.Source));
                    foreach (string key in s.Parameters.Keys.Where(VisionPipelineParameterLinks.IsSourceKey)) Name(Read(s, key));
                    Layer(s.InputLayer);
                    if (VisionPipelineArithmeticStep.RequiresInputLayerB(s)) Layer(VisionPipelineArithmeticStep.GetInputLayerB(s));
                    Layer(VisionPipelineGrayMeasurement.GetMaskLayer(s));
                    Layer(VisionPipelineContourRefinement.GetSourceLayer(s));
                    if (VisionPipelineGeometryMeasureService.IsGeometryMeasure(s.ToolType) || VisionPipelineLineFixtureService.IsLineFixture(s.ToolType))
                    {
                        Name(Read(s, "SourceStepA"));
                        if (!VisionPipelineGeometryMeasureService.UsesSingleSource(s)) Name(Read(s, "SourceStepB"));
                        if (VisionPipelineGeometryMeasureService.TryGetMode(s, out var mode) && mode == GeometryMeasurementMode.FeatureLayout)
                            Name(Read(s, "LayoutPoseStep"));
                    }
                    if (VisionPipelineMatchRepeat.IsEnabled(s) || VisionPipelineMultiMatchMeanService.IsMultiMatchMean(s.ToolType))
                    {
                        foreach (string key in VisionPipelineMatchRepeat.StepReferences)
                            Name(Read(s, key));
                    }
                    if (VisionPipelinePointFixtureService.IsPointFixture(s.ToolType)
                        && VisionPipelinePointFixtureService.GetParameterError(s.Parameters) == null)
                        foreach (string name in VisionPipelinePointFixtureService.GetSourceStepNames(s.Parameters)) Name(name);

                    if (VisionPipelineAffinePointBindingService.IsDetectedPointConsumer(s))
                    {
                        foreach (var key in new[] { VisionPipelineAffinePointBindingService.SourcePoint1FeatureParameter,
                            VisionPipelineAffinePointBindingService.SourcePoint2FeatureParameter, VisionPipelineAffinePointBindingService.SourcePoint3FeatureParameter })
                            if (VisionPipelineAffinePointBindingService.TrySplitReference(Read(s, key), out string name, out _)) Name(name);
                    }

                    if (VisionPipelineFixtureFrameService.IsConsumer(s))
                    {
                        string frame = VisionPipelineFixtureFrameService.GetFrameName(s);
                        var candidates = Enumerable.Range(0,i).Where(j => steps[j]?.Enabled == true
                            && VisionPipelineFixtureFrameService.IsProducer(steps[j]) && Same(VisionPipelineFixtureFrameService.GetFrameName(steps[j]), frame)).Take(2).ToArray();
                        if (candidates.Length == 1) set.Add(candidates[0]);
                    }
                    if (VisionPipelineOverlayMergeService.IsMergeTool(s.ToolType))
                    {
                        bool MatchesLegacyFilter(string key, string value)
                        {
                            string pattern = Read(s, key);
                            return pattern.Length == 0 || pattern.Split(';').Any(v => Same(v, value));
                        }

                        var layers = VisionPipelineOverlayMergeService.ReadSourceFilter(s.Parameters, "SourceLayers");
                        var names = VisionPipelineOverlayMergeService.ReadSourceFilter(s.Parameters, "SourceSteps");
                        for (int j = 0; j < i; j++)
                        {
                            var prior = steps[j];
                            if (prior?.Enabled != true) continue;

                            bool selected = useLegacyOverlayMergeSkipLinks
                                ? MatchesLegacyFilter("SourceLayers", prior.OutputLayer) && MatchesLegacyFilter("SourceSteps", prior.Name)
                                : VisionPipelineOverlayMergeService.MatchesSource(prior, layers, names);
                            if (selected) set.Add(j);
                        }
                    }
                }
                links[i] = set.OrderBy(n => n).ToArray();
            }
            return links;
        }

        internal static IEnumerable<int> Dependencies(int[][] links, int index)
        {
            var found = new SortedSet<int> { index };
            for (int i = index; i >= 0; i--)
                if (found.Contains(i)) found.UnionWith(links[i]);
            return found;
        }

        internal static string State(VisionPipelineStepResultSummary row)
        {
            if (row?.Executed != true || row.Skipped) return Text("Stopped");
            if (row.ExecutionState == VisionPipelineResultSummaryService.CancelledState) return OpenVisionLanguageService.T("Workbench.Status.Cancelled");
            if (row.IsToolError) return Text("Failed");
            if (row.IsNoDetection) return OpenVisionLanguageService.T("Workbench.Status.NoDetection");
            return row.Status;
        }

        internal static string Trace(IList<VisionPipelineStep> steps, int[][] links, int index, Func<int,VisionPipelineStepResultSummary> get)
        {
            return string.Join(" → ", Dependencies(links, index).Select(i =>
            {
                var row = get(i);
                var text = $"{i+1:00} {steps[i].Name} · {State(row)}";
                if (row?.Executed != true || row.Skipped) return text;
                if (row.Metrics.ContainsKey("Layout.PresentCount"))
                {
                    double Count(string k) => row.Metrics.GetValueOrDefault("Layout." + k + "Count");
                    text += " (" + Format("Sites", Count("Present"), Count("Missing"), Count("Duplicate"), Count("Ambiguous")) + ")";
                }
                else if (row.Metrics.TryGetValue("ResultCount", out double value)) text += $" ({value:0})";
                return text;
            }));
        }

        internal static string MatchingEvidence(VisionPipelineStepResultSummary row)
        {
            if (row?.Executed != true || row.Skipped || row.Parameters == null
                || VisionPipelineNormalizer.NormalizeToolType(row.ToolType) is not ("matching" or "templatematching" or "edgebasedmatching"
                    or "edgebasedtemplatematching" or "edgetemplatematching")) return string.Empty;
            string Param(string key) => row.Parameters.FirstOrDefault(pair => Same(pair.Key, key)).Value?.Trim() ?? "";
            string path = Param("TemplatePath");
            if (path.Length == 0) path = Param("PATTERN_PATH");
            string region = Same(Param("USE_MULTI_ROI"), "true") ? Param("CvROIS")
                : Same(Param("USE_ROI"), "true") ? Param("CvROI") : Text("Whole");
            string floor = double.TryParse(Param("SCORE_MIN"), NumberStyles.Float, CultureInfo.InvariantCulture, out double min)
                && double.IsFinite(min) ? (min * 100).ToString("0.###", CultureInfo.CurrentCulture) + " / 100" : "—";
            double? peak = row.Metrics.TryGetValue("ScoreMax", out double score) && double.IsFinite(score) ? score :
                row.MatchResults.Where(p => double.IsFinite(p.Score)).Select(p => (double?)p.Score).Max();
            string description = Format("Matching", path.Length == 0 ? "—" : Path.GetFileName(path), region, floor,
                row.Metrics.TryGetValue("ResultCount", out double count) ? count.ToString("0", CultureInfo.CurrentCulture) : "—",
                peak.HasValue ? peak.Value.ToString("0.###", CultureInfo.CurrentCulture) + " / 100" : Text("NoScore"));
            var scores = row.MatchResults.Where(point => double.IsFinite(point.Score))
                .Select(point => $"#{point.NativeIndex} {point.Score:0.###}").ToArray();
            return scores.Length == 0 ? description : description + " · " + Text("CandidateScores") + " " + string.Join(" / ", scores);
        }
    }
}
