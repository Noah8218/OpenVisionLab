using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows.Controls.WpfPropertyGrid;
using static OpenVisionLab.VisionPipelineArithmeticStep;
using static OpenVisionLab.VisionPipelineStepPropertyMapper;

namespace OpenVisionLab
{
    internal static class VisionPipelineArithmeticAdapter
    {
        internal static bool TryCreate(VisionPipelineStep step, out object property)
        {
            property = IsArithmetic(step) ? new ArithmeticRecipeProperty(step) : null;
            return property != null;
        }

        internal static bool TrySave(object property, out VisionPipelineStep step)
        {
            step = property is ArithmeticRecipeProperty arithmetic && arithmetic.GetValidationProblem() == null
                ? arithmetic.Capture()
                : null;
            return step != null;
        }

        [CategoryOrder("Step", 0)]
        [CategoryOrder("ArithmeticOperation", 1)]
        [CategoryOrder("ArithmeticConstant", 2)]
        [CategoryOrder("ArithmeticOffset", 3)]
        internal sealed class ArithmeticRecipeProperty : IPipelineStepMetadata, IVisionPipelineEditValidation
        {
            private readonly VisionPipelineStep draft;
            private readonly ArithmeticToolSettings initial;
            private readonly ArithmeticMode initialMode;
            private readonly ArithmeticOperation initialOperation;
            private readonly string initialLayerB;

            public ArithmeticRecipeProperty(VisionPipelineStep step)
            {
                draft = VisionPipelineStepEditService.CopyStep(step);
                initial = CreateArithmeticSettings(step);
                initialMode = Mode = ParseChoice<ArithmeticMode>(GetString(step.Parameters, ParameterMode, ModeOperation));
                initialOperation = Operation = ParseChoice<ArithmeticOperation>(initial.SelectedOperation);
                initialLayerB = InputLayerB = GetInputLayerB(step);
                UseConstantInput = initial.UseConstantInput;
                UseColorConstant = initial.UseColorConstant;
                Gray = initial.Gray;
                B = initial.B;
                G = initial.G;
                R = initial.R;
                OffsetX = initial.OffsetX;
                OffsetY = initial.OffsetY;
            }

            [Category("Step"), PropertyOrder(0), DisplayName("Step Name")]
            public string PipelineStepName { get => draft.Name; set => draft.Name = value; }

            [Category("Step"), PropertyOrder(1), DisplayName("Input Layer"), TypeConverter(typeof(PipelineLayerNameConverter))]
            public string InputLayer { get => draft.InputLayer; set => draft.InputLayer = value; }

            [Category("Step"), PropertyOrder(2), DisplayName("Output Layer"), TypeConverter(typeof(PipelineLayerNameConverter))]
            public string OutputLayer { get => draft.OutputLayer; set => draft.OutputLayer = value; }

            [Category("ArithmeticOperation"), PropertyOrder(0), DisplayName("Mode")]
            [Description("Choose a pixel operation or translate the input image by a pixel offset.")]
            public ArithmeticMode Mode { get; set; }

            [Category("ArithmeticOperation"), PropertyOrder(1), DisplayName("Operation")]
            [Description("The operation used in Operation mode. ABS and Bitwise_NOT use input A alone.")]
            public ArithmeticOperation Operation { get; set; }

            [Category("ArithmeticOperation"), PropertyOrder(2), DisplayName("Input B layer"), TypeConverter(typeof(PipelineLayerNameConverter))]
            [Description("Select an earlier image layer of the same size for a two-input operation.")]
            public string InputLayerB { get; set; }

            [Category("ArithmeticConstant"), PropertyOrder(0), DisplayName("Use constant input")]
            [Description("Use a constant in place of the second image for a two-input operation.")]
            public bool UseConstantInput { get; set; }

            [Category("ArithmeticConstant"), PropertyOrder(1), DisplayName("Use BGR constant")]
            [Description("Use the integer average of the B, G, and R values as the constant.")]
            public bool UseColorConstant { get; set; }

            [Category("ArithmeticConstant"), PropertyOrder(2), DisplayName("Gray constant"), NumberRange(0, 255, 1)]
            public int Gray { get; set; }

            [Category("ArithmeticConstant"), PropertyOrder(3), DisplayName("Blue constant"), NumberRange(0, 255, 1)]
            public int B { get; set; }

            [Category("ArithmeticConstant"), PropertyOrder(4), DisplayName("Green constant"), NumberRange(0, 255, 1)]
            public int G { get; set; }

            [Category("ArithmeticConstant"), PropertyOrder(5), DisplayName("Red constant"), NumberRange(0, 255, 1)]
            public int R { get; set; }

            [Category("ArithmeticOffset"), PropertyOrder(0), DisplayName("X offset (px)")]
            [Description("A positive offset shifts the image left. Its magnitude must be smaller than the input width.")]
            public int OffsetX { get; set; }

            [Category("ArithmeticOffset"), PropertyOrder(1), DisplayName("Y offset (px)")]
            [Description("A positive offset shifts the image up. Its magnitude must be smaller than the input height.")]
            public int OffsetY { get; set; }

