// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

using System.Reflection;
using System.Text;
using MPlayer.Models;

namespace MPlayer.Services;

public static class LicenseRegistry
{
    private const string ResourcePrefix = "MPlayer.EmbeddedLicenses.";

    private static readonly Assembly _resourceAssembly = typeof(LicenseRegistry).Assembly;
    private static readonly Dictionary<string, string> _textCache = new(StringComparer.Ordinal);

    public static LicenseDocument[] Documents { get; } =
    [
        new(
            "mplayer-apache",
            "MPlayer",
            "Apache License 2.0",
            ResourceName: ResourcePrefix + "MPlayer-Apache-2.0.txt",
            Header:
                "MPlayer\n" +
                "Copyright 2026 MRG0721\n\n" +
                "Licensed under the Apache License, Version 2.0.\n\n"),
        new(
            "mplayer-notice",
            "MPlayer",
            "NOTICE",
            ResourceName: ResourcePrefix + "MPlayer-NOTICE.txt"),
        new(
            "dotnet-runtime-license",
            "Microsoft .NET Runtime 11.0.1",
            "MIT License",
            ResourceName: ResourcePrefix + "Microsoft.NETCore.App.Runtime.win-x64-11.0.1-LICENSE.txt"),
        new(
            "dotnet-runtime-third-party",
            "Microsoft .NET Runtime 11.0.1",
            "Third-Party Notices",
            ResourceName: ResourcePrefix + "Microsoft.NETCore.App.Runtime.win-x64-11.0.1-THIRD-PARTY-NOTICES.txt"),
        new(
            "windows-app-sdk-license",
            "Microsoft Windows App SDK 2.7.2",
            "Microsoft Software License Terms",
            ResourceName: ResourcePrefix + "Microsoft.WindowsAppSDK-2.7.2-license.txt"),
        new(
            "windows-app-sdk-notice",
            "Microsoft Windows App SDK 2.7.2",
            "Third-Party Notices",
            ResourceName: ResourcePrefix + "Microsoft.WindowsAppSDK-2.7.2-NOTICE.txt"),
        new(
            "windows-app-sdk-winui-notice",
            "Microsoft Windows App SDK WinUI 2.7.2",
            "Third-Party Notices",
            ResourceName: ResourcePrefix + "Microsoft.WindowsAppSDK.WinUI-2.7.2-NOTICE.txt"),
        new(
            "windows-app-sdk-ml-license",
            "Microsoft Windows App SDK ML 2.7.2",
            "Windows App SDK and Windows ML License Terms",
            ResourceName: ResourcePrefix + "Microsoft.WindowsAppSDK.ML-2.7.2-license.txt"),
        new(
            "windows-ai-ml-license",
            "Microsoft Windows ML Runtime 2.5.103",
            "Microsoft Software License Terms",
            ResourceName: ResourcePrefix + "Microsoft.Windows.AI.MachineLearning-2.5.103-license.txt"),
        new(
            "windows-ai-ml-third-party",
            "Microsoft Windows ML Runtime 2.5.103",
            "Third-Party Software Notices",
            ResourceName: ResourcePrefix + "Microsoft.Windows.AI.MachineLearning-2.5.103-ThirdPartyNotices.txt"),
        new(
            "webview2-license",
            "Microsoft WebView2 1.0.3719.77",
            "License",
            ResourceName: ResourcePrefix + "Microsoft.Web.WebView2-1.0.3719.77-LICENSE.txt"),
        new(
            "webview2-notice",
            "Microsoft WebView2 1.0.3719.77",
            "Notice",
            ResourceName: ResourcePrefix + "Microsoft.Web.WebView2-1.0.3719.77-NOTICE.txt"),
        new(
            "windows-sdk-buildtools-msix-license",
            "Microsoft Windows SDK BuildTools MSIX 1.7.251221100",
            "Microsoft Windows SDK License Terms",
            ResourceName: ResourcePrefix + "Microsoft.Windows.SDK.BuildTools.MSIX-1.7.251221100-sdk_license.txt"),
        new(
            "windows-sdk-buildtools-msix-notice",
            "Microsoft Windows SDK BuildTools MSIX 1.7.251221100",
            "Third-Party Notices",
            ResourceName: ResourcePrefix + "Microsoft.Windows.SDK.BuildTools.MSIX-1.7.251221100-NOTICE.txt"),
        new(
            "system-numerics-tensors-license",
            "System.Numerics.Tensors 9.0.0",
            "MIT License",
            ResourceName: ResourcePrefix + "System.Numerics.Tensors-9.0.0-LICENSE.txt"),
        new(
            "system-numerics-tensors-third-party",
            "System.Numerics.Tensors 9.0.0",
            "Third-Party Notices",
            ResourceName: ResourcePrefix + "System.Numerics.Tensors-9.0.0-THIRD-PARTY-NOTICES.txt"),
        new(
            "windows-sdk-license-reference",
            "Microsoft Windows SDK BuildTools / SDK.NET.Ref",
            "License Reference",
            InlineText:
                "Microsoft.Windows.SDK.BuildTools 10.0.28000.3231\n" +
                "Microsoft.Windows.SDK.NET.Ref 10.0.26100.87\n\n" +
                "These build and targeting packages do not include a local license text in their NuGet packages.\n\n" +
                "License URL recorded by the NuGet packages:\n" +
                "https://aka.ms/WinSDKLicenseURL\n\n" +
                "The Microsoft Windows SDK license text and notices available from the related " +
                "Microsoft.Windows.SDK.BuildTools.MSIX package are included as separate documents in this list.")
    ];

    public static string LoadText(LicenseDocument document)
    {
        if (_textCache.TryGetValue(document.Id, out var cached))
        {
            return cached;
        }

        string text;
        if (document.InlineText is not null)
        {
            text = document.InlineText;
        }
        else
        {
            if (string.IsNullOrWhiteSpace(document.ResourceName))
            {
                throw new InvalidOperationException(
                    $"License document '{document.Id}' has no embedded resource.");
            }

            using var stream = _resourceAssembly.GetManifestResourceStream(document.ResourceName)
                ?? throw new InvalidOperationException(
                    $"Embedded license resource was not found: {document.ResourceName}");
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            text = (document.Header ?? string.Empty) + reader.ReadToEnd();
        }

        _textCache[document.Id] = text;
        return text;
    }
}
