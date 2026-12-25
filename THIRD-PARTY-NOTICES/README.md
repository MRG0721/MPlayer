# Third-Party Notices

This directory lists the third-party software used by MPlayer and preserves
the license and notice texts distributed with the NuGet packages and
self-contained runtime packs used by the current project.

The original portions of MPlayer source code are licensed under Apache-2.0.
The notices in this directory do not relicense any Microsoft or other
third-party component under Apache-2.0. Each component remains subject to its
own terms.

## Direct dependencies

| Component | Version | Role | License / notice |
|---|---:|---|---|
| Microsoft.WindowsAppSDK | 2.7.2 | WinUI runtime and application framework; redistributed in the self-contained output | `Microsoft.WindowsAppSDK-2.7.2-license.txt`; `Microsoft.WindowsAppSDK-2.7.2-NOTICE.txt` |
| Microsoft.Windows.SDK.BuildTools | 10.0.28000.3231 | Build-time Windows SDK tools | Microsoft Windows SDK license, <https://aka.ms/WinSDKLicenseURL>; package contains no local license text |

## Windows App SDK component packages

The aggregate `Microsoft.WindowsAppSDK` package brings the following component
packages at version `2.7.2`. They share the Microsoft Windows App SDK license
terms preserved in `Microsoft.WindowsAppSDK-2.7.2-license.txt`.

| Package | Additional local notice |
|---|---|
| Microsoft.WindowsAppSDK.AI | Covered by the aggregate package notice |
| Microsoft.WindowsAppSDK.Base | Covered by the aggregate package notice |
| Microsoft.WindowsAppSDK.DWrite | Covered by the aggregate package notice |
| Microsoft.WindowsAppSDK.Foundation | Covered by the aggregate package notice |
| Microsoft.WindowsAppSDK.InteractiveExperiences | Covered by the aggregate package notice |
| Microsoft.WindowsAppSDK.ML | `Microsoft.WindowsAppSDK.ML-2.7.2-license.txt` |
| Microsoft.WindowsAppSDK.Runtime | Covered by the aggregate package notice |
| Microsoft.WindowsAppSDK.Search | Covered by the aggregate package notice |
| Microsoft.WindowsAppSDK.Widgets | Covered by the aggregate package notice |
| Microsoft.WindowsAppSDK.WinUI | `Microsoft.WindowsAppSDK.WinUI-2.7.2-NOTICE.txt` |

## Transitive runtime and build packages

| Component | Version | Role | License / notice |
|---|---:|---|---|
| Microsoft.NETCore.App.Runtime.win-x64 | 11.0.1 | .NET 11 runtime redistributed in self-contained portable builds | `Microsoft.NETCore.App.Runtime.win-x64-11.0.1-LICENSE.txt`; `Microsoft.NETCore.App.Runtime.win-x64-11.0.1-THIRD-PARTY-NOTICES.txt` |
| Microsoft.Windows.AI.MachineLearning | 2.5.103 | Windows ML Runtime redistributed transitively by Windows App SDK | `Microsoft.Windows.AI.MachineLearning-2.5.103-license.txt`; `Microsoft.Windows.AI.MachineLearning-2.5.103-ThirdPartyNotices.txt` |
| Microsoft.Web.WebView2 | 1.0.3719.77 | Transitive Windows App SDK / WinUI package; WebView is not used by MPlayer source, but loader/projection files can appear in output | `Microsoft.Web.WebView2-1.0.3719.77-LICENSE.txt`; `Microsoft.Web.WebView2-1.0.3719.77-NOTICE.txt` |
| System.Numerics.Tensors | 9.0.0 | Transitive .NET package redistributed in output | `System.Numerics.Tensors-9.0.0-LICENSE.txt`; `System.Numerics.Tensors-9.0.0-THIRD-PARTY-NOTICES.txt` |
| Microsoft.Windows.SDK.BuildTools.MSIX | 1.7.251221100 | Build-time Windows SDK/MSIX tooling | `Microsoft.Windows.SDK.BuildTools.MSIX-1.7.251221100-sdk_license.txt`; `Microsoft.Windows.SDK.BuildTools.MSIX-1.7.251221100-NOTICE.txt` |
| Microsoft.Windows.SDK.NET.Ref | 10.0.26100.87 | Windows SDK .NET targeting/reference projection | Microsoft Windows SDK license, <https://aka.ms/WinSDKLicenseURL>; package contains no local license text |

## Self-contained .NET runtime

Portable self-contained builds redistribute `Microsoft.NETCore.App.Runtime.win-x64`
version `11.0.1`. The runtime is MIT licensed, and its third-party notices are
preserved in `Microsoft.NETCore.App.Runtime.win-x64-11.0.1-LICENSE.txt` and
`Microsoft.NETCore.App.Runtime.win-x64-11.0.1-THIRD-PARTY-NOTICES.txt`.

## Microsoft Windows App SDK redistribution requirements

The preserved Microsoft Windows App SDK license allows binplaced distributable
files to accompany applications, including self-contained deployment, subject
to its conditions. Section 3 includes requirements concerning primary
application functionality, end-user/distributor terms, indemnity, preservation
of notices, and restrictions on subjecting Microsoft distributable code to
incompatible source-disclosure or modification terms.

Including these files in a release is an attribution and notice measure. It
does not replace the distributor's independent obligation to review and comply
with the Microsoft license terms, including any end-user terms required for a
particular distribution channel.

## License text normalization

The component license and notice files in this directory preserve the license
and notice wording from the corresponding NuGet package cache used to build
version `2.7.2` of the project and self-contained .NET Runtime `11.0.1`
output. Line endings are normalized to UTF-8 LF so the repository and
contributor workflow behave consistently across platforms; only line endings
may differ from the original vendor copies.

`SHA256SUMS.txt` records the exact SHA-256 hashes of the LF-normalized copies
shipped in this repository and in the portable release package.
