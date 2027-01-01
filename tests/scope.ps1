# 바뀐 파일을 보고 시험할 기능을 고른다. 기준은 docs/test-plan.md의 3장, 기능과 파일의 짝은 5장의 표에서 읽는다.
# 사용법: powershell -ExecutionPolicy Bypass -File tests\scope.ps1                   무엇을 시험할지만 보여준다
#         powershell -ExecutionPolicy Bypass -File tests\scope.ps1 -Run              고른 만큼 시험하고 기록을 남긴다
#         powershell -ExecutionPolicy Bypass -File tests\scope.ps1 -Run -Full        전체를 시험한다
#         powershell -ExecutionPolicy Bypass -File tests\scope.ps1 -Run -Release -App <설치된 MusicPlayer.exe>     배포 전 시험
#         powershell -ExecutionPolicy Bypass -File tests\scope.ps1 -Changed AdtsFile.cs     이 파일을 고친다면 무엇을 시험할지
# 비교 기준은 마지막으로 전체 시험을 통과한 소스다. 파일마다 해시를 artifacts\test-runs\passed.json에 적어 둔다.
param([switch]$Run, [switch]$Full, [switch]$Release, [string]$App, [string[]]$Changed, [string]$Why)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$runs = Join-Path $root 'artifacts\test-runs'
$passedFile = Join-Path $runs 'passed.json'
$utf8 = New-Object Text.UTF8Encoding $false
function Read-Text($path) { [IO.File]::ReadAllText($path, $utf8) }

# ------------------------------------------------------------ 기능 표

$plan = Read-Text (Join-Path $root 'docs\test-plan.md')
$features = foreach ($line in $plan -split "`n") {
    if ($line -notmatch '^\| \S+-\d+ \|') { continue }
    $cells = $line.Trim().Trim('|').Split('|') | ForEach-Object { $_.Trim() }
    [pscustomobject]@{ Id = $cells[0]; Area = ($cells[0] -split '-')[0]; Name = $cells[1]; Ways = $cells[4]
        Files = @([regex]::Matches($cells[2], '`([^`]+)`') | ForEach-Object { $_.Groups[1].Value }) }
}
$sharedLine = $plan -split "`n" | Where-Object { $_.TrimStart().StartsWith('`App.xaml`') } | Select-Object -First 1
# NativeMethods.txt는 이것을 쓰는 파일과 함께 바뀐다
$shared = @([regex]::Matches($sharedLine, '`([^`<]+)`') | ForEach-Object { $_.Groups[1].Value } | Where-Object { $_ -ne 'NativeMethods.txt' })
if (@($features).Count -lt 50 -or $shared.Count -lt 5) { throw '기능 표를 읽지 못했습니다. docs/test-plan.md의 모양이 바뀌었는지 보세요.' }

# ------------------------------------------------------------ 소스

