param(
    [Parameter(Mandatory)][string]$TModLoaderDir,
    [string]$PackagePath,
    [string]$BossChecklistPackagePath,
    [switch]$Baseline,
    [ValidateSet("en-US", "zh-Hans")][string]$Language = "en-US",
    [string]$DotNetPath = "dotnet",
    [string]$SaveDir = (Join-Path $PSScriptRoot "../.tml-test"),
    [ValidateRange(1, 3600)][int]$LoadWaitSeconds = 90,
    [version]$ExpectedVersion,
    [string]$PlayerPath,
    [string]$WorldPath,
    [switch]$SaveRoundTrip,
    [ValidateSet("tablet", "golem")][string]$SavePet = "tablet"
)

$ErrorActionPreference = "Stop"
if ($SaveRoundTrip -and ([IO.Path]::GetFileName($PlayerPath) -cne "Reader0.plr" -or
    [IO.Path]::GetFileName($WorldPath) -cne "SummonProbe.wld")) {
    throw "SaveRoundTrip requires Reader0.plr and SummonProbe.wld fixtures."
}
$engine = (Resolve-Path -LiteralPath $TModLoaderDir).Path
if ([bool]$PackagePath -eq [bool]$Baseline) {
    throw "Specify either PackagePath or Baseline."
}
if ($Baseline -and $ExpectedVersion) {
    throw "ExpectedVersion requires a XianXia package."
}
if ($Baseline -and $BossChecklistPackagePath) {
    throw "Boss Checklist compatibility requires the XianXia package."
}
if ($BossChecklistPackagePath) {
    $checklistPackage = (Resolve-Path -LiteralPath $BossChecklistPackagePath).Path
    if (!(Test-Path -LiteralPath $checklistPackage -PathType Leaf) -or [IO.Path]::GetExtension($checklistPackage) -ne ".tmod") {
        throw "Expected a Boss Checklist .tmod package: $checklistPackage"
    }
}
$dotnetExe = (Get-Command $DotNetPath -CommandType Application -ErrorAction Stop).Source
if (!(Test-Path -LiteralPath (Join-Path $engine "tModLoader.dll") -PathType Leaf)) {
    throw "Missing tModLoader.dll in $engine"
}
$runRoot = Join-Path ([IO.Path]::GetFullPath($SaveDir)) ("client-" + [guid]::NewGuid().ToString("N"))
$mods = Join-Path $runRoot "Mods"
if (!$Baseline) {
    $package = (Resolve-Path -LiteralPath $PackagePath).Path
    if (!(Test-Path -LiteralPath $package -PathType Leaf) -or [IO.Path]::GetExtension($package) -ne ".tmod") {
        throw "Expected a XianXia .tmod package: $package"
    }
}
[IO.Directory]::CreateDirectory($mods) | Out-Null
if ($PlayerPath -or $WorldPath) {
    if (!$PlayerPath -or !$WorldPath -or !$ExpectedVersion -or $Baseline) {
        throw "World entry requires PlayerPath, WorldPath and ExpectedVersion with a package."
    }
    # Only copies of the selected fixture and its mod data are visible to -skipselect.
    foreach ($file in @(@($PlayerPath, "Players", ".plr"), @($WorldPath, "Worlds", ".wld"))) {
        $path, $folder, $extension = $file
        if ([IO.Path]::GetExtension($path) -ne $extension) { throw "Expected a $extension fixture" }
        $destination = Join-Path $runRoot $folder
        [IO.Directory]::CreateDirectory($destination) | Out-Null
        Copy-Item -LiteralPath $path -Destination $destination
        Copy-Item -LiteralPath ([IO.Path]::ChangeExtension($path, ".t" + $extension.Substring(1))) -Destination $destination
    }
    $playerName = [IO.Path]::GetFileNameWithoutExtension($PlayerPath)
    $worldName = [IO.Path]::GetFileNameWithoutExtension($WorldPath)
}
$enabled = '[]'
if (!$Baseline) {
    Copy-Item -LiteralPath $package -Destination (Join-Path $mods "XianXia.tmod")
    $enabled = '["XianXia"]'
}
if ($BossChecklistPackagePath) {
    Copy-Item -LiteralPath $checklistPackage -Destination (Join-Path $mods "BossChecklist.tmod")
    $enabled = '["BossChecklist","XianXia"]'
}
$enabled | Set-Content -LiteralPath (Join-Path $mods "enabled.json") -Encoding UTF8
# Select English for the log milestones. tModLoader treats version 0.0 as a first launch.
@{
    Language = $Language
    LastLaunchedTModLoaderVersion = "1.0"
    UseRazerRGB = $false
    UseCorsairRGB = $false
    UseLogitechRGB = $false
    UseSteelSeriesRGB = $false
} | ConvertTo-Json |
    Set-Content -LiteralPath (Join-Path $runRoot "config.json") -Encoding UTF8

