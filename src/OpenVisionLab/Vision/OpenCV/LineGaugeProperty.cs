using System.ComponentModel;
using System.Windows.Controls.WpfPropertyGrid;
using OpenVisionLab.Vision._1._Tools.OpenCV;
using OpenVisionLab.Vision2D;
using OpenVisionLab.Vision2D.Property;
using static OpenVisionLab.Core.FormulaUtil;
using static OpenVisionLab.PropertyGridEditorFactory;

namespace OpenVisionLab
{
    [CategoryOrder("Edge", 9)]
    [CategoryOrder("Scan Line", 10)]
    [CategoryOrder("Fit Line", 11)]
    [CategoryOrder("Filter", 12)]
    [CategoryOrder("Compatibility", 98)]
    [CategoryOrder("Draw", 99)]
    [System.Xml.Serialization.XmlRoot("CPropertyLineGuage")]
    public class LineGaugeProperty : OpenCvPropertyBase, IOpenCvPropertyLineGauge, IOpenCvConfigurableProperty<LineGaugeProperty>
    {        
        [PropertyOrder(0)]
        [Browsable(true)]
        [CategoryAttribute("Edge"), DescriptionAttribute("엣지 검출 타입을 결정합니다."), DisplayNameAttribute("Polarity")]
        public PROJECTION_POLARITY PRJ_PORALITY { get; set; } = PROJECTION_POLARITY.BTOW;

