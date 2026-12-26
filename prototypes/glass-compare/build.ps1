# Build glass-compare.exe with the installed Visual C++ tools (output: bin\)
$ErrorActionPreference = 'Stop'
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$vs = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (-not $vs) { throw 'Visual C++ build tools not found.' }
$bin = Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Force $bin | Out-Null
$vcvars = Join-Path $vs 'VC\Auxiliary\Build\vcvars64.bat'
$cl = "cl /nologo /std:c++20 /utf-8 /EHsc /O2 /MT /W3 main.cpp /Fo:bin\ /Fe:bin\glass-compare.exe /link /SUBSYSTEM:WINDOWS"
$bat = Join-Path $bin 'build.cmd'
Set-Content -Encoding ascii $bat "@call `"$vcvars`" >nul`r`n@cd /d `"$PSScriptRoot`"`r`n@$cl"
& cmd /c "`"$bat`""
if ($LASTEXITCODE) { throw "Build failed ($LASTEXITCODE)" }
