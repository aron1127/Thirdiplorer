using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using Thirdiplorer.Common;
using Thirdiplorer.Services.Abstractions;

namespace Thirdiplorer.Services.Shell
{
    /// <summary>
    /// <see cref="IClipboardService"/>를 WPF 클립보드로 구현한다. UI 스레드(STA)에서만 부른다.
    ///
    /// 파일은 탐색기와 같은 두 형식으로 올린다: 경로 목록(FileDrop)과, 복사인지 잘라내기인지를 적은
    /// "Preferred DropEffect"(4바이트 정수 — 1 복사, 2 이동).
    ///
    /// 클립보드가 "이 앱이 마지막으로 본 뒤로 바뀌었는지"는 Windows가 세는 클립보드 순번으로 안다.
    /// 내용을 비교하지 않으므로, 대기 목록에서 줄을 빼는 등 앱 안에서 일어난 일과 어긋나지 않는다.
    /// </summary>
    public sealed class ClipboardService : IClipboardService
    {
        private const string DropEffectFormat = "Preferred DropEffect";
        private const int DropEffectCopy = 1;
        private const int DropEffectMove = 2;

        /// <summary>이 앱이 마지막으로 올리거나 꺼냈을 때의 클립보드 순번. 아직 본 적이 없으면 null.</summary>
        private uint? _seenSequence;

        public bool TrySetText(string text)
        {
            try
            {
                Clipboard.SetText(text);

                return true;
            }
            catch (ExternalException ex)
            {
                AppLog.Warn(ex);

                return false;
            }
        }

        public bool TrySetFiles(IReadOnlyList<string> paths, bool move)
        {
            bool ok = false;

            try
            {
                StringCollection list = new StringCollection();

                foreach (string path in paths)
                {
                    list.Add(path);
                }

                DataObject data = new DataObject();
                data.SetFileDropList(list);
                data.SetData(DropEffectFormat, new MemoryStream(BitConverter.GetBytes(move ? DropEffectMove : DropEffectCopy)));

                // copy: true — 앱을 끈 뒤에도 클립보드에 남는다.
                Clipboard.SetDataObject(data, true);
                ok = true;
            }
            catch (ExternalException ex)
            {
                AppLog.Warn(ex);
            }

            _seenSequence = GetClipboardSequenceNumber();

            return ok;
        }

        public ClipboardFiles? TakeForeignFiles()
        {
            uint sequence = GetClipboardSequenceNumber();

            if (_seenSequence == sequence)
                return null;

            try
            {
                if (!Clipboard.ContainsFileDropList())
                    return null;

                List<string> paths = new List<string>();

                foreach (string? path in Clipboard.GetFileDropList())
                {
                    if (!string.IsNullOrEmpty(path))
                        paths.Add(path);
                }

                bool move = ReadDropEffect(Clipboard.GetData(DropEffectFormat)) == DropEffectMove;

                _seenSequence = sequence;

                return paths.Count > 0 ? new ClipboardFiles(paths, move) : null;
            }
            catch (ExternalException ex)
            {
                // 다른 프로그램이 클립보드를 붙들고 있다. 다음에 다시 본다.
                AppLog.Warn(ex);

                return null;
            }
        }

        public void ClearFiles()
        {
            try
            {
                if (_seenSequence != GetClipboardSequenceNumber() || !Clipboard.ContainsFileDropList())
                    return;

                Clipboard.Clear();
                _seenSequence = GetClipboardSequenceNumber();
            }
            catch (ExternalException ex)
            {
                AppLog.Warn(ex);
            }
        }

        /// <summary>"Preferred DropEffect"의 값. 탐색기는 잘라내기에 2(이동), 복사에 5(복사 | 연결)를 적는다. 없으면 복사로 본다.</summary>
        private static int ReadDropEffect(object? data)
        {
            if (!(data is MemoryStream stream))
                return DropEffectCopy;

            byte[] bytes = new byte[4];
            stream.Position = 0;

            if (stream.Read(bytes, 0, bytes.Length) < bytes.Length)
                return DropEffectCopy;

            return (BitConverter.ToInt32(bytes, 0) & DropEffectMove) != 0 ? DropEffectMove : DropEffectCopy;
        }

        [DllImport("user32.dll")]
        private static extern uint GetClipboardSequenceNumber();
    }
}