        [Browsable(false)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        [System.Xml.Serialization.XmlIgnore]
        public PROJECTION_POLARITY PRJ_POLARITY
        {
            get => PRJ_PORALITY;
            set => PRJ_PORALITY = value;
        }

        [PropertyOrder(1)]
        [Browsable(true)]
        [CategoryAttribute("Edge"), DescriptionAttribute("엣지 검출 방향을 결정합니다."), DisplayNameAttribute("Direction")]        
        public PROJECTION_DIR PRJ_DIR { get; set; } = PROJECTION_DIR.X_LTOR;

        [PropertyOrder(2)]
        [Browsable(true)]
        [PropertyEditor(typeof(WpgSliderEditor))]
        [NumberRange(0, 255, 1, 0)]
        [CategoryAttribute("Edge"), DescriptionAttribute("현재 픽셀과 이전 픽셀의 밝기 차이 기준입니다. 값이 30이면 차이가 30에 이른 위치를 Edge로 판단합니다."), DisplayNameAttribute("Contrast")]
        public double CONTRAST { get; set; } = 30;

        [PropertyOrder(3)]
        [Browsable(true)]
        [PropertyEditor(typeof(WpgSliderEditor))]
        [NumberRange(1, 50, 1, 0)]
        [CategoryAttribute("Edge"), DescriptionAttribute("연속 조건입니다. 값이 10이면 Contrast 차이가 10픽셀 연속으로 날 때 Edge로 판단합니다."), DisplayNameAttribute("Thickness")]        
        public double THICKNESS { get; set; } = 5;

        [PropertyOrder(4)]
        [Browsable(true)]
        [PropertyEditor(typeof(WpgSliderEditor))]
        [NumberRange(1, 100, 1, 0)]
        [CategoryAttribute("Edge"), DescriptionAttribute("Edge를 찾는 간격입니다. 값이 10이면 10픽셀마다 Edge를 찾습니다."), DisplayNameAttribute("Sampling step")]
        public double SAMPLING_STEP { get; set; } = 10;

        [PropertyOrder(0)]
        [Browsable(true)]
        [CategoryAttribute("Scan Line"), DescriptionAttribute("스캔 라인 생성 방향을 결정합니다."), DisplayNameAttribute("Scan direction")]
        public PROJECTION_DIR VER_PRJ_DIR { get; set; } = PROJECTION_DIR.X_LTOR;

        [PropertyOrder(1)]
        [Browsable(true)]
        [PropertyEditor(typeof(WpgSliderEditor))]
        [NumberRange(1, 100, 1, 0)]
        [CategoryAttribute("Scan Line"), DescriptionAttribute("스캔 라인 생성 간격을 결정합니다. 값이 10이면 10개 포인트 간격으로 스캔 라인을 생성합니다."), DisplayNameAttribute("Scan interval")]
        public int POINT_RANGE { get; set; } = 10;

        [RefreshProperties(RefreshProperties.All)]
        [PropertyOrder(2)]
        [Browsable(true)]
        [CategoryAttribute("Scan Line"), DescriptionAttribute("켜면 지정한 각도로 스캔 라인을 만듭니다."), DisplayNameAttribute("Use scan angle")]
        public bool USE_MANUAL_ANGLE { get; set; }

        [PropertyOrder(3)]
        [Browsable(true)]
        [PropertyEditor(typeof(WpgSliderEditor))]
        [NumberRange(-180, 180, 1, 0)]
        [CategoryAttribute("Scan Line"), DescriptionAttribute("스캔 라인을 생성할 각도입니다."), DisplayNameAttribute("Scan angle")]
        public double MANUAL_ANGLE_VALUE { get; set; } = 0;

        [PropertyOrder(0)]
        [Browsable(true)]
        [CategoryAttribute("Fit Line"), DescriptionAttribute("켜면 Fitting Line의 길이를 늘립니다."), DisplayNameAttribute("Extend fit line")]
        public bool USE_EXTEND_FIT_LINE { get; set; } = false;

        [PropertyOrder(1)]
        [Browsable(true)]
        [PropertyEditor(typeof(WpgSliderEditor))]
        [NumberRange(0, 1000, 10, 0)]
        [CategoryAttribute("Fit Line"), DescriptionAttribute("해당 값(pixel)만큼 Fitting Line에 길이를 늘립니다. "), DisplayNameAttribute("Extend length")]
        public int EXTEND_FIT_LINE_VALUE { get; set; } = 100;

        [PropertyOrder(2)]
        [Browsable(true)]
        [PropertyGridCompatibilityReadOnly]
        [PropertyEditor(typeof(WpgSliderEditor))]
        [NumberRange(0, 255, 1, 0)]
        [CategoryAttribute("Compatibility"), DescriptionAttribute("Stored for Recipe/Preset compatibility. The current LineGauge runtime does not consume this value."), DisplayNameAttribute("Compatibility (inactive) · Average diff")]
        public double AVERAGE_Diff { get; set; } = 100;

        [PropertyOrder(0)]
        [Browsable(true)]
        [PropertyGridCompatibilityReadOnly]
        [CategoryAttribute("Compatibility"), DescriptionAttribute("Stored for Recipe/Preset compatibility. The current LineGauge runtime does not enable an average filter."), DisplayNameAttribute("Compatibility (inactive) · Average filter")]
        public bool USE_AVERAGE_FILTER { get; set; } = false;

        [PropertyOrder(1)]
        [Browsable(true)]
        [PropertyGridCompatibilityReadOnly]
        [CategoryAttribute("Compatibility"), DescriptionAttribute("Stored for Recipe/Preset compatibility. The current LineGauge runtime does not consume this X/Y selection."), DisplayNameAttribute("Compatibility (inactive) · Average axis")]
        public AVERAGE_FILTER_TYPES AVERAGE_FILTER_TYPE { get; set; } = AVERAGE_FILTER_TYPES.Y;

        public enum AVERAGE_FILTER_TYPES
        {
            X,
            Y
        }

        [PropertyOrder(0)]
        [Browsable(true)]
        [PropertyGridCompatibilityReadOnly]
        [CategoryAttribute("Compatibility"), DescriptionAttribute("Legacy bitmap Draw value. Current WPF Preview and Pipeline Review retain scan evidence."), DisplayNameAttribute("Legacy draw · Scan line")]
        public bool SHOW_VERTICAL_LINE { get; set; } = true;

        [PropertyOrder(1)]
        [Browsable(true)]
        [PropertyGridCompatibilityReadOnly]
        [CategoryAttribute("Compatibility"), DescriptionAttribute("Legacy bitmap Draw value. Current WPF Preview and Pipeline Review retain detected-edge evidence."), DisplayNameAttribute("Legacy draw · Edge")]
        public bool SHOW_EDGE { get; set; } = true;

        [PropertyOrder(2)]
        [Browsable(true)]
        [PropertyGridCompatibilityReadOnly]
        [CategoryAttribute("Compatibility"), DescriptionAttribute("Legacy bitmap Draw value. The current WPF/Pipeline overlay contract does not consume it."), DisplayNameAttribute("Legacy draw · Contour")]
        public bool SHOW_CONTOUR { get; set; } = true;

        [PropertyOrder(3)]
        [Browsable(true)]
        [PropertyGridCompatibilityReadOnly]
        [CategoryAttribute("Compatibility"), DescriptionAttribute("Legacy bitmap Draw value. Current WPF Preview and Pipeline Review retain fitted-line evidence."), DisplayNameAttribute("Legacy draw · Fit line")]
        public bool SHOW_FITLINE { get; set; } = true;

        // 이진화는 끈 상태로 만듭니다. 임계값 0으로 이진화하면 밝기 변화가 사라져 에지를 찾지 못합니다
        // (자세한 이유는 BlobProperty 생성자 설명 참고).
        public LineGaugeProperty() : base() { USE_THRESHOLD = false; }
        public LineGaugeProperty(string strName) : base(strName) { USE_THRESHOLD = false; }

        public LineGaugeProperty DeepCopy() => (LineGaugeProperty)this.MemberwiseClone();        

        public LineGaugeProperty LoadConfig(string RecipeName)
        {
            return LoadConfigFile<LineGaugeProperty>(RecipeName);
        }

        public LineGaugeProperty LoadTestConfig(string path)
        {
            return LoadTestConfigFile<LineGaugeProperty>(path);
        }
    }
}
