using OpenVisionLab.Core.Integration;
using OpenVisionLab.Services;
using OpenVisionLab.Vision2D.Pipeline;
using OpenVisionLab.Vision2D.Tool;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using static OpenVisionLab.VisionPipelineStepLinks;

namespace OpenVisionLab
{
    internal sealed record VisionPipelineParameterLink(
        string Target, string SourceStep, string Metric, string Operation,
        string Constant = "", string OperandStep = "", string OperandMetric = "", string Unit = "", string Rounding = "");

    internal static class VisionPipelineParameterLinks
    {
        private const string Prefix = "NumericLink.";
        private const string Source = ".SourceStep";
        private const string Operand = ".OperandStep";
        private static readonly string[] Fields = { Source, ".Metric", ".Operation", ".Constant", Operand, ".OperandMetric", ".Unit", ".Rounding" };

        internal static readonly string[] Operations = { "Copy", "Add", "Subtract", "Multiply", "Divide", "Absolute", "Difference", "Ratio" };
        internal static readonly string[] RoundingModes = { "", "Floor", "Ceiling", "Round" };
        internal static string Text(string key) => OpenVisionLanguageService.T("Workbench.ParameterLink." + key);
        internal static bool IsKey(string key) => key.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);
        internal static bool IsSourceKey(string key) => IsKey(key) && (key.EndsWith(Source, StringComparison.OrdinalIgnoreCase)
            || key.EndsWith(Operand, StringComparison.OrdinalIgnoreCase));
        internal static bool Configured(VisionPipelineStep step) => step?.Parameters.Keys.Any(IsKey) == true;
        internal static bool NeedsOperand(string operation) => operation is "Add" or "Subtract" or "Multiply" or "Divide" or "Difference" or "Ratio";

        internal static IEnumerable<string> Targets(VisionPipelineStep step) =>
            step.Parameters.Keys.Where(key => IsTarget(step, key, strict: true)).OrderBy(key => key, StringComparer.OrdinalIgnoreCase);

        private static bool IsTarget(VisionPipelineStep step, string key, bool strict)
        {
            // Branches, poses, repeat routing, and runtime ROI overrides have their own typed editors.
            return !VisionPipelineFeatureRoi.IsKey(key) && !VisionPipelineFeatureRoi.IsDisplay(key)
                && !key.StartsWith("Repeat", StringComparison.OrdinalIgnoreCase)
                && !key.StartsWith("Fixture", StringComparison.OrdinalIgnoreCase)
                && !key.StartsWith("Runtime", StringComparison.OrdinalIgnoreCase)
                && (strict ? TargetUnit(step, key) != TwoDIntegrationMetricUnits.Unknown
                    : !VisionPipelineMatchRepeat.IsEnabled(step) && !VisionPipelineFixtureFrameService.IsConsumer(step)
                        && !VisionPipelineFeatureRoi.Configured(step))
                && IsActiveParameter(step, key)
                && (IsInteger(key) || VisionPipelineStepParameterSchema.TryGetParameterType(key, out Type type) && type == typeof(double)
                    || strict && IsCaliperContrast(step, key))
                && step.Parameters.Keys.Count(existing => Same(existing, key)) == 1;
        }

        internal static string TargetUnit(VisionPipelineStep step, string key)
        {
            string tool = VisionPipelineNormalizer.NormalizeToolType(step.ToolType);
            if (IsCaliperContrast(step, key)) return "GV";
            return (tool, key.ToUpperInvariant()) switch
            {
                ("threshold", "THRESHOLD" or "RANGEMIN" or "RANGEMAX" or "MAXVALUE" or "WEIGHT") => "GV",
                ("threshold", "BLOCKSIZE") => "px",
                ("mean", "MEAN_MIN" or "MEAN_MAX") => "GV",
                ("blob" or "contour", "MIN_AREA" or "MAX_AREA") => "px²",
                ("blob" or "contour", "MIN_WIDTH" or "MAX_WIDTH" or "MIN_HEIGHT" or "MAX_HEIGHT") => "px",
                ("line" or "linegauge" or "linedistance" or "linedistancegauge" or "lineintersection", "CONTRAST" or "LEFTCONTRAST" or "RIGHTCONTRAST") => "GV",
                ("circlegauge", "MIN_CONTRAST") => "GV",
                _ => TwoDIntegrationMetricUnits.Unknown
            };
        }

