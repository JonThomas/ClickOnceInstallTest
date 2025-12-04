# ClickOnce WPF Application

A .NET Framework 4.8.1 WPF application configured with ClickOnce deployment for easy installation and updates.

## Project Structure

```
ClickOnceInstallTest/
├── ClickOnceWpfApp/
│   ├── Properties/
│   │   ├── AssemblyInfo.cs
│   │   ├── Resources.Designer.cs
│   │   ├── Resources.resx
│   │   ├── Settings.Designer.cs
│   │   └── Settings.settings
│   ├── App.xaml
│   ├── App.xaml.cs
│   ├── App.config
│   ├── MainWindow.xaml
│   ├── MainWindow.xaml.cs
│   └── ClickOnceWpfApp.csproj
├── ClickOnceWpfApp.sln
└── README.md
```

## Prerequisites

- .NET Framework 4.8.1 Developer Pack
- Visual Studio 2019 or later (recommended) OR MSBuild Tools
- Windows OS

## Building the Application

### Using Visual Studio

1. Open `ClickOnceWpfApp.sln` in Visual Studio
2. Select **Build > Build Solution** (or press `Ctrl+Shift+B`)
3. The application will be compiled to `ClickOnceWpfApp\bin\Debug\` or `ClickOnceWpfApp\bin\Release\`

### Using MSBuild (Command Line)

```powershell
# Build Debug version
& "C:\Program Files\Microsoft Visual Studio\18\Professional\MSBuild\Current\Bin\MSBuild.exe" ClickOnceWpfApp.sln /p:Configuration=Debug

# Build Release version
& "C:\Program Files\Microsoft Visual Studio\18\Professional\MSBuild\Current\Bin\MSBuild.exe" ClickOnceWpfApp.sln /p:Configuration=Release
```

## Running the Application

### From Visual Studio
- Press `F5` to run with debugging
- Press `Ctrl+F5` to run without debugging

### From Command Line
```powershell
.\ClickOnceWpfApp\bin\Debug\ClickOnceWpfApp.exe
```

## ClickOnce Deployment

### Publishing with Visual Studio

1. **Open the Project**
   - Open `ClickOnceWpfApp.sln` in Visual Studio

2. **Configure Publishing**
   - Right-click on the `ClickOnceWpfApp` project in Solution Explorer
   - Select **Publish...**
   
3. **Publish Wizard**
   - **Publish Location**: Choose where to publish (e.g., `publish\`, network share, or web server)
   - **Installation URL**: Optional - URL where users will install from
   - **Application Files**: Select which files to include
   - **Prerequisites**: .NET Framework 4.8.1 is already configured
   - **Updates**: Configure automatic update settings

4. **Publish**
   - Click **Finish** to complete the wizard
   - Click **Publish Now** to generate the ClickOnce deployment

### Publishing with MSBuild (Command Line)

```powershell
# Publish to default location (publish\ folder)
msbuild ClickOnceWpfApp\ClickOnceWpfApp.csproj /t:Publish /p:Configuration=Release

# Publish to specific location
msbuild ClickOnceWpfApp\ClickOnceWpfApp.csproj /t:Publish /p:Configuration=Release /p:PublishDir="C:\MyPublishLocation\"
```

### ClickOnce Configuration

The project includes the following ClickOnce settings (in `.csproj`):

- **Install Mode**: Install from disk
- **Update Enabled**: Yes (checks for updates)
- **Update Interval**: 7 days
- **Application Version**: 1.0.0.*
- **Prerequisites**: .NET Framework 4.8.1

### Installation

After publishing, users can install the application by:

1. Navigate to the publish folder
2. Run `setup.exe` (includes .NET Framework bootstrapper)
   - OR -
3. Run `ClickOnceWpfApp.application` (requires .NET Framework already installed)

The application will:
- Install to the user's local application cache
- Create a Start Menu shortcut
- Check for updates automatically

### Updating the Application

To release an update:

1. Make your code changes
2. Increment the version in project properties or let it auto-increment
3. Publish again to the same location
4. Users will be prompted to update on next launch

## Project Features

### Current Implementation

- **WPF UI**: Modern Windows desktop interface
- **ClickOnce Deployment**: Automatic installation and updates
- **Version Display**: Shows current version when deployed via ClickOnce
- **Sample Interaction**: Button with message box

### ClickOnce-Specific Code

The `MainWindow.xaml.cs` includes code to detect and display version information:

```csharp
if (ApplicationDeployment.IsNetworkDeployed)
{
    ApplicationDeployment deployment = ApplicationDeployment.CurrentDeployment;
    VersionText.Text = $"Version: {deployment.CurrentVersion}";
}
```

## Troubleshooting

### Build Errors

**Error: Cannot find .NET Framework 4.8.1**
- Install the [.NET Framework 4.8.1 Developer Pack](https://dotnet.microsoft.com/download/dotnet-framework/net481)

**Error: Missing MSBuild**
- Install Visual Studio Build Tools or full Visual Studio

### ClickOnce Issues

**Setup.exe doesn't run**
- Ensure .NET Framework 4.8.1 is installed on target machine
- Check Windows security settings (SmartScreen may block unsigned apps)

**Application won't update**
- Verify the update URL is accessible
- Check update interval settings
- Ensure version number was incremented

**Certificate Warnings**
- For production, sign manifests with a trusted certificate
- In the project properties, configure signing under the **Signing** tab

## Advanced Configuration

### Signing ClickOnce Manifests

For production deployments, you should sign your ClickOnce manifests:

1. Create or obtain a code signing certificate (.pfx)
2. In Visual Studio:
   - Project Properties > Signing
   - Check "Sign the ClickOnce manifests"
   - Select your certificate

### Custom Installation URL

To enable web-based installation:

1. Publish to a web server
2. Set the Installation URL in publish settings
3. Users can install directly from the web URL

### Offline Installation

The current configuration supports offline installation from a network share or USB drive.

## Next Steps

- Add application icon
- Configure code signing for production
- Implement custom update UI
- Add application-specific features

## Resources

- [ClickOnce Security and Deployment](https://docs.microsoft.com/en-us/visualstudio/deployment/clickonce-security-and-deployment)
- [.NET Framework 4.8.1](https://dotnet.microsoft.com/download/dotnet-framework/net481)
- [WPF Documentation](https://docs.microsoft.com/en-us/dotnet/desktop/wpf/)

## License

This is a template project for demonstration purposes.