# 제품에 들어가거나 설치 파일을 만드는 것. 경로는 저장소 폴더에서부터
$sources = @(Get-ChildItem (Join-Path $root 'src'), (Join-Path $root 'tools') -Recurse -File |
    ForEach-Object { $_.FullName.Substring($root.Length + 1).Replace('\', '/') } |
    Where-Object { $_ -notmatch '/(bin|obj|__pycache__)/|/make_[^/]*\.py$|\.user$' })
$textKinds = '.cs', '.xaml', '.txt', '.manifest', '.csproj', '.ps1', '.iss', '.md', '.json'
$sha = [Security.Cryptography.SHA256]::Create()

# 버전만 올린 것과 줄바꿈 문자만 다른 것은 바뀐 것으로 보지 않는다
function Get-Hash($path) {
    $full = Join-Path $root $path
    if ($textKinds -contains [IO.Path]::GetExtension($path)) {
        $text = (Read-Text $full).Replace("`r`n", "`n")
        if ($path -like '*.csproj') { $text = $text -replace '<Version>[^<]*</Version>', '' }
        $bytes = $utf8.GetBytes($text)
    }
    else { $bytes = [IO.File]::ReadAllBytes($full) }
    [BitConverter]::ToString($sha.ComputeHash($bytes), 0, 12).Replace('-', '')
}
$now = [ordered]@{}
foreach ($path in $sources) { $now[$path] = Get-Hash $path }
$version = [regex]::Match((Read-Text (Join-Path $root 'src\MusicPlayer\MusicPlayer.csproj')), '<Version>([^<]+)').Groups[1].Value

# ------------------------------------------------------------ 바뀐 파일

$passed = if (Test-Path $passedFile) { Read-Text $passedFile | ConvertFrom-Json } else { $null }
$reasons = @()          # 전체를 시험하는 이유
if ($Changed) {
    # 이름만 주어도 된다. 없는 파일은 새로 만들 파일로 본다
    $changedFiles = @($Changed | ForEach-Object { $_ -split ',' } | ForEach-Object { $name = $_.Trim().Replace('\', '/'); $found = @($sources | Where-Object { $_ -eq $name -or $_ -like "*/$name" }); if ($found) { $found } else { $name } })
}
elseif (-not $passed) { $changedFiles = @(); $reasons += '전체 시험을 통과한 기록이 이 PC에 없음' }
else {
    $old = @{}
    foreach ($entry in $passed.Files.PSObject.Properties) { $old[$entry.Name] = $entry.Value }
    $changedFiles = @($now.Keys | Where-Object { $old[$_] -ne $now[$_] }) + @($old.Keys | Where-Object { -not $now.Contains($_) })
    if ($passed.NeedFull) { $reasons += $passed.NeedFull }
}
if ($Full) { $reasons += '전체를 시험하라고 함' }
if ($Release) { $reasons += '배포 전' }

# ------------------------------------------------------------ 기능 고르기

function Test-Owns($feature, $path) {
    $name = ($path -split '/')[-1]
    foreach ($file in $feature.Files) { if ($file -eq $name -or $path -eq $file -or $path.StartsWith("$file/")) { return $true } }
    $false
}

$code = @{}
foreach ($path in $sources | Where-Object { $_ -match '^src/MusicPlayer/.*\.(cs|xaml)$' }) {
    $code[$path] = (Read-Text (Join-Path $root $path)) -replace '(?m)//.*$', '' -replace '(?s)<!--.*?-->', ''
}

# 이 파일에 있는 클래스를 직접 쓰는 파일. 확장 메서드는 클래스 이름 없이 쓰므로 메서드 이름으로 찾는다
function Get-Users($path) {
    if (-not $code.ContainsKey($path)) { return }
    $types = @([regex]::Matches($code[$path], '(?m)^(?:\[[^\]]*\]\s*)?(?:public |internal |file |static |sealed |abstract |partial |readonly |unsafe |ref )*(?:class|struct|interface|enum|record struct|record class|record)\s+(\w+)') | ForEach-Object { $_.Groups[1].Value })
    $extensions = @([regex]::Matches($code[$path], '\bstatic [^;={]*?\b(\w+)(?:<[^>]*>)?\(this ') | ForEach-Object { $_.Groups[1].Value })
    $patterns = @($types | ForEach-Object { "\b$_\b" }) + @($extensions | ForEach-Object { "\.$_\s*[<(]" })
    if (-not $patterns) { return }
    $pattern = $patterns -join '|'
    $mine = $path -replace '\.xaml(\.cs)?$|\.cs$', ''
    $code.Keys | Where-Object { ($_ -replace '\.xaml(\.cs)?$|\.cs$', '') -ne $mine -and $code[$_] -cmatch $pattern }
}

$picked = [ordered]@{}         # 기능 번호 -> 고른 이유
function Add-Feature($id, $reason) { if (-not $picked.Contains($id)) { $picked[$id] = $reason } }
$sharedUses = @()
foreach ($path in $changedFiles) {
    $name = ($path -split '/')[-1]
    if ($name -eq 'NativeMethods.txt') { continue }
    if ($path -like 'src/MusicPlayer/Assets/*') { $features | Where-Object { $_.Area -eq '화면' } | ForEach-Object { Add-Feature $_.Id "그림 $name" }; continue }
    if ($shared -contains $name) { $reasons += "공용 파일이 바뀜: $name"; continue }
    $owners = @($features | Where-Object { Test-Owns $_ $path })
    if (-not $owners) { $reasons += "기능 표에 없는 파일이 바뀜: $path"; continue }
    foreach ($feature in $owners) { Add-Feature $feature.Id $name }
}
# 바뀐 파일이 맡은 기능을 먼저 다 적은 다음 넓혀야 이유가 바르게 나온다
foreach ($path in $changedFiles) {
    $name = ($path -split '/')[-1]
    if ($name -eq 'Strings.cs' -or $shared -contains $name) { continue }     # 문구는 글자만 바뀌므로 넓히지 않는다
    foreach ($user in Get-Users $path) {
        foreach ($feature in $features | Where-Object { Test-Owns $_ $user }) { Add-Feature $feature.Id "$name → $(($user -split '/')[-1])" }
    }
}
$areas = @($picked.Keys | ForEach-Object { ($_ -split '-')[0] } | Select-Object -Unique)
if ($areas.Count -ge 5) { $reasons += "고른 기능이 $($areas.Count)개 영역에 걸침: $($areas -join ', ')" }
$reasons = @($reasons | Select-Object -Unique)
$isFull = $reasons.Count -gt 0
$chosen = @($features | Where-Object { $isFull -or $picked.Contains($_.Id) })
$windowIds = @($chosen | Where-Object { $_.Ways -match '창' } | ForEach-Object { $_.Id })

# ------------------------------------------------------------ 직접 확인할 것

$manual = @([regex]::Matches($plan, '(?m)^- \[ \] \(([^)]+)\) (.+?)\r?$') | ForEach-Object { [pscustomobject]@{ Id = $_.Groups[1].Value; Text = $_.Groups[2].Value } })
$manualNote = '바뀐 기능의 항목. 설치 항목은 배포 전에만 한다'
$manualIds = @($picked.Keys)
if ($Release) {
    # 배포 전에는 지난 배포 뒤 바뀐 기능의 항목 전부와 설치 항목 전부. 지난 배포는 git에만 남아 있다
    $manualIds = $null
    $manualNote = '지난 배포를 git에서 찾지 못해 모두 적었다'
    if (Get-Command git -ErrorAction SilentlyContinue) {
        $last = git -C $root log -1 --format=%h --grep '^CMP [0-9]'
        if ($last) {
            $since = @(git -C $root -c core.quotepath=off diff --name-only $last -- src tools) + @(git -C $root -c core.quotepath=off ls-files -o --exclude-standard -- src tools)
            $since = @($since | Where-Object { $sources -contains $_ })
            $known = @($since | Where-Object { $path = $_; @($features | Where-Object { Test-Owns $_ $path }).Count })
            # 공용 파일은 어느 기능을 바꿨는지 알 수 없다
            $wide = @($since | Where-Object { $shared -contains ($_ -split '/')[-1] -and $_ -notlike '*.csproj' })
            if ($wide) { $manualNote = "지난 배포 뒤 공용 파일이 바뀌어 모두 적었다: $((@($wide | ForEach-Object { ($_ -split '/')[-1] })) -join ', ')" }
            else {
                $manualIds = @($features | Where-Object { $feature = $_; $feature.Area -eq '설치' -or @($known | Where-Object { Test-Owns $feature $_ }).Count } | ForEach-Object { $_.Id })
                $manualNote = "지난 배포($last) 뒤 바뀐 기능의 항목과 설치 항목"
            }
        }
    }
}
$todo = @($manual | Where-Object { $null -eq $manualIds -or $manualIds -contains $_.Id })
if (-not $Release) { $todo = @($todo | Where-Object { $_.Id -notlike '설치-*' }) }

# ------------------------------------------------------------ 보여주기

$report = New-Object Collections.Generic.List[string]
$report.Add("# CMP $version 시험")
$report.Add('')
$report.Add("- 날짜: $(Get-Date -Format 'yyyy-MM-dd HH:mm')")
if ($passed) { $report.Add("- 비교 기준: $($passed.Date)에 전체 시험을 통과한 $($passed.Version)") }
$report.Add("- 범위: $(if ($isFull) { '**전체**. ' + ($reasons -join ' / ') } elseif ($picked.Count) { "**일부**. 기능 $($picked.Count)개, 창 시험 $($windowIds.Count)개" } else { '**자동만**. 바뀐 파일이 없음' })")
if ($Why) { $report.Add("- 메모: $Why") }
if ($changedFiles) { $report.Add("- 바뀐 파일 $($changedFiles.Count)개: $((@($changedFiles | ForEach-Object { ($_ -split '/')[-1] })) -join ', ')") }
if ($picked.Count) {
    $report.Add(''); $report.Add('## 바뀐 파일로 고른 기능'); $report.Add(''); $report.Add('A → B는 바뀐 A를 B가 쓰고, B가 그 기능을 맡는다는 뜻이다.'); $report.Add('')
    foreach ($feature in $features | Where-Object { $picked.Contains($_.Id) }) { $report.Add("- $($feature.Id) $($feature.Name) [$($feature.Ways)]: $($picked[$feature.Id])") }
}
if ($todo) {
    $report.Add(''); $report.Add("## 직접 확인할 것"); $report.Add(''); $report.Add("$manualNote. 확인하면 x를 적고, 쓴 장치와 결과를 덧붙인다."); $report.Add('')
    foreach ($item in $todo) { $report.Add("- [ ] ($($item.Id)) $($item.Text)") }
}
$report | ForEach-Object { Write-Output $_ }
if (-not $Run) { exit 0 }
if ($Changed) { throw '-Changed는 미리 볼 때만 씁니다. 시험은 실제로 바뀐 파일로 합니다.' }

# ------------------------------------------------------------ 시험하기

function Get-Result($lines, $word) {
    foreach ($line in $lines) { if ($line -match "^\s*(?:$word):\s*(\d+)\s*$") { return [int]$Matches[1] } }
    -1
}

# 실패한 테스트에 붙은 기능 번호. 메서드에 없으면 클래스에 붙은 것을 본다
function Get-FeaturesOf($name) {
    foreach ($file in Get-ChildItem $PSScriptRoot -Recurse -Filter *.cs | Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' }) {
        $text = Read-Text $file.FullName
        $at = $text.IndexOf(" $name(")
        if ($at -lt 0) { continue }
        $before = $text.Substring(0, $at)
        $own = $before.Substring([Math]::Max(0, $before.LastIndexOf('[TestMethod')))
        if ($own -notmatch 'Feature\(([^)]+)\)') {
            $class = [regex]::Matches($before, '(?m)^\[(?:Window)?TestClass[^\r\n]*Feature\(([^)]+)\)')
            if (-not $class.Count) { return }
            $own = $class[$class.Count - 1].Value
        }
        return @([regex]::Matches($own, '"(\S+-\d+)"') | ForEach-Object { $_.Groups[1].Value })
    }
}

$failed = @(); $skipped = 0; $ok = $true
$report.Add(''); $report.Add('## 결과'); $report.Add('')
function Invoke-Tests($title, $script, $options) {
    Write-Output ''; Write-Output "== $title"
    $clock = [Diagnostics.Stopwatch]::StartNew()
    & (Join-Path $PSScriptRoot $script) @options | Tee-Object -Variable lines | Out-Host
    $code = $LASTEXITCODE
    $total = Get-Result $lines 'total|합계'; $bad = Get-Result $lines '실패|failed'; $skip = Get-Result $lines '건너뜀|skipped'
    $names = @($lines | ForEach-Object { if ($_ -match '^(?:실패|failed) ([^\s(]+)') { $Matches[1] } } | Select-Object -Unique)
    $script:failed += $names
    $script:skipped += [Math]::Max(0, $skip)
    # 개수를 읽지 못했으면 통과로 치지 않는다
    if ($code -or $total -le 0) { $script:ok = $false }
    $script:report.Add("- $title`: $(if ($code -or $total -le 0) { '**실패**' } else { '통과' }). 전체 $total, 실패 $bad, 건너뜀 $skip, $([int]$clock.Elapsed.TotalSeconds)초")
}
Invoke-Tests '자동' 'run.ps1' @{}
if ($windowIds) {
    $options = @{}
    if (-not $isFull) { $options.Feature = $windowIds }
    if ($App) { $options.App = $App }
    Invoke-Tests "창$(if ($App) { " ($App)" })" 'window.ps1' $options
}

$needFull = $null
foreach ($name in $failed) {
    $ids = @(Get-FeaturesOf $name)
    $surprise = -not $isFull -and -not @($ids | Where-Object { $picked.Contains($_) }).Count
    $report.Add("  - 실패: $name ($($ids -join ', '))$(if ($surprise) { ' **고른 범위 밖**' })")
    if ($surprise) { $needFull = "예상하지 못한 곳이 실패했음: $name" }
}
if ($needFull) { $report.Add('- 고른 범위 밖이 실패했다. 예측이 틀렸으므로 고친 뒤 전체를 시험한다.') }
if ($skipped) { $report.Add("- 건너뛴 시험이 $skipped`개 있다. 결과에 적힌 이유(화면 잠금, 소리 장치 없음)를 없애고 다시 시험해야 전체 통과로 친다.") }

New-Item -ItemType Directory -Force $runs | Out-Null
# 시험한 실행 파일이 지금 소스로 만든 것일 때만 기준으로 삼는다
$fresh = -not $App -or (Get-Item (Resolve-Path $App)).LastWriteTime -gt (($sources | Where-Object { $_ -like 'src/*' -and $_ -notlike '*.csproj' } | ForEach-Object { (Get-Item -LiteralPath (Join-Path $root $_)).LastWriteTime } | Measure-Object -Maximum).Maximum)
if ($isFull -and $ok -and -not $skipped -and $fresh) {
    [IO.File]::WriteAllText($passedFile, ([pscustomobject]@{ Date = Get-Date -Format 'yyyy-MM-dd HH:mm'; Version = $version; NeedFull = $null; Files = $now } | ConvertTo-Json -Depth 3), $utf8)
    $report.Add('- 전체를 통과했다. 다음에는 이 소스와 비교한다.')
}
elseif ($isFull -and $ok -and -not $fresh) { $report.Add('- 시험한 실행 파일이 지금 소스보다 오래되어 비교 기준으로 삼지 않는다.') }
elseif ($needFull -and $passed) {
    $passed.NeedFull = $needFull
    [IO.File]::WriteAllText($passedFile, ($passed | ConvertTo-Json -Depth 3), $utf8)
}
$record = Join-Path $runs "$(Get-Date -Format 'yyyy-MM-dd HHmmss') $version.md"
[IO.File]::WriteAllLines($record, $report, $utf8)
$at = $report.IndexOf('## 결과')
Write-Output ''; $report.GetRange($at, $report.Count - $at) | ForEach-Object { Write-Output $_ }
Write-Output ''; Write-Output "기록: $record"
if (-not $ok) { exit 1 }
exit 0
