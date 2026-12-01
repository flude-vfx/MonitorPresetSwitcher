<#
Builds a portable Windows release in .\dist\MonitorPresetSwitcher.

Requirements: Windows, Visual Studio 2022 Build Tools (Desktop C++ workload),
and the .NET Framework 4.8 developer tools. The script downloads NVIDIA's
public NVAPI SDK headers and import library when needed; it does not bundle an
NVIDIA driver DLL.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$repoRoot = $PSScriptRoot
$distRoot = Join-Path $repoRoot 'dist\MonitorPresetSwitcher'
$depsRoot = Join-Path $repoRoot '.build-deps'
$nvapiRoot = Join-Path $depsRoot 'nvapi-main'
$nvapiZip = Join-Path $depsRoot 'nvapi.zip'

if (Test-Path $distRoot) { Remove-Item -LiteralPath $distRoot -Recurse -Force }
New-Item -ItemType Directory -Path $distRoot -Force | Out-Null
New-Item -ItemType Directory -Path $depsRoot -Force | Out-Null

if (-not (Test-Path (Join-Path $nvapiRoot 'nvapi.h'))) {
    Invoke-WebRequest -Uri 'https://github.com/NVIDIA/nvapi/archive/refs/heads/main.zip' -OutFile $nvapiZip
    Expand-Archive -LiteralPath $nvapiZip -DestinationPath $depsRoot -Force
}

$vsWhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
if (-not (Test-Path $vsWhere)) { throw 'Visual Studio Build Tools were not found. Install the Desktop development with C++ workload.' }
$vsRoot = & $vsWhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if ([string]::IsNullOrWhiteSpace($vsRoot)) { throw 'The Visual Studio C++ toolchain was not found.' }
$devCmd = Join-Path $vsRoot 'Common7\Tools\VsDevCmd.bat'
$bridgeSource = Join-Path $repoRoot 'NvApiSurroundBridge.cpp'
$bridgeOutput = Join-Path $distRoot 'NvApiSurroundBridge.exe'
$compileBridge = 'call "' + $devCmd + '" -arch=x64 -host_arch=x64 >nul && cl /nologo /std:c++17 /EHsc /O2 /I "' + $nvapiRoot + '" "' + $bridgeSource + '" /link /OUT:"' + $bridgeOutput + '" /LIBPATH:"' + (Join-Path $nvapiRoot 'amd64') + '" nvapi64.lib'
& $env:ComSpec /c $compileBridge
if ($LASTEXITCODE -ne 0) { throw 'NVAPI bridge compilation failed.' }

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw '.NET Framework C# compiler was not found.' }
$appOutput = Join-Path $distRoot 'MonitorPresetSwitcher.exe'
& $csc /nologo /target:winexe ("/out:" + $appOutput) /reference:System.Windows.Forms.dll,System.Drawing.dll,System.Web.Extensions.dll (Join-Path $repoRoot 'Program.cs')
if ($LASTEXITCODE -ne 0) { throw 'Application compilation failed.' }

Copy-Item (Join-Path $repoRoot 'README.md') $distRoot
Copy-Item (Join-Path $repoRoot 'LICENSE') $distRoot
Copy-Item (Join-Path $repoRoot 'monitor-presets.example.json') $distRoot
Write-Host "Release created: $distRoot" -ForegroundColor Green
