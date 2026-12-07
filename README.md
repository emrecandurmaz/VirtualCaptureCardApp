# VirtualCaptureCardApp

A kernel-mode WDM AVStream virtual driver and Windows desktop utility that registers virtual video capture devices (`USB HDMI Capture Card`) in Device Manager, making them available as standard camera sources across OBS, Discord, Zoom, web browsers, and Windows Camera.

## Architecture

* **Kernel Driver (`driver/`):** A WDM AVStream driver built on `ks.sys` that registers under `KSCATEGORY_CAPTURE` and `KSCATEGORY_VIDEO`, exposing a `1280x720 @ 30 FPS (RGB24)` video output pin.
* **Desktop Utility (`app/`):** A .NET 8 WinForms application bundling the compiled `.sys`, `.inf`, and `.cat` files as embedded resources. It imports the test certificate into the local machine certificate stores and registers `ROOT\VirtualCaptureCard` device instances via Windows `SetupAPI` and `NewDev`.
* **CI/CD Pipeline (`.github/workflows/`):** A GitHub Actions workflow that restores WDK NuGet packages, compiles the x64 kernel driver, generates and test-signs the driver catalog (`Inf2Cat` / `SignTool`), and publishes a self-contained single-file executable.

## Requirements

* Windows 10 or Windows 11 (x64)
* Administrator privileges
* Windows Test Signing mode enabled (requires Secure Boot to be disabled in UEFI/BIOS)

## Usage

1. Download the latest `VirtualCaptureCardApp.exe` from the [Releases](https://github.com/emrecandurmaz/VirtualCaptureCardApp/releases) page.
2. Run the executable as Administrator. If Test Signing is disabled, confirm the prompt to enable it and reboot the system *(disable Secure Boot in UEFI/BIOS first if `bcdedit` is blocked by system policy)*.
3. Launch the application again, set the desired capacity label (GB) and device count, and click **OK** (`Tamam`) to register the virtual capture devices.
4. Registered devices appear under **Device Manager > Sound, video and game controllers** and can be selected as video capture sources in any media application.

## Uninstallation

1. Open the utility and click **Remove All** (`Tümünü Kaldır`) to remove all `ROOT\VirtualCaptureCard` device nodes, or uninstall them directly from **Device Manager**.
2. To disable Test Signing mode and restore default boot security, run the following command in an elevated Command Prompt and reboot:

```cmd
bcdedit /set testsigning off
```

3. Re-enable **Secure Boot** in your UEFI/BIOS settings if it was previously turned off.

## Project Structure

```text
VirtualCaptureCardApp/
├── .github/
│   └── workflows/
│       └── release.yml          # WDK build, test-signing, and single-file release workflow
├── app/
│   ├── Form1.cs                 # UI, certificate import, and SetupAPI device management
│   ├── Program.cs               # Application entry point
│   ├── VirtualCaptureCardApp.csproj
│   └── app.manifest             # UAC administrator execution manifest
├── driver/
│   ├── driver.cpp               # WDM AVStream kernel driver implementation
│   ├── VirtualCaptureCard.inf   # Driver setup and media class configuration
│   └── VirtualCaptureCard.vcxproj
├── Directory.Build.props        # WDK NuGet MSBuild property imports
├── Directory.Build.targets      # WDK NuGet MSBuild target imports
└── packages.config              # WDK and Windows SDK NuGet dependencies
```

## Building from Source

The project compiles without a local WDK ISO installation using the `Microsoft.Windows.WDK.x64` NuGet packages and the `.NET 8.0 SDK`:

```powershell
nuget restore .\packages.config -PackagesDirectory .\packages
msbuild .\driver\VirtualCaptureCard.vcxproj /p:Configuration=Release /p:Platform=x64
dotnet publish .\app\VirtualCaptureCardApp.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o .\publish
```
