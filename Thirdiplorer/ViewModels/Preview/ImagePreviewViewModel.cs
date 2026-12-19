using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using Thirdiplorer.Common;
using Thirdiplorer.Services.Media;

namespace Thirdiplorer.ViewModels.Preview
{
    /// <summary>
    /// 그림 보기 창. 같은 목록에 있던 그림들을 ←/→로 넘겨 본다(끝에서 처음으로 돌아간다).
    ///
    /// 그림을 읽는 일은 밖에서 받은 함수가 한다 — 창 크기와 화면 배율을 아는 쪽이 만들어 넘기고,
    /// 테스트는 파일 없이 넘기는 논리만 볼 수 있다.
    /// </summary>
    public sealed partial class ImagePreviewViewModel : ObservableObject
    {
        private readonly IReadOnlyList<string> _paths;
        private readonly Func<string, Task<LoadedImage>> _load;

        private int _index;

        /// <summary>
        /// 넘길 때마다 올린다. 빠르게 여러 번 넘기면 앞서 읽기 시작한 그림이 나중에 도착할 수 있는데,
        /// 그때 번호가 다르면 버린다 — 버리지 않으면 지나간 그림이 지금 그림을 덮는다.
        /// </summary>
        private int _version;

        /// <summary>지금 보이는 그림. 읽지 못했으면 null이고 사유는 <see cref="Caption"/>에 적힌다.</summary>
        [ObservableProperty]
        private LoadedImage? _image;

        /// <summary>창 아래의 설명("이름 · 3/12"). 그림이 하나뿐이면 이름만이다.</summary>
        [ObservableProperty]
        private string _caption = string.Empty;

        /// <param name="paths">넘겨 볼 그림들의 경로(목록에 보이던 순서). 하나 이상이어야 한다.</param>
        /// <param name="index">처음 보일 그림의 자리.</param>
        /// <param name="first">이미 읽어 둔 처음 그림.</param>
        /// <param name="load">경로의 그림을 읽는 함수. 읽지 못하면 예외를 던진다.</param>
        public ImagePreviewViewModel(IReadOnlyList<string> paths, int index, LoadedImage first, Func<string, Task<LoadedImage>> load)
        {
            if (paths.Count == 0)
                throw new ArgumentException("그림이 하나 이상 있어야 합니다.", nameof(paths));

            _paths = paths;
            _index = Math.Clamp(index, 0, paths.Count - 1);
            _load = load;
            _image = first;
            _caption = DescribeCurrent(null);
        }

        /// <summary>지금 보이는(또는 읽는 중인) 그림의 경로.</summary>
        public string CurrentPath
        {
            get { return _paths[_index]; }
        }

        /// <summary>다음 그림(→). 마지막에서는 처음으로 돌아간다.</summary>
        public Task ShowNextAsync()
        {
            return MoveAsync(1);
        }

        /// <summary>앞 그림(←). 처음에서는 마지막으로 돌아간다.</summary>
        public Task ShowPreviousAsync()
        {
            return MoveAsync(-1);
        }

        private async Task MoveAsync(int step)
        {
            if (_paths.Count < 2)
                return;

            _index = (_index + step + _paths.Count) % _paths.Count;

            int version = ++_version;

            // 큰 사진은 읽는 데 시간이 걸린다. 눌린 것이 보이도록 설명부터 바꾼다.
            Caption = DescribeCurrent(null);

            LoadedImage? image = null;

            try
            {
                image = await _load(_paths[_index]);
            }
            catch (Exception ex)
            {
                // 손상된 그림이거나 목록을 읽은 뒤 지워진 파일. 창은 그대로 두고 설명으로 알린다 — 다음 그림으로 넘어갈 수 있어야 한다.
                AppLog.Warn(ex);
            }

            if (version != _version)
                return;

            Image = image;

            if (image == null)
                Caption = DescribeCurrent("열 수 없는 그림입니다");
        }

        private string DescribeCurrent(string? problem)
        {
            string text = Path.GetFileName(_paths[_index]);

            if (_paths.Count > 1)
                text = string.Format("{0} · {1}/{2}", text, _index + 1, _paths.Count);

            return problem == null ? text : text + " — " + problem;
        }
    }
}
