# 자동 테스트를 빌드해서 전부 돌린다. 실패가 있으면 0이 아닌 값으로 끝난다.
# 사용법: powershell -ExecutionPolicy Bypass -File tests\run.ps1
#         powershell -ExecutionPolicy Bypass -File tests\run.ps1 -Feature 저장-1      (기능 하나만)
param([string]$Feature)
$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'MusicPlayer.Tests\MusicPlayer.Tests.csproj'
$env:TESTINGPLATFORM_TELEMETRY_OPTOUT = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
dotnet build $project -c Debug -p:Platform=x64 -v q --nologo
if ($LASTEXITCODE) { throw '빌드에 실패했습니다.' }
$exe = Join-Path $PSScriptRoot 'MusicPlayer.Tests\bin\x64\Debug\net10.0-windows10.0.26100.0\win-x64\MusicPlayer.Tests.exe'
$options = if ($Feature) { @('--filter', "TestCategory=$Feature") } else { @() }
& $exe @options
exit $LASTEXITCODE
