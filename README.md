# Thirdiplorer

**English** · [한국어](README.ko.md)

**A file explorer for Windows, built with WPF.**
Browse folders, copy and move files through visible queues, manage files on an FTP server, and preview audio, images and text — all in one window.

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![Windows 10+](https://img.shields.io/badge/platform-Windows%2010%2B-0078D6)
![WPF](https://img.shields.io/badge/UI-WPF-5C2D91)
![License: MIT](https://img.shields.io/badge/license-MIT-green)

Thirdiplorer was created in 2017 by a single developer as a high-school entry in the software contest (공모 부문) of the Korea Olympiad in Informatics (한국정보올림피아드), where it won a **Silver Prize**.

> **Note** — The user interface is in Korean. Screen names that appear in English in the app (*Manager*, *Explorer*, *Sharing*, …) are written here as shown on screen.

![Explorer screen](docs/images/explorer.png)

## Features

The window has three screens.

### Explorer — everyday file work

- **Folder tree and file list** — Desktop, Downloads and every drive. Sortable columns with natural name order, Back / Forward / Up, and a path box that accepts relative paths and environment variables.
- **Visible copy and move queues** — stage items into *Copy State* / *Move State*, go anywhere, then paste. Transfers run in the background with progress and can be cancelled.
- **Works with Windows Explorer** — copy, cut, paste and drag-and-drop go both ways.
- **Search** by name in the current folder, optionally including subfolders.
- **Quick preview with <kbd>Space</kbd>** — audio with a waveform, images you can page through with <kbd>←</kbd> / <kbd>→</kbd>, text files and folder summaries.
- **Everyday tools** — TabBar favorites, rename, new folder, shortcuts, delete to the Recycle Bin (or permanently with <kbd>Shift</kbd>+<kbd>Del</kbd>), *Open with*, *Properties*.
- **Auto refresh** when other programs change the folder, keeping the selection.

### Manager — view options and locks

![Manager screen](docs/images/manager.png)

- Sort order, folders/files visibility, hidden items and an extension filter
- Search options: names that start with or contain the keyword, with or without subfolders
- Locks for file transfer, FTP transfer, right-click menus and the TabBar
- Background color and window opacity

### Sharing — FTP client

![Sharing screen](docs/images/sharing.png)

- Connect, browse, upload and download files and whole folders (by button or drag-and-drop), rename, delete, new folder
- Progress and cancellation; a cancelled or failed download never leaves a half-written file
- Plain FTP only (no FTPS / SFTP), so use it on networks you trust. The password is never stored.

The last folder, window layout, sort order, filters, theme and favorites are restored on the next start.

## Getting Started

Requires Windows 10 or later and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet run --project Thirdiplorer
```

## Structure

Thirdiplorer follows **MVVM**. Views bind to ViewModels, ViewModels call service interfaces (`Services/Abstractions`), and services do the work without showing any UI. Everything is wired in one place, `Infrastructure/ServiceRegistration.cs`.

```
Thirdiplorer.slnx
├─ Thirdiplorer/                        The application
│  ├─ Views/                            Windows and panels: Explorer, Manager, Sharing, dialogs, previews
│  ├─ ViewModels/                       Screen state and commands
│  ├─ Services/                         File system, FTP, media, navigation, settings, shell
│  ├─ Models/                           Plain data
│  ├─ Common/  Controls/  Converters/   Helpers, attached behaviors, XAML converters
│  ├─ Resources/  Assets/               Styles and icons
│  └─ Infrastructure/                   Composition root
├─ Thirdiplorer.Tests/                  xUnit tests
└─ docs/images/                         Screenshots
```

Built with .NET 10 / WPF, [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet), [Microsoft.Extensions.DependencyInjection](https://github.com/dotnet/runtime), [FluentFTP](https://github.com/robinrodricks/FluentFTP) and [CSCore](https://github.com/filoe/cscore).

## Acknowledgements

Thanks to the friends who helped along the way:

- [gmlwns2000](https://github.com/gmlwns2000) — KAIST (Korea Advanced Institute of Science and Technology)
- [k4ng](https://github.com/k4ng) — Purdue University

## License

Released under the [MIT License](LICENSE). Third-party libraries keep their own licenses.
