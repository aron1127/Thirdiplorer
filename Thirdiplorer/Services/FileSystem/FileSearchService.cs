using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Thirdiplorer.Common;
using Thirdiplorer.Models;
using Thirdiplorer.Services.Abstractions;
using Thirdiplorer.Services.Settings;

namespace Thirdiplorer.Services.FileSystem
{
    /// <summary>
    /// 이름 검색. 파일과 폴더 이름을 모두 보고, 현재 폴더와 하위 폴더가 같은 일치 규칙을 쓴다.
    /// 무엇을 결과에 올릴지는 목록과 같은 <see cref="ListingRules"/>(숨김 · 폴더/파일 표시 · 확장자 필터)를 따르고,
    /// 숨긴 폴더 안으로는 설정이 꺼져 있으면 들어가지 않는다 — 목록에서 보이지 않는 곳의 결과가 섞이지 않게 한다.
    /// 설정은 시작할 때 한 번 떠 가므로, 훑는 도중에 설정이 바뀌어도 한 번의 검색은 같은 규칙으로 끝난다.
    /// </summary>
    public sealed class FileSearchService : IFileSearchService
    {
        /// <summary>하위 폴더 재귀의 최대 깊이. 정션 순환에 대한 2차 방어선이다.</summary>
        private const int MaxSearchDepth = 64;

        private readonly AppSettings _settings;

        public FileSearchService(AppSettings settings)
        {
            _settings = settings;
        }

        public Task<IReadOnlyList<FileListEntry>> SearchAsync(string directoryPath, string keyword, CancellationToken cancellationToken)
        {
            Options options = new Options(ListingRules.From(_settings), _settings.IncludeSubfolders, _settings.SearchMatch);

            return Task.Run<IReadOnlyList<FileListEntry>>(
                () => Search(directoryPath, keyword, options, cancellationToken), cancellationToken);
        }

        private static IReadOnlyList<FileListEntry> Search(string directoryPath, string keyword, Options options, CancellationToken cancellationToken)
        {
            List<FileListEntry> results = new List<FileListEntry>();

            if (string.IsNullOrEmpty(directoryPath) || !Directory.Exists(directoryPath))
                return results;

            Collect(new DirectoryInfo(directoryPath), keyword ?? string.Empty, options, results, 0, cancellationToken);

            return results;
        }

        private static void Collect(DirectoryInfo directory, string keyword, Options options, List<FileListEntry> results, int depth, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            ListingRules rules = options.Rules;
            FileInfo[] files = rules.Visibility == ListVisibility.FoldersOnly ? Array.Empty<FileInfo>() : ListingRules.GetFiles(directory);

            foreach (FileInfo file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!IsMatch(file.Name, keyword, options.Match) || !rules.AcceptsExtension(file.Extension))
                    continue;

                FileListEntry? entry = rules.TryCreateEntry(file);

                if (entry != null)
                    results.Add(entry);
            }

            foreach (DirectoryInfo child in ListingRules.GetDirectories(directory))
            {
                cancellationToken.ThrowIfCancellationRequested();

                // 읽을 수 없거나 설정상 보이지 않는 폴더는 결과에도 넣지 않고 안으로도 들어가지 않는다.
                if (!rules.IsVisible(child))
                    continue;

                // "파일만"이어도 폴더 안의 파일은 찾아야 하므로 폴더를 결과에서만 빼고 안으로는 들어간다.
                if (rules.Visibility != ListVisibility.FilesOnly && IsMatch(child.Name, keyword, options.Match))
                {
                    FileListEntry? entry = rules.TryCreateEntry(child);

                    if (entry != null)
                        results.Add(entry);
                }

                // 정션·심볼릭 링크는 자기 조상을 가리킬 수 있다. 따라 들어가면 재귀가 끝나지 않는다.
                if (options.IncludeSubfolders && depth < MaxSearchDepth && !DirectoryLinks.IsReparsePoint(child.FullName))
                    Collect(child, keyword, options, results, depth + 1, cancellationToken);
            }
        }

        /// <summary>
        /// 이름이 검색어에 맞는지. 대소문자를 구분하지 않는다.
        /// 와일드카드 패턴을 쓰지 않으므로 검색어의 <c>*</c>·<c>?</c>도 글자 그대로 비교된다.
        /// </summary>
        private static bool IsMatch(string name, string keyword, SearchMatchMode mode)
        {
            if (mode == SearchMatchMode.Contains)
                return name.Contains(keyword, StringComparison.OrdinalIgnoreCase);

            return name.StartsWith(keyword, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>검색 한 번 동안 쓰는 설정 사본. 목록과 함께 쓰는 규칙에 검색만의 설정 둘을 더한다.</summary>
        private sealed class Options
        {
            public Options(ListingRules rules, bool includeSubfolders, SearchMatchMode match)
            {
                Rules = rules;
                IncludeSubfolders = includeSubfolders;
                Match = match;
            }

            public ListingRules Rules { get; }

            public bool IncludeSubfolders { get; }

            public SearchMatchMode Match { get; }
        }
    }
}
