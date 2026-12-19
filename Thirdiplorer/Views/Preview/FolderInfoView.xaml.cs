using Thirdiplorer.Common;

namespace Thirdiplorer.Views.Preview
{
    /// <summary>폴더 바로 아래의 폴더 수·파일 수·파일 용량 합계를 보여준다.</summary>
    public partial class FolderInfoView : PreviewWindowBase
    {
        public FolderInfoView(string path, int folderCount, int fileCount, long totalBytes)
        {
            InitializeComponent();

            FolderCountText.Text = "Number of folders : " + folderCount;
            FileCountText.Text = "Number of files : " + fileCount;
            TotalSizeText.Text = "Total File Size : " + FileSizeFormatter.Format(totalBytes);
            PathText.Text = "Folder Path : " + path;
        }
    }
}
