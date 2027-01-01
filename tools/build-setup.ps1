# 설치 파일을 만든다. 만들 때마다 MusicPlayer.csproj의 <Version> 끝자리를 하나 올린다 (1.0.0 → 1.0.1).
# 끝자리는 99까지만 쓰고, 그다음은 가운데 자리를 올린다 (1.0.99 → 1.1.0).
# 먼저 자동 테스트 전부와 바뀐 범위에 맞는 창 시험을 돌리고(tests\scope.ps1), 하나라도 실패하면 만들지 않는다. 버전 끝자리가 5의 배수면 창 시험도 전부 돌린다.
# 사용법: powershell -ExecutionPolicy Bypass -File tools\build-setup.ps1
# 필요한 것: .NET SDK, Inno Setup 6 (winget install JRSoftware.InnoSetup)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$project = Join-Path $root 'src\MusicPlayer\MusicPlayer.csproj'
$build = Join-Path $root 'artifacts\app'
$output = Join-Path $root 'artifacts\setup'

$iscc = @("$env:LOCALAPPDATA\Programs", ${env:ProgramFiles(x86)}, $env:ProgramFiles) |
    ForEach-Object { Join-Path $_ 'Inno Setup 6\ISCC.exe' } | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6이 없습니다. winget install JRSoftware.InnoSetup 으로 설치하세요.' }

$last = [version]([xml](Get-Content $project -Raw -Encoding UTF8)).SelectSingleNode('//Version').InnerText
$version = if ($last.Build -ge 99) { "$($last.Major).$($last.Minor + 1).0" } else { "$($last.Major).$($last.Minor).$($last.Build + 1)" }

& (Join-Path $root 'tests\scope.ps1') -Run -Full:(([version]$version).Build % 5 -eq 0)
if ($LASTEXITCODE) { throw '시험에 실패해 설치 파일을 만들지 않았습니다.' }

if (Test-Path $build) { Remove-Item $build -Recurse -Force }    # 지난 빌드에만 있던 파일이 섞이지 않게
dotnet publish $project -c Release -p:Platform=x64 -p:Version=$version -o $build
if ($LASTEXITCODE) { throw '빌드에 실패했습니다.' }

& $iscc /Qp "/DAppVersion=$version" "/DSource=$build" "/DOutput=$output" (Join-Path $PSScriptRoot 'setup.iss')
if ($LASTEXITCODE) { throw '설치 파일을 만들지 못했습니다.' }

# 다 만든 다음에 적어, 실패한 빌드가 번호를 쓰지 않게 한다
[IO.File]::WriteAllText($project, [IO.File]::ReadAllText($project).Replace("<Version>$last</Version>", "<Version>$version</Version>"))
Write-Host "완료: $(Join-Path $output "CMP-Setup-$version.exe")"
