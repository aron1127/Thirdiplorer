using System.Runtime.CompilerServices;
using System.Windows;

// 버전·제품 정보는 Thirdiplorer.csproj에 있다. 여기에는 SDK가 만들어 주지 않는 특성만 둔다.

// 테마별 리소스 사전은 쓰지 않고, 제네릭 사전은 이 어셈블리 안에 있다.
[assembly: ThemeInfo(ResourceDictionaryLocation.None, ResourceDictionaryLocation.SourceAssembly)]

// 단위 테스트가 internal 도우미(크기 표시 · 경로 계산 등)를 직접 확인한다.
[assembly: InternalsVisibleTo("Thirdiplorer.Tests")]