        private static bool IsCaliperContrast(VisionPipelineStep step, string key) =>
            (VisionPipelineNormalizer.NormalizeToolType(step.ToolType), key.ToUpperInvariant()) switch
            {
                ("rotatedcaliper" or "caliperpairtrack", "MINIMUMCONTRAST") => true,
                ("caliperedgepair", "LEFT.MINIMUMCONTRAST" or "RIGHT.MINIMUMCONTRAST") => true,
                _ => false
            };

        internal static bool IsInteger(string key) =>
            VisionPipelineStepParameterSchema.TryGetParameterType(key, out Type type) && type == typeof(int);

        private static string OutputUnit(VisionPipelineParameterLink link)
        {
            string left = VisionPipelineScalarCalculation.MeasurementUnit(link.Metric);
            if (left == TwoDIntegrationMetricUnits.Unknown) return left;
            string right = link.OperandStep.Length != 0 ? VisionPipelineScalarCalculation.MeasurementUnit(link.OperandMetric)
                : link.Operation is "Multiply" or "Divide" ? TwoDIntegrationMetricUnits.Unitless : left;
            return link.Operation switch
            {
                "Copy" or "Absolute" => left,
                "Add" or "Subtract" or "Difference" when left == right => left,
                "Multiply" when right == TwoDIntegrationMetricUnits.Unitless => left,
                "Divide" when right == TwoDIntegrationMetricUnits.Unitless => left,
                "Divide" or "Ratio" when left == right => TwoDIntegrationMetricUnits.Unitless,
                _ => TwoDIntegrationMetricUnits.Unknown
            };
        }

        private static bool IsActiveParameter(VisionPipelineStep step, string key)
        {
            if (VisionPipelineNormalizer.NormalizeToolType(step.ToolType) != "threshold") return true;
            string mode = Read(step, "Mode");
            return mode.ToLowerInvariant() switch
            {
                "range" or "1" => Same(key, "RangeMin") || Same(key, "RangeMax"),
                "adaptive" or "2" => Same(key, "BlockSize") || Same(key, "Weight") || Same(key, "MaxValue"),
                _ => Same(key, "Threshold") || Same(key, "MaxValue")
            };
        }

        private static bool IsWithinTargetBounds(VisionPipelineStep step, string key, double value)
        {
            if (IsCaliperContrast(step, key)) return value > 0D;
            if (VisionPipelineNormalizer.NormalizeToolType(step.ToolType) != "threshold") return true;
            return key.ToLowerInvariant() switch
            {
                "threshold" or "rangemin" or "rangemax" => value is >= 0 and <= 255,
                "maxvalue" => value is >= 1 and <= 255,
                "blocksize" => value == VisionToolParameterPolicy.NormalizeThresholdBlockSize((int)value),
                "weight" => value is >= -255 and <= 255,
                _ => true
            };
        }

        internal static IEnumerable<string> Metrics(VisionPipelineStep step)
        {
            if (VisionPipelineMatchRepeat.IsEnabled(step)) return VisionPipelineMatchRepeat.GetAggregateMetricKeys(step);
            if (VisionPipelineGeometryMeasureService.TryGetMode(step, out var mode)
                && VisionPipelineKnownMetrics.GetProfileMetricNames(mode) is { } names) return names;
            return VisionPipelineKnownMetrics.GetMetricNamesForTool(step.ToolType);
        }

        internal static bool Compatible(string operation, string metric, string other)
        {
            string unit = TwoDIntegrationMetricUnits.Resolve(metric);
            string operandUnit = TwoDIntegrationMetricUnits.Resolve(other);
            return (unit != TwoDIntegrationMetricUnits.Unknown && unit == operandUnit)
                || (operation is "Multiply" or "Divide" && operandUnit == TwoDIntegrationMetricUnits.Unitless);
        }