function Read-ClientLog([string]$Path) {
    if (!(Test-Path -LiteralPath $Path)) { return "" }
    $stream = [IO.File]::Open($Path, "Open", "Read", "ReadWrite")
    $reader = [IO.StreamReader]::new($stream)
    try { return $reader.ReadToEnd() } finally { $reader.Dispose() }
}

function Invoke-ClientCheck([string]$phase) {
$stdout = Join-Path $runRoot "$phase.log"
$stderr = Join-Path $runRoot "$phase.err.log"
Write-Output "Isolated client logs: $stdout; $stderr"
$arguments = @("tModLoader.dll", "-nosteam", "-tmlsavedirectory", ('"' + $runRoot + '"'), "-modpath", ('"' + $mods + '"'))
if ($WorldPath) { $arguments += "-skipselect" }
if ($SaveRoundTrip) { $arguments += @("-xianxia-save-probe", $phase) }
$client = Start-Process -FilePath $dotnetExe -ArgumentList $arguments -WorkingDirectory $engine -WindowStyle Hidden -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr
$enteredAt = $null
$timer = [Diagnostics.Stopwatch]::StartNew()
try {
    do {
        Start-Sleep -Milliseconds 500
        $log = Read-ClientLog $stdout
        $engineLog = Read-ClientLog (Join-Path $engine "tModLoader-Logs/client.log")
        if ($engineLog.Contains($runRoot)) { $log += "`n$engineLog" }
        # Normalize the localized tML milestones before checking packages and baseline isolation.
        $log = $log.Replace("自动加载中：", "Adding Content: ").Replace("完成最后步骤：", "Finalizing Content: ").Replace("添加合成配方", "Adding Recipes")
        $failed = ($log + (Read-ClientLog $stderr)) -match "MissingResourceException|Asset could not be found|An error occurred while loading XianXia"
        $loaded = $log -match "Adding Recipes" -and $log -match "Mod Load Completed" -and (
            $Baseline -or ($log -match "Adding Content: XianXia\b" -and $log -match "Finalizing Content: XianXia\b"))
        if ($loaded -and !$failed) {
            if ($ExpectedVersion) {
                $versions = [regex]::Matches($log, '(?m)Finalizing Content: XianXia(?: \([^\r\n]*?\))? v(\d+(?:\.\d+){1,3})\s*$')
                if (!$versions.Count) { throw "Missing XianXia client version in $runRoot" }
                foreach ($entry in $versions) {
                    $actual = $entry.Groups[1].Value
                    if ($actual -ne $ExpectedVersion.ToString()) {
                        throw "XianXia version mismatch. Expected $ExpectedVersion, observed $actual. See $runRoot"
                    }
                }
            }
            $languages = [regex]::Matches($log, '(?m)(?:^|\[tML\]: )Language: ([\w-]+)\s*$')
            if (!$languages.Count) { throw "Client did not report its language. See isolated logs in $runRoot" }
            foreach ($entry in $languages) {
                $actual = $entry.Groups[1].Value
                if ($actual -ne $Language) { throw "Client language mismatch. Expected $Language, observed $actual. See isolated logs in $runRoot" }
            }
        }
        if ($BossChecklistPackagePath -and $loaded) {
            if ($log -notmatch "Adding Content: Boss ?Checklist\b" -or $log -notmatch "Boss Checklist registered 12/12 XianXia bosses\.") {
                throw "Boss Checklist did not register all twelve XianXia bosses. See isolated logs in $runRoot"
            }
        }
        if ($Baseline -and $log -match "Adding Content: (?!(?:tModLoader|ModLoader \(tModLoader\))(?:\s|$))") {
            throw "The baseline unexpectedly loaded a mod. See isolated logs in $runRoot"
        }
        if ($WorldPath -and $loaded) {
            $world = "Loading World: $worldName, IsCloud=False,"
            $player = "Entering world with player: $playerName, IsCloud=False,"
            $start = $log.IndexOf($world, [StringComparison]::Ordinal)
            $entered = $start -ge 0 -and $log.IndexOf($player, $start, [StringComparison]::Ordinal) -gt $start
            if (($log + (Read-ClientLog $stderr)) -match '/(ERROR|FATAL)\]|Unhandled exception') {
                throw "Client runtime error during world entry. See $runRoot"
            }
            if ($entered -and $null -eq $enteredAt) { $enteredAt = $timer.Elapsed.TotalSeconds }
            $loaded = $entered -and !$client.HasExited -and ($timer.Elapsed.TotalSeconds - $enteredAt -ge 5)
            if ($SaveRoundTrip -and $loaded) {
                $loaded = if ($phase -eq "write") {
                    Test-Path -LiteralPath (Join-Path $runRoot "save-probe.txt") -PathType Leaf
                } else {
                    $log.Contains("XianXia save probe restored $expectedState") -and
                        $log.Contains("XianXia cultivation probe restored ") -and
                        $log.Contains("XianXia cloud probe equipment cycle passed") -and
                        $log.Contains("XianXia cloud probe Electrified application passed") -and
                        $log.Contains("XianXia cloud jump passed solo and stacked") -and
                        $log.Contains("XianXia wing flights passed 120 and 180") -and
                        $log.Contains("XianXia pets passed use repeat switch cancel") -and
                        $log.Contains("XianXia saved pet restored and dismissed: $SavePet") -and
                        $log.Contains("XianXia masks and robe appearance restored") -and
                        $log.Contains("XianXia decorations restored and recovered once: ") -and
                        $log.Contains("XianXia decoration pickup passed full, single slot and all: ") -and
                        $log.Contains("XianXia 12 bag rewards passed full inventory and pickup") -and
                        $log.Contains("XianXia 12 expert boss kills and bag pickups passed") -and
                        $log.Contains("XianXia worm body and tail kills passed four chains") -and
                        $log.Contains("XianXia worm retreat and reacquisition passed both chains")
                }
            }
        }
    } while (!$failed -and !$loaded -and !$client.HasExited -and $timer.Elapsed.TotalSeconds -lt $LoadWaitSeconds)

    if ($failed) {
        throw "Client reported a mod load error. See isolated logs in $runRoot"
    }
    if ($client.HasExited -and (!$loaded -or $client.ExitCode -ne 0)) {
        throw "Client exited before a successful load (exit code $($client.ExitCode)). See isolated logs in $runRoot"
    }
    if (!$loaded) {
        $lastMilestone = switch -Regex ($log) {
            "Entering world with player:" { "checking world entry"; break }
            "Loading World:" { "loading world"; break }
            "Adding Recipes" { "adding recipes"; break }
            "Finalizing Content:" { "finalizing mod content"; break }
            "Adding Content:" { "adding mod content"; break }
            "Finding Mods" { "finding mods"; break }
            "Device Created" { "graphics device created"; break }
            "Starting tModLoader client" { "client process started"; break }
            default { "no startup milestone recorded" }
        }
        throw "Client load did not complete within $LoadWaitSeconds seconds (last observed milestone: $lastMilestone). See isolated logs in $runRoot"
    }
    if ($WorldPath) { Write-Output "World entry passed for $playerName in $worldName ($Language)." }
    if ($Baseline) {
        Write-Output "tModLoader client baseline passed with no XianXia package."
    } elseif ($BossChecklistPackagePath) {
        Write-Output "tModLoader client smoke test passed: Boss Checklist registered all twelve XianXia bosses."
    } else {
        Write-Output "tModLoader client smoke test passed: XianXia loaded successfully."
    }
} finally {
    if (!$client.HasExited) { $client.Kill(); $client.WaitForExit() }
    $client.Dispose()
}
}

if ($SaveRoundTrip) {
    $marker = Join-Path $runRoot "save-probe.enabled"
    [IO.File]::WriteAllText($marker, $SavePet)
    try {
        Invoke-ClientCheck "write"
        $expectedState = [IO.File]::ReadAllText((Join-Path $runRoot "save-probe.txt"))
        if ($expectedState -notmatch '^[0-3],(True|False)$') { throw "Invalid save probe result" }
        Invoke-ClientCheck "read"
        Write-Output "Client save and reload passed: $expectedState"
    } finally { Remove-Item -LiteralPath $marker }
} else {
    Invoke-ClientCheck "client"
}
