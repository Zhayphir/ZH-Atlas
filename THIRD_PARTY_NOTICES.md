# Third-party notices for ZH Atlas

Review date 2026-12-18. The first-party code proposal is in [LICENSE.md](LICENSE.md). [COPYING](COPYING) contains the GNU GPLv3 text. The release scripts copy the notice files from the restored NuGet packages into the portable and installed application under `licenses/`. Actual runtime and package versions are listed in `ZHAtlas.deps.json`. Build and test tools are separate from the program.

## Application components

| Component | Reviewed version | Terms and source |
| --- | --- | --- |
| CommunityToolkit.Mvvm | 8.4.2 | [MIT, .NET Foundation and contributors](https://www.nuget.org/packages/CommunityToolkit.Mvvm/8.4.2). Preserve License.md and ThirdPartyNotices.txt from the package. |
| SkiaSharp | 4.159.0 | [MIT, Microsoft](https://www.nuget.org/packages/SkiaSharp/4.159.0). Preserve LICENSE.txt. |
| SkiaSharp.NativeAssets.Win32 | 4.159.0 | [MIT, Microsoft](https://www.nuget.org/packages/SkiaSharp.NativeAssets.Win32/4.159.0). Preserve LICENSE.txt and THIRD-PARTY-NOTICES.txt including the individual graphics and image codec notices. |
| Microsoft.NETCore.App.Runtime.win-x64 | 10.0.16 | [.NET runtime](https://www.nuget.org/packages/Microsoft.NETCore.App.Runtime.win-x64/10.0.16). The Windows exceptions below apply. |
| Microsoft.WindowsDesktop.App.Runtime.win-x64 | 10.0.16 | [Windows Desktop including WPF](https://www.nuget.org/packages/Microsoft.WindowsDesktop.App.Runtime.win-x64/10.0.16). The Windows exceptions below apply. |

### Windows runtime

The restored runtime packs contain MIT license files. Microsoft also [identifies exceptions for Windows binaries](https://github.com/dotnet/core/blob/main/license-information-windows.md). The [.NET team's clarification for .NET 10](https://github.com/dotnet/runtime/issues/136407) points redistributors to that file despite the NuGet metadata.

- Where present, coreclr.dll, Microsoft.DiaSymReader.Native.amd64.dll, PresentationNative_cor3.dll, vcruntime140_cor3.dll and wpfgfx_cor3.dll fall under the [.NET Library License](https://dotnet.microsoft.com/en-us/dotnet_library_license.htm).
- D3DCompiler_47_cor3.dll falls under the [Windows SDK License](https://learn.microsoft.com/en-us/legal/windows-sdk/license).
- The remaining .NET files follow [Microsoft’s MIT license](https://github.com/dotnet/core/blob/main/LICENSE.TXT) and the notices for their respective components.

The Windows runtime remains separate, unmodified and distributed only with the application. Its binary components cannot be relicensed by ZH Entertainment. The proposed section 7 permission addresses linking on the application side. Verify Microsoft distribution conditions, notices and any required downstream terms with the exact build before a public release. A package declaring MIT alone is insufficient to settle that check.

## Installer, builds and tests

- [NSIS 3.13](https://sourceforge.net/projects/nsis/files/NSIS%203/3.13/) builds the per-user installer. The installer uses the zlib compressor. [NSIS licensing](https://nsis.sourceforge.io/License) and the supplied `licenses/NSIS.txt` cover the NSIS stub and included tools. The compiler itself stays in the ignored build cache.
- [xUnit 2.9.3](https://www.nuget.org/packages/xunit/2.9.3) and [the Visual Studio test adapter 3.1.5](https://www.nuget.org/packages/xunit.runner.visualstudio/3.1.5) use Apache-2.0. [Microsoft.NET.Test.Sdk 18.13.0](https://www.nuget.org/packages/Microsoft.NET.Test.Sdk/18.13.0) uses MIT. These tools run in development and CI.
- For background on permissive license compatibility, see the Free Software Foundation’s [GPLv3 guide](https://www.gnu.org/licenses/quick-guide-gplv3.html). This inventory records a technical review and open distribution checks.

## Artwork

See [the asset register](docs/ASSET_LICENSES.md), the per-item JSON catalogs in `assets/`, and [Kenney’s accompanying notice](assets/kenney-license.txt). Fonts supplied by Windows remain on the host. No graphic, code or resource library from Inkarnate is included. References to other products identify comparison material only.