        internal static string[] ConfiguredTargets(VisionPipelineStep step) =>
            step.Parameters.Keys.Where(IsKey).Select(key =>
            {
                int delimiter = key.LastIndexOf('.');
                return delimiter < Prefix.Length ? string.Empty : key[Prefix.Length..delimiter];
            }).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        internal static VisionPipelineParameterLink ReadLink(VisionPipelineStep step, string target)
        {
            string key = Prefix + target;
            return new(target, Read(step, key + Source), Read(step, key + ".Metric"), Read(step, key + ".Operation"),
                Read(step, key + ".Constant"), Read(step, key + Operand), Read(step, key + ".OperandMetric"),
                Read(step, key + ".Unit"), Read(step, key + ".Rounding"));
        }

        internal static void Set(VisionPipelineStep step, VisionPipelineParameterLink link)
        {
            Remove(step, link.Target);
            string key = Prefix + link.Target;
            step.Parameters[key + Source] = link.SourceStep;
            step.Parameters[key + ".Metric"] = link.Metric;
            step.Parameters[key + ".Operation"] = link.Operation;
            if (link.Unit.Length != 0) step.Parameters[key + ".Unit"] = link.Unit;
            if (link.Rounding.Length != 0) step.Parameters[key + ".Rounding"] = link.Rounding;
            if (!NeedsOperand(link.Operation)) return;
            if (link.OperandStep.Length == 0) step.Parameters[key + ".Constant"] = link.Constant;
            else
            {
                step.Parameters[key + Operand] = link.OperandStep;
                step.Parameters[key + ".OperandMetric"] = link.OperandMetric;
            }
        }

        internal static void Remove(VisionPipelineStep step, string target)
        {
            foreach (string key in step.Parameters.Keys.Where(IsKey).Where(key =>
            {
                int delimiter = key.LastIndexOf('.');
                return Same(delimiter < Prefix.Length ? string.Empty : key[Prefix.Length..delimiter], target);
            }).ToArray()) step.Parameters.Remove(key);
        }

        internal static string Validate(VisionPipelineStep step, IEnumerable<VisionPipelineStep> earlier)
        {
            if (!Configured(step)) return null;
            if (step.Parameters.Keys.Where(IsKey).GroupBy(key => key.Trim(), StringComparer.OrdinalIgnoreCase).Any(group => group.Count() > 1))
                return Error("Conflict", string.Empty);
            var previous = earlier.Where(source => source?.Enabled == true).ToArray();
            foreach (string target in ConfiguredTargets(step))
            {
                VisionPipelineParameterLink link = ReadLink(step, target);
                string prefix = Prefix + target;
                bool strict = step.Parameters.Keys.Any(key => Same(key, prefix + ".Unit"));
                bool rounding = step.Parameters.Keys.Any(key => Same(key, prefix + ".Rounding"));
                int count = step.Parameters.Keys.Count(key => Fields.Any(field => Same(key, prefix + field)));
                if (!IsTarget(step, target, strict) || !Operations.Contains(link.Operation)
                    || !HasSource(link.SourceStep, link.Metric)
                    || count != (NeedsOperand(link.Operation) ? link.OperandStep.Length > 0 ? 5 : 4 : 3)
                        + (strict ? 1 : 0) + (rounding ? 1 : 0)
                    || rounding && (!strict || !IsInteger(target) || !RoundingModes.Skip(1).Contains(link.Rounding)))
                    return Error("Invalid", target);
                if (NeedsOperand(link.Operation))
                {
                    if (link.OperandStep.Length > 0)
                    {
                        if (link.Constant.Length > 0 || !HasSource(link.OperandStep, link.OperandMetric))
                            return Error("Invalid", target);
                        if (!strict && !Compatible(link.Operation, link.Metric, link.OperandMetric)) return Error("UnitMismatch", target);
                    }
                    else if (link.OperandMetric.Length > 0 || !Number(link.Constant, out double number))
                        return Error("Invalid", target);
                    else if (link.Operation is "Divide" or "Ratio" && number == 0D)
                        return Error("ZeroDivision", target);
                }
                if (strict && (link.Unit != TargetUnit(step, target) || link.Unit != OutputUnit(link)))
                    return Error("UnitMismatch", target);
            }

            if (step.Parameters.Keys.Where(IsKey).Any(key => !Fields.Any(field => key.EndsWith(field, StringComparison.OrdinalIgnoreCase))))
                return Error("Invalid", string.Empty);
            return null;

            bool HasSource(string name, string metric)
            {
                if (name.Length == 0 || metric.Length == 0) return false;
                var candidates = previous.Where(source => Same(source.Name, name)).Take(2).ToArray();
                return candidates.Length == 1 && !candidates[0].OutputDisplayOnly && !candidates[0].InputDisplayOnly
                    && Metrics(candidates[0]).Contains(metric, StringComparer.OrdinalIgnoreCase);
            }
        }

