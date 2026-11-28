using System.ComponentModel;
using System.Windows.Controls.WpfPropertyGrid;
using OpenVisionLab.Vision._1._Tools.OpenCV;
using OpenVisionLab.Vision2D.Blob;
using OpenVisionLab.Vision2D.Property;
using static OpenVisionLab.PropertyGridEditorFactory;

namespace OpenVisionLab
{
    [CategoryOrder("Blob Parameter", 6)]
    [System.Xml.Serialization.XmlRoot("CPropertyBlob")]
    public class BlobProperty : OpenCvPropertyBase, IOpenCVPropertyBlob, IVisionObjectFilterProperty, IOpenCvConfigurableProperty<BlobProperty>
    {
        [PropertyOrder(1)]
        [Browsable(true)]
        [PropertyEditor(typeof(WpgRangeEditor))]
        [RangeEditor(0, 1000000, 100, 0, nameof(MIN_AREA), nameof(MAX_AREA))]
        [CategoryAttribute("Blob Parameter"), DescriptionAttribute("Blob으로 인정할 Area(가로*세로) 최소 사이즈입니다."), DisplayNameAttribute("Min area")]
        public  int MIN_AREA { get; set; } = 200;

        [PropertyOrder(2)]
        [Browsable(true)]
        [CategoryAttribute("Blob Parameter"), DescriptionAttribute("Area(가로*세로) 최대값입니다. 이보다 큰 Blob은 결과에서 제외합니다."), DisplayNameAttribute("Max area")]
        public int MAX_AREA { get; set; } = 1000000;

        [PropertyOrder(3)]
        [Browsable(true)]
        [PropertyEditor(typeof(WpgRangeEditor))]
        [RangeEditor(0, 1000000, 10, 0, nameof(MIN_WIDTH), nameof(MAX_WIDTH))]
        [CategoryAttribute("Blob Parameter"), DescriptionAttribute("개별 Blob의 축 정렬 바운딩 박스 최소 폭(px)입니다."), DisplayNameAttribute("Min bounding width")]
        public int MIN_WIDTH { get; set; } = 0;

        [PropertyOrder(4)]
        [Browsable(true)]
        [CategoryAttribute("Blob Parameter"), DescriptionAttribute("개별 Blob의 축 정렬 바운딩 박스 최대 폭(px)입니다."), DisplayNameAttribute("Max bounding width")]
        public int MAX_WIDTH { get; set; } = 1000000;

        [PropertyOrder(5)]
        [Browsable(true)]
        [PropertyEditor(typeof(WpgRangeEditor))]
        [RangeEditor(0, 1000000, 10, 0, nameof(MIN_HEIGHT), nameof(MAX_HEIGHT))]
        [CategoryAttribute("Blob Parameter"), DescriptionAttribute("개별 Blob의 축 정렬 바운딩 박스 최소 높이(px)입니다."), DisplayNameAttribute("Min bounding height")]
        public int MIN_HEIGHT { get; set; } = 0;

        [PropertyOrder(6)]
        [Browsable(true)]
        [CategoryAttribute("Blob Parameter"), DescriptionAttribute("개별 Blob의 축 정렬 바운딩 박스 최대 높이(px)입니다."), DisplayNameAttribute("Max bounding height")]
        public int MAX_HEIGHT { get; set; } = 1000000;

        // 기본은 이미지 전체 검사입니다. 공통 기본값(ROI 사용 켬 + ROI 미지정)은 툴 실행에서는 전체 이미지로
        // 돌지만 Pipeline 검증에서는 오류라서, 새 Blob을 기본값 그대로 추가하면 Pipeline 실행이 막혔습니다.
        // 저장된 XML에 USE_ROI가 있으면 역직렬화 때 그 값으로 덮어씁니다.
        // 이진화도 끈 상태로 만듭니다. 공통 기본값(USE_THRESHOLD=true, 임계값 0)을 그대로 두면 0보다 밝은 화소가
        // 모두 255가 되어 이미지 전체가 객체 1개로 잡힙니다. 앱이 저장한 단계와 설정 XML에는 USE_THRESHOLD가 항상
        // 들어가므로 기존 레시피는 저장된 값으로 실행됩니다. 패턴 매칭·라인 게이지·컨투어·특징점 매칭도 같은 이유로 끕니다.
        public BlobProperty(string strName)
        {
            NAME = strName;
            USE_ROI = false;
            USE_THRESHOLD = false;
        }

        public BlobProperty()
        {
            USE_ROI = false;
            USE_THRESHOLD = false;
        }
    
        public BlobProperty DeepCopy() => (BlobProperty)this.MemberwiseClone();
        
        public BlobProperty LoadConfig(string RecipeName)
        {
            return LoadConfigFile<BlobProperty>(RecipeName);
        }

        public BlobProperty LoadTestConfig(string path)
        {
            return LoadTestConfigFile<BlobProperty>(path);
        }
    }
}
