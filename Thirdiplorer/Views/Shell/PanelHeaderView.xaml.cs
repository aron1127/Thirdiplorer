using System.Windows;
using System.Windows.Controls;

namespace Thirdiplorer.Views.Shell
{
    /// <summary>패널 머리글 띠. 문구(<see cref="Title"/>)만 받는다.</summary>
    public partial class PanelHeaderView : UserControl
    {
        /// <summary>띠 가운데에 쓸 문구. 바뀌는 자리는 바인딩으로 넘긴다(예: FTP 목록의 폴더 이름).</summary>
        public static readonly DependencyProperty TitleProperty =
            DependencyProperty.Register(nameof(Title), typeof(string), typeof(PanelHeaderView), new PropertyMetadata(string.Empty));

        public PanelHeaderView()
        {
            InitializeComponent();
        }

        public string Title
        {
            get { return (string)GetValue(TitleProperty); }
            set { SetValue(TitleProperty, value); }
        }
    }
}