            [Browsable(false)] public bool Enabled { get => draft.Enabled; set => draft.Enabled = value; }
            [Browsable(false)] public bool UseAcceptance { get => draft.UseAcceptance; set => draft.UseAcceptance = value; }
            [Browsable(false)] public bool ExpectedSuccess { get => draft.ExpectedSuccess; set => draft.ExpectedSuccess = value; }
            [Browsable(false)] public double MaxElapsedMilliseconds { get => draft.MaxElapsedMilliseconds; set => draft.MaxElapsedMilliseconds = value; }
            [Browsable(false)] public string RequiredMessageText { get => draft.RequiredMessageText; set => draft.RequiredMessageText = value; }
            [Browsable(false)] public string AcceptanceMetricName { get => draft.AcceptanceMetricName; set => draft.AcceptanceMetricName = value; }
            [Browsable(false)] public bool UseAcceptanceMetricMinimum { get => draft.UseAcceptanceMetricMinimum; set => draft.UseAcceptanceMetricMinimum = value; }
            [Browsable(false)] public double AcceptanceMetricMinimum { get => draft.AcceptanceMetricMinimum; set => draft.AcceptanceMetricMinimum = value; }
            [Browsable(false)] public bool UseAcceptanceMetricMaximum { get => draft.UseAcceptanceMetricMaximum; set => draft.UseAcceptanceMetricMaximum = value; }
            [Browsable(false)] public double AcceptanceMetricMaximum { get => draft.AcceptanceMetricMaximum; set => draft.AcceptanceMetricMaximum = value; }

            internal bool IsParameterActive(string propertyName)
            {
                bool usesSecondOperand = Mode == ArithmeticMode.Operation
                    && Operation != ArithmeticOperation.Unsupported
                    && RequiresInputLayerB(ModeOperation, Operation.ToString(), useConstantInput: false);
                bool usesConstant = usesSecondOperand && UseConstantInput;
                return propertyName switch
                {
                    nameof(Operation) => Mode == ArithmeticMode.Operation,
                    nameof(InputLayerB) => usesSecondOperand && !UseConstantInput,
                    nameof(UseConstantInput) => usesSecondOperand,
                    nameof(UseColorConstant) => usesConstant,
                    nameof(Gray) => usesConstant && !UseColorConstant,
                    nameof(B) or nameof(G) or nameof(R) => usesConstant && UseColorConstant,
                    nameof(OffsetX) or nameof(OffsetY) => Mode == ArithmeticMode.Offset,
                    _ => true
                };
            }

            public string GetValidationProblem()
            {
                if (Mode == ArithmeticMode.Unsupported || !Enum.IsDefined(Mode))
                    return OpenVisionLanguageService.T("PropertyGrid.Arithmetic.InvalidMode");
                if (Operation == ArithmeticOperation.Unsupported || !Enum.IsDefined(Operation))
                    return OpenVisionLanguageService.T("PropertyGrid.Arithmetic.InvalidOperation");
                if (RequiresInputLayerB(Mode.ToString(), Operation.ToString(), UseConstantInput) && string.IsNullOrWhiteSpace(InputLayerB))
                    return OpenVisionLanguageService.T("PropertyGrid.Arithmetic.MissingLayerB");
                if (Gray is < 0 or > 255 || B is < 0 or > 255 || G is < 0 or > 255 || R is < 0 or > 255)
                    return OpenVisionLanguageService.T("PropertyGrid.Arithmetic.InvalidConstant");
                if (Mode == ArithmeticMode.Offset && (OffsetX == int.MinValue || OffsetY == int.MinValue))
                    return OpenVisionLanguageService.T("PropertyGrid.Arithmetic.InvalidOffset");
                return null;
            }

            internal VisionPipelineStep Capture()
            {
                VisionPipelineStep step = VisionPipelineStepEditService.CopyStep(draft);
                WriteChanged(ParameterMode, Mode, initialMode);
                WriteChanged(ParameterOperation, Operation, initialOperation);
                WriteChanged(ParameterInputLayerB, InputLayerB, initialLayerB);
                WriteChanged(ParameterUseConstantInput, UseConstantInput, initial.UseConstantInput);
                WriteChanged(ParameterUseColorConstant, UseColorConstant, initial.UseColorConstant);
                WriteChanged(ParameterGray, Gray, initial.Gray);
                WriteChanged(ParameterB, B, initial.B);
                WriteChanged(ParameterG, G, initial.G);
                WriteChanged(ParameterR, R, initial.R);
                WriteChanged(ParameterOffsetX, OffsetX, initial.OffsetX);
                WriteChanged(ParameterOffsetY, OffsetY, initial.OffsetY);
                return step;

                void WriteChanged<T>(string key, T value, T initialValue)
                {
                    if (EqualityComparer<T>.Default.Equals(value, initialValue)) return;
                    string storedKey = step.Parameters.Keys.FirstOrDefault(candidate => string.Equals(candidate, key, StringComparison.OrdinalIgnoreCase));
                    step.Parameters[storedKey ?? key] = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
                }
            }

            private static T ParseChoice<T>(string value) where T : struct, Enum =>
                Enum.TryParse(value, true, out T choice) && string.Equals(value, choice.ToString(), StringComparison.OrdinalIgnoreCase)
                    ? choice
                    : default;
        }

        internal enum ArithmeticMode { Unsupported, Operation, Offset }

        internal enum ArithmeticOperation
        {
            Unsupported, Bitwise_AND, Bitwise_OR, Bitwise_XOR, Bitwise_NOT, ADD, SUBTRACT,
            MULTIPLY, DIVIDE, MAX, MIN, ABS, ABSDIFF
        }
    }
}
