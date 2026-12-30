<#
.SYNOPSIS
    Builds Robocopy GUI and generates Explorer context-menu registry scripts.
.PARAMETER SelfContained
    Publish as a self-contained single-file Windows x64 executable (no .NET runtime needed on target PCs).
.PARAMETER OutputDirectory
    Destination directory for build artifacts. Defaults to .\build.
#>
param(
    [switch]$SelfContained,
    [string]$OutputDirectory = ".\build"
)

$ErrorActionPreference = "Stop"
$Configuration = "Release"
$ProjectFile = ".\RobocopyGUI.csproj"

if (Test-Path $OutputDirectory) {
    Write-Host "Cleaning previous build directory: $OutputDirectory"
    Remove-Item -Path $OutputDirectory -Recurse -Force
}

Write-Host "Publishing Robocopy GUI ($Configuration)..."
if ($SelfContained) {
    dotnet publish $ProjectFile -c $Configuration -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o $OutputDirectory
} else {
    dotnet publish $ProjectFile -c $Configuration -o $OutputDirectory --no-self-contained
}

if ($LASTEXITCODE -ne 0) {
    Write-Error "Build failed."
    exit 1
}

$InstallPath = (Resolve-Path $OutputDirectory).Path
$ExePath = Join-Path -Path $InstallPath -ChildPath "RobocopyGUI.exe"
$EscapedExePath = $ExePath.Replace('\', '\\')

# Generate per-user (no Admin required) registry script
$UserRegOut = Join-Path $OutputDirectory "install-current-user.reg"
(Get-Content ".\install.reg") |
    ForEach-Object { $_.Replace("C:\\Path\\To\\Your\\App\\RobocopyGUI.exe", $EscapedExePath) } |
    Set-Content -Path $UserRegOut -Encoding Unicode

# Generate all-users (requires Admin) registry script
$AllUsersRegOut = Join-Path $OutputDirectory "install-all-users.reg"
(Get-Content ".\install.reg") |
    ForEach-Object { $_.Replace("HKEY_CURRENT_USER\Software\Classes", "HKEY_LOCAL_MACHINE\Software\Classes").Replace("C:\\Path\\To\\Your\\App\\RobocopyGUI.exe", $EscapedExePath) } |
    Set-Content -Path $AllUsersRegOut -Encoding Unicode

Copy-Item -Path ".\uninstall.reg" -Destination (Join-Path $OutputDirectory "uninstall.reg") -Force

Write-Host ""
Write-Host "Build succeeded!" -ForegroundColor Green
Write-Host "  Executable:            $ExePath"
Write-Host "  Install (No Admin):    $UserRegOut"
Write-Host "  Install (All Users):   $AllUsersRegOut"
Write-Host "  Uninstall:             $(Join-Path $OutputDirectory 'uninstall.reg')"
Write-Host ""
Write-Host "Tip: You can also install/remove the Explorer context menu directly from inside the app under 'Presets & Menu'."
