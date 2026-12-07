# MDX Tool

MDX Tool is a free, open-source Windows desktop utility for basic Android device servicing through Android Debug Bridge (ADB). It is intentionally local and lightweight: there are no accounts, license keys, subscriptions, activation services, backend services, or telemetry.

## v0.1.0-beta

This beta provides:

- Bundled, application-local Windows ADB execution.
- Device scanning with authorized, unauthorized, offline, and empty states.
- Basic device property reading.
- Restart, power-off, and Samsung Download Mode commands with confirmation where appropriate.
- An operation log containing ADB output and errors.

MediaTek BROM and Preloader detection are not implemented in this release and are not presented as working features.

## Requirements

- Windows 10 or later (x64 release assets are expected).
- .NET 10 Desktop Runtime for framework-dependent builds, or use a self-contained publish.
- An Android device with USB debugging enabled and the appropriate Windows USB driver.

## Build

From the repository root, with the .NET 10 SDK installed:

```powershell
dotnet restore .\MDXTool.slnx
dotnet build .\MDXTool.slnx -c Release
```

The build copies `MDXTool\platform-tools` beside the application. To create a Windows self-contained publish:

```powershell
dotnet publish .\MDXTool\MDXTool.csproj -c Release -r win-x64 --self-contained true -o .\publish\win-x64
```

Run the application from the build or publish output. Do not remove the `platform-tools` directory.

## ADB usage

1. Connect the Android device by USB.
2. Enable USB debugging in Android Developer options.
3. Start MDX Tool and choose **Scan devices**.
4. Unlock the device and accept the RSA debugging prompt if it is shown.
5. Use device information or restart operations only after the device is shown as authorized.

MDX Tool resolves `platform-tools\adb.exe` relative to its installation directory and does not fall back to a globally installed ADB. The application reports a clear error if the bundled files are missing. No executable is downloaded at runtime.

## Release and licensing

The project is released under the MIT License; see [LICENSE](LICENSE). The bundled Android Platform-Tools files remain subject to Google's Android SDK License. See [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) and the bundled `platform-tools\NOTICE.txt` before redistributing release artifacts.

## Known limitations

- Only ADB-connected Android devices are supported in this beta.
- A physical device and compatible USB driver are required for device verification.
- MediaTek USB boot-mode detection and firmware operations are not included.
- The UI can be build-verified in a headless environment, but visual startup and device operations require an interactive Windows session and an Android device.
