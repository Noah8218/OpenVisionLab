using System.ComponentModel;
using System.Windows.Controls.WpfPropertyGrid;
using OpenVisionLab.Vision._1._Tools.OpenCV;
using OpenVisionLab.Vision2D;
using OpenVisionLab.Vision2D.Property;
using static OpenVisionLab.PropertyGridEditorFactory;

namespace OpenVisionLab
{
    [CategoryOrder("Mean", 6)]
    [System.Xml.Serialization.XmlRoot("CPropertyMean")]
    public class MeanProperty : OpenCvPropertyBase, IOpenCVPropertyMean, IOpenCvConfigurableProperty<MeanProperty>
    {        
        [PropertyOrder(1)]
        [Browsable(true)]
        [CategoryAttribute("Mean"), DescriptionAttribute(""), DisplayNameAttribute("Max mean")]
        public int MEAN_MAX { get; set; } = 240;

        [PropertyOrder(0)]
        [PropertyEditor(typeof(WpgRangeEditor))]
        [RangeEditor(0, 255, 1, 0, nameof(MEAN_MIN), nameof(MEAN_MAX))]
        [CategoryAttribute("Mean"), DescriptionAttribute("Mean 판정에 사용할 최소 GV 값입니다."), DisplayNameAttribute("Min mean")]
        public int MEAN_MIN { get; set; } = 100;

        [PropertyOrder(2)]
        [CategoryAttribute("Mean"), DescriptionAttribute(""), DisplayNameAttribute("Mean type")]
        public MeanType MEAN_TYPES { get; set; } = MeanType.Mean;
        
        // 기본은 이미지 전체 검사입니다. 이유는 BlobProperty 생성자의 설명과 같습니다.
        // 평균 밝기 편집기에는 이진화 항목이 없어 사용자가 끌 수 없습니다. 공통 기본값(USE_THRESHOLD=true, 임계값 0)을 그대로 두면
        // 0보다 밝은 화소가 모두 255가 된 영상의 평균을 재므로, 원본 밝기를 재도록 이진화를 끕니다(공개 예제의 평균 밝기 단계도 모두 꺼져 있음).
        public MeanProperty(string strName) { NAME = strName; USE_ROI = false; USE_THRESHOLD = false; }
        public MeanProperty() { USE_ROI = false; USE_THRESHOLD = false; }

        public MeanProperty DeepCopy() => (MeanProperty)this.MemberwiseClone();
    
        #region CONFIG BY XML              
        public MeanProperty LoadConfig(string RecipeName)
        {
            return LoadConfigFile<MeanProperty>(RecipeName);
        }

        public MeanProperty LoadTestConfig(string path)
        {
            return LoadTestConfigFile<MeanProperty>(path);
        }
        #endregion

    }
}
