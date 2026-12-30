# Building and testing the iOS port

This is an experimental arm64 iPhone build of Triforge. It uses the iOS 27.2 SDK to support resizable windows on iPhone Duo. The deployment target is iOS 15. The newest layout features use WebKit container queries. Older versions of iOS may use a simpler layout.

## Build from Windows with GitHub Actions

1. Fork this repository and select the branch that contains this guide. The workflow file must be present on the fork's default branch for manual runs.
2. Review [the iOS workflow](../../.github/workflows/ios.yml) and the Actions allowance on your own fork. Enable Actions there if needed.
3. Open **Actions → iOS build → Run workflow**. A manual run checks the desktop solution and launcher, compiles the app, and verifies the bundle. To keep an unsigned app, select **Upload an unsigned IPA** before you start. Artifacts on public repositories are accessible to other GitHub users.
4. If selected, download **Triforge-iOS-unsigned** from the run summary within two days. Extract the IPA from the ZIP. Verify its SHA-256 against the final build step with `Get-FileHash .\Triforge-iOS-unsigned.ipa` in PowerShell.

The Windows job builds the .NET 9 solution and compiles the MonoGame fonts and shaders. The macOS job runs a WebKit layout test and builds the native app with Xcode 27.2, .NET SDK 10.0.404 and iOS workload set 10.0.404. No ROM, signing certificate or Apple account is needed to compile. The app is unsigned. Sign it locally before installation.

## Local build

From the repository root on Windows with .NET 8 and 9 installed, run the following in PowerShell.

```powershell
dotnet tool restore
dotnet build Triforge.sln
Set-Location src/Triforge/Content
dotnet mgcb /@:Content.mgcb /platform:iOS /outputDir:built /intermediateDir:obj-ios
```

Copy the contents of `built` into `src/Triforge.iOS/ContentBuilt` in the same revision on a Mac, preserving subfolders. With Xcode 27.2 selected and .NET 10.0.404 active, run these commands from the repository root.

```bash
xcrun swift tools/iOS/CheckLauncher.swift
dotnet workload install ios --version 10.0.404
dotnet build src/Triforge.iOS/Triforge.iOS.csproj -c Release -p:EnableCodeSigning=false -p:ApplicationVersion=12 -p:MtouchUseLlvm=false
```

The app is in `src/Triforge.iOS/bin/Release/net10.0-ios/ios-arm64/Triforge.app`. The workflow shows how to verify it and package it under `Payload/` in an IPA.

## Testing a display change

Back up Triforge's files before updating. Keep the same signing team and app identifier when updating an existing installation. Only import your own game on your device. Do not post ROMs, links to ROMs, extracted data, saves or game screenshots in bug reports.

- On the cover display, open the launcher in portrait and landscape. Check the bottom edge, navigation and controls near the camera.
- Open the device without rotating it. The page should keep its state while the header, lists and navigation adapt to the available space.
- Rotate the inner display, then fold back to the outer one. Check the button hit areas after each transition.
- In a saved profile, try **Video → Screen orientation → Auto**, **Aspect ratio → Auto** and **Fill screen → On**. Fixed aspect ratios may leave margins. Test once with touch and once with a controller if available.

**Known issue** — The bottom of the cover display can lay out incorrectly in portrait. Landscape is a workaround. The WebKit test checks a sample launcher for clipping and horizontal overflow. It does not exercise the physical hinge or gameplay.