        internal static string Prepare(VisionPipelineStep step, IList<VisionPipelineStepResult> previous, out VisionPipelineStep runtime)
        {
            runtime = step;
            if (!Configured(step)) return null;
            string error = Validate(step, previous.Select(result => result.Step));
            if (error != null) return error;

            VisionPipelineStep copy = VisionPipelineStepEditService.CopyStep(step);
            foreach (string target in ConfiguredTargets(step))
            {
                VisionPipelineParameterLink link = ReadLink(step, target);
                if (!TryMetric(link.SourceStep, link.Metric, link.Unit.Length != 0, out double left)) return Error("Missing", target);
                double right = 0;
                if (NeedsOperand(link.Operation))
                {
                    bool found = link.OperandStep.Length == 0
                        ? Number(link.Constant, out right) : TryMetric(link.OperandStep, link.OperandMetric, link.Unit.Length != 0, out right);
                    if (!found) return Error("Missing", target);
                    if (link.Operation is "Divide" or "Ratio" && right == 0D) return Error("ZeroDivision", target);
                }

                double value = link.Operation switch
                {
                    "Add" => left + right,
                    "Subtract" => left - right,
                    "Multiply" => left * right,
                    "Divide" or "Ratio" => left / right,
                    "Absolute" => Math.Abs(left),
                    "Difference" => Math.Abs(left - right),
                    _ => left
                };
                string key = copy.Parameters.Keys.Single(candidate => Same(candidate, target));
                value = link.Rounding switch
                {
                    "Floor" => Math.Floor(value),
                    "Ceiling" => Math.Ceiling(value),
                    "Round" => Math.Round(value, MidpointRounding.AwayFromZero),
                    _ => value
                };
                if (!double.IsFinite(value) || IsInteger(key)
                    && (value != Math.Truncate(value) || value < int.MinValue || value > int.MaxValue)
                    || !IsWithinTargetBounds(step, key, value))
                    return Error("Range", target);
                copy.Parameters[key] = value.ToString("R", CultureInfo.InvariantCulture);
            }

            foreach (string key in copy.Parameters.Keys.Where(IsKey).ToArray()) copy.Parameters.Remove(key);
            var validation = new VisionPipelineValidationResult();
            VisionPipelineValidator.ValidateParameters(validation, step.Name, VisionPipelineRunCondition.ToolSettings(copy));
            if (validation.Errors.Count != 0) return validation.Errors[0];
            runtime = copy;
            return null;

            bool TryMetric(string name, string metric, bool strict, out double value)
            {
                value = 0;
                var row = previous.Single(candidate => candidate.Step?.Enabled == true && Same(candidate.Step.Name, name));
                var result = row.ToolResult;
                if (row.Skipped || result?.Success != true || result.HasError || result.ResultStatus != VisionToolResultStatus.Passed
                    || VisionPipelineJudgment.IsMarked(result)
                    || strict && VisionPipelineJudgment.Observation(result) == VisionPipelineObservation.Unmeasured) return false;
                var match = result.Metrics.FirstOrDefault(candidate => Same(candidate.Key, metric));
                value = match.Value;
                return match.Key != null && double.IsFinite(value);
            }
        }

        internal static bool Number(string text, out double value) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);

        private static string Error(string key, string target) => string.Format(CultureInfo.CurrentCulture, Text(key), target);
    }
}
