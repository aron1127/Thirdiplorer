# Thirdiplorer

[English](README.md) · **한국어**

**WPF로 만든 Windows 파일 탐색기입니다.**
폴더를 탐색하고, 눈에 보이는 대기 목록으로 파일을 복사 · 이동하고, FTP 서버의 파일을 다루고, 오디오 · 이미지 · 텍스트를 미리 봅니다 — 모두 창 하나에서 합니다.

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![Windows 10+](https://img.shields.io/badge/platform-Windows%2010%2B-0078D6)
![WPF](https://img.shields.io/badge/UI-WPF-5C2D91)
![License: MIT](https://img.shields.io/badge/license-MIT-green)

Thirdiplorer는 2017년 한국정보올림피아드 고등부 공모 부문 출품작으로 한 사람이 만들었고, **은상**을 받았습니다.

> **참고** — 앱 화면에 영어로 보이는 이름(*Manager*, *Explorer*, *Sharing* …)은 이 문서에서도 화면에 보이는 그대로 적었습니다.

![Explorer 화면](docs/images/explorer.png)

## 기능

창 하나에 화면이 셋 있습니다.

### Explorer — 평소 파일 작업

- **폴더 트리와 파일 목록** — 바탕 화면 · 다운로드 · 모든 드라이브. 열 머리글로 정렬하고 이름은 자연스러운 순서로 정렬합니다. 뒤로 / 앞으로 / 위로, 상대 경로와 환경 변수를 받는 경로란.
- **눈에 보이는 복사 · 이동 대기 목록** — 항목을 *Copy State* / *Move State*에 담고, 원하는 폴더로 가서 붙여넣습니다. 전송은 백그라운드에서 돌고, 진행률이 보이며 취소할 수 있습니다.
- **Windows 탐색기와 주고받기** — 복사 · 잘라내기 · 붙여넣기와 끌어다 놓기가 양쪽 모두 됩니다.
- **검색** — 지금 폴더에서 이름으로 찾고, 하위 폴더까지 포함할 수 있습니다.
- **<kbd>Space</kbd>로 바로 미리보기** — 파형이 보이는 오디오, <kbd>←</kbd> / <kbd>→</kbd>로 넘겨 보는 이미지, 텍스트 파일, 폴더 요약.
- **자주 쓰는 도구** — TabBar 즐겨찾기, 이름 바꾸기, 새 폴더, 바로 가기, 휴지통으로 삭제(<kbd>Shift</kbd>+<kbd>Del</kbd>는 완전히 삭제), "연결 프로그램", "속성".
- **자동 새로 고침** — 다른 프로그램이 폴더를 바꾸면 선택을 그대로 둔 채 목록에 나타납니다.

### Manager — 보기 설정과 잠금

![Manager 화면](docs/images/manager.png)

- 정렬, 폴더 · 파일 표시, 숨긴 항목, 확장자 필터
- 검색 설정: 검색어로 시작하는 이름 또는 검색어가 들어 있는 이름, 하위 폴더 포함 여부
- 잠금: 파일 전송, FTP 전송, 오른쪽 버튼 메뉴, TabBar 추가
- 배경색과 창 투명도

### Sharing — FTP 클라이언트

![Sharing 화면](docs/images/sharing.png)

- 접속, 탐색, 파일과 폴더 통째로 올리기 · 내려받기(버튼 또는 끌어다 놓기), 이름 바꾸기, 삭제, 새 폴더
- 진행률과 취소. 내려받기가 취소되거나 실패해도 반쪽 파일이 남지 않습니다.
- 평문 FTP만 됩니다(FTPS / SFTP 없음). 믿을 수 있는 네트워크에서 쓰세요. 비밀번호는 저장하지 않습니다.

마지막 폴더, 창 배치, 정렬, 필터, 배경, 즐겨찾기는 다음 실행 때 되돌아옵니다.

## 시작하기

Windows 10 이상과 [.NET 10 SDK](https://dotnet.microsoft.com/download)가 필요합니다.

```powershell
dotnet run --project Thirdiplorer
```

## 구조

Thirdiplorer는 **MVVM** 구조입니다. View는 ViewModel에 바인딩하고, ViewModel은 서비스 인터페이스(`Services/Abstractions`)를 부르며, 서비스는 화면을 띄우지 않고 일만 합니다. 조립은 `Infrastructure/ServiceRegistration.cs` 한 곳에서 합니다.

```
Thirdiplorer.slnx
├─ Thirdiplorer/                        앱
│  ├─ Views/                            창과 패널: Explorer, Manager, Sharing, 안내창, 미리보기
│  ├─ ViewModels/                       화면 상태와 명령
│  ├─ Services/                         파일 시스템, FTP, 미디어, 이동, 설정, 셸
│  ├─ Models/                           데이터
│  ├─ Common/  Controls/  Converters/   도우미, 붙임 동작, XAML 값 변환기
│  ├─ Resources/  Assets/               스타일과 아이콘
│  └─ Infrastructure/                   컴포지션 루트
├─ Thirdiplorer.Tests/                  xUnit 테스트
└─ docs/images/                         스크린샷
```

사용한 것: .NET 10 / WPF, [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet), [Microsoft.Extensions.DependencyInjection](https://github.com/dotnet/runtime), [FluentFTP](https://github.com/robinrodricks/FluentFTP), [CSCore](https://github.com/filoe/cscore).

## 도움을 주신 분들

도움을 준 친구들에게 고마움을 전합니다.

- [gmlwns2000](https://github.com/gmlwns2000) — KAIST (Korea Advanced Institute of Science and Technology)
- [k4ng](https://github.com/k4ng) — Purdue University

## 라이선스

[MIT 라이선스](LICENSE)로 배포합니다. 서드파티 라이브러리는 각자의 라이선스를 따릅니다.
