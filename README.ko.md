# DesignerSandbox

[![NuGet](https://img.shields.io/nuget/v/DesignerSandbox.svg?label=nuget)](https://www.nuget.org/packages/DesignerSandbox/)
[![Downloads](https://img.shields.io/nuget/dt/DesignerSandbox.svg)](https://www.nuget.org/packages/DesignerSandbox/)
[![License: MIT](https://img.shields.io/badge/license-MIT-yellow.svg)](LICENSE)

[English](README.md) | **한국어**

WPF `CustomControl`의 테마 XAML을 Blend나 Visual Studio 디자이너에서 `UserControl`처럼 편집할 수 있게 해줍니다. 빌드 시 자동으로 `ResourceDictionary`로 변환되므로 런타임 동작은 그대로입니다.

## 배경

`CustomControl`의 기본 외형은 `ResourceDictionary`에 정의됩니다 (보통 `Themes/Generic.xaml` 또는 `Themes/Units/*.xaml`). 문제는 Blend / VS의 XAML 디자이너가 **시각 루트**(`Window`, `UserControl`, `Page`)만 렌더할 수 있다는 점입니다. `ResourceDictionary`는 시각 루트가 없어서 테마 파일을 열어도 빈 화면만 나오고, 결국 스타일을 **앱을 실행해 봐야만** 확인할 수 있습니다.

## 해결 방식

테마 파일을 `UserControl`로 작성합니다. 디자이너가 이를 WYSIWYG으로 렌더합니다. MSBuild Task가 `BeforeTargets="MarkupCompilePass1"`에 훅을 걸어, 빌드 시 `UserControl` 래퍼를 벗겨내고 WPF 런타임이 기대하는 `ResourceDictionary`를 생성합니다. 컴파일러는 샌드박스 형식을 볼 일이 없습니다.

## 설치

```xml
<ItemGroup>
  <PackageReference Include="DesignerSandbox" Version="0.1.0" PrivateAssets="all" />
</ItemGroup>

<ItemGroup>
  <Page Update="Themes\Units\*.xaml">
    <Sandbox>true</Sandbox>
  </Page>
</ItemGroup>
```

요구사항: `<UseWPF>true</UseWPF>`, SDK-style csproj (.NET Framework 또는 .NET 5+).

## 작성 방식

**이전** — 디자이너에서 편집 불가:

```xml
<!-- Themes/Units/MyButton.xaml -->
<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                    xmlns:units="clr-namespace:MyApp.UI.Units">
    <Style TargetType="{x:Type units:MyButton}">
        ...
    </Style>
</ResourceDictionary>
```

**이후** — Blend / VS에서 WYSIWYG 렌더링:

```xml
<!-- Themes/Units/MyButton.xaml -->
<UserControl xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:d="http://schemas.microsoft.com/expression/blend/2008"
             xmlns:mc="http://schemas.openxmlformats.org/markup-compatibility/2006"
             xmlns:units="clr-namespace:MyApp.UI.Units"
             mc:Ignorable="d"
             Background="#202020"
             d:DesignWidth="200" d:DesignHeight="100">

    <UserControl.Resources>
        <Style TargetType="{x:Type units:MyButton}">
            ...
        </Style>
    </UserControl.Resources>

    <!-- 디자인 타임 미리보기; 빌드 시 제거됨 -->
    <units:MyButton HorizontalAlignment="Center" VerticalAlignment="Center" />
</UserControl>
```

기존 `Generic.xaml`의 `MergedDictionaries` 참조(`<ResourceDictionary Source=".../MyButton.xaml"/>`)는 그대로 동작합니다 — 컴파일된 어셈블리 내의 BAML 리소스 URI가 동일하기 때문.

## 작동 원리

1. `%(Sandbox) == true` 메타데이터가 있는 모든 `<Page>` 아이템을 읽습니다.
2. `UserControl`을 파싱하여 `<UserControl.Resources>`의 자식들을 새로운 `<ResourceDictionary>`로 추출합니다.
3. 디자인 타임 body와 `d:` / `mc:Ignorable` 네임스페이스는 제거하고, 나머지 xmlns(`units:`, `local:` 등)는 모두 보존합니다.
4. 변환된 XAML을 `$(IntermediateOutputPath)DesignerSandbox\`에 쓰고, `MarkupCompilePass1` 이전에 `<Page>` 아이템을 교체합니다.

원본 샌드박스 파일은 WPF 컴파일러가 소비하지 않으므로 `UserControl` 루트에 런타임 비용은 없습니다.

## 파일 단위 opt-in

`<Sandbox>true</Sandbox>` 메타데이터가 붙은 `<Page>` 아이템만 변환됩니다. 기존 `ResourceDictionary` 테마 파일은 그대로 빌드되므로 **한 파일씩 점진적 마이그레이션**이 가능합니다.

## 설정

| MSBuild 프로퍼티 | 기본값 | 용도 |
|---|---|---|
| `DesignerSandboxEnabled` | `true` | `false`로 설정 시 변환을 건너뜁니다 (빌드 이슈 디버깅 시 유용). |
| `DesignerSandboxIntermediateDir` | `$(IntermediateOutputPath)DesignerSandbox\` | 생성된 XAML이 쓰여지는 경로. |

## 제약사항

- 루트 엘리먼트의 `<Root.Resources>` 블록만 복사됩니다. 그 외 루트 레벨 마크업(예: `UserControl.Styles`)은 무시됩니다.
- Blend에서 `ControlTemplate`의 트리거와 정적 비주얼은 편집 가능하지만, 동적 `VisualState`는 Blend의 "Edit Template" 워크플로우를 따라야 합니다.
- 중간 BAML 파일이 `obj/` 아래에 샌드박스 파일의 절대 경로를 사용해 배치되어 디스크상 `obj/obj/...`로 중첩될 수 있습니다. 외관상 문제일 뿐 — 컴파일된 어셈블리 내 리소스 URI는 정상입니다.

## 라이선스

[MIT](LICENSE)
