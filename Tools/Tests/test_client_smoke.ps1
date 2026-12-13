$ErrorActionPreference = "Stop"
$tool = Join-Path $PSScriptRoot "../tmodloader_client_smoke_test.ps1"
$root = Join-Path ([IO.Path]::GetTempPath()) ("xianxia client " + [guid]::NewGuid().ToString("N"))
[IO.Directory]::CreateDirectory($root) | Out-Null
$engine = Join-Path $root "engine"
[IO.Directory]::CreateDirectory($engine) | Out-Null
New-Item -ItemType File -Path (Join-Path $engine "tModLoader.dll") | Out-Null
$package = Join-Path $root "fixture.tmod"
Set-Content -LiteralPath $package -Value "fixture package"
$checklist = Join-Path $root "checklist.tmod"
Set-Content -LiteralPath $checklist -Value "fixture checklist"
$engineLog = Join-Path $engine "client.log"
Set-Content -LiteralPath $engineLog -Value "unrelated log"
$nativeLog = Join-Path $engine "tModLoader-Logs/client.log"
[IO.Directory]::CreateDirectory((Split-Path $nativeLog)) | Out-Null
$dotnet = (Get-Process -Id $PID).Path
$fixture = @{ Launches = 0; Client = $null }
function Start-Process {
    param($FilePath, $ArgumentList, $WorkingDirectory, $WindowStyle, [switch]$PassThru, $RedirectStandardOutput, $RedirectStandardError)
    $fixture.Launches++
    $run = Split-Path $RedirectStandardOutput
    $config = Get-Content -Raw -LiteralPath (Join-Path $run "config.json") | ConvertFrom-Json
    foreach ($vendor in "Razer", "Corsair", "Logitech", "SteelSeries") {
        if ($config."Use${vendor}RGB" -ne $false) { throw "Isolated client must disable $vendor integration" }
    }
    $expectedLanguage = if ($fixture.Launches -gt 8) { "zh-Hans" } else { "en-US" }
    if ($config.Language -ne $expectedLanguage -or [version]$config.LastLaunchedTModLoaderVersion -le [version]"0.0") {
        throw "The isolated client must start with its language and first-run welcome preconfigured"
    }
    if ($ArgumentList[3] -ne ('"' + $run + '"') -or $ArgumentList[5] -ne ('"' + (Join-Path $run Mods) + '"')) {
        throw "Launch arguments must preserve spaces in both isolated paths"
    }
    $staged = Join-Path $run "Mods/XianXia.tmod"
    $enabled = (Get-Content -Raw -LiteralPath (Join-Path $run "Mods/enabled.json")).Trim()
    if ($fixture.Launches -in 7,8) {
        if ((Get-Content -Raw -LiteralPath $staged).Trim() -ne "fixture package" -or
            (Get-Content -Raw -LiteralPath (Join-Path $run "Mods/BossChecklist.tmod")).Trim() -ne "fixture checklist" -or
            $enabled -ne '["BossChecklist","XianXia"]') {
            throw "Compatibility run must stage and enable both packages"
        }
    } elseif ($fixture.Launches -le 4 -or $fixture.Launches -in 9,10 -or $fixture.Launches -ge 12) {
        if ((Get-Content -Raw -LiteralPath $staged).Trim() -ne "fixture package" -or $enabled -ne '["XianXia"]') {
            throw "The requested package was not staged and enabled"
        }
    } elseif ((Test-Path -LiteralPath $staged) -or $enabled -ne '[]') {
        throw "The baseline must start without the package or enabled mods"
    }
    $messages = @("Adding Content: XianXia", "Finalizing Content: XianXia", "Adding Recipes", "Mod Load Completed")
    if ($fixture.Launches -eq 3) { $messages = $messages[0..2] }
    if ($fixture.Launches -eq 5) { $messages = @("Adding Content: ModLoader (tModLoader) v2026.10.3.1") + $messages[2..3] }
    if ($fixture.Launches -eq 6) { $messages[0] = "Adding Content: Unexpected Workshop Mod" }
    if ($fixture.Launches -gt 8) {
        $name = if ($fixture.Launches -eq 10) { "XianXiaExtra" } else { "XianXia" }
        $messages = @("自动加载中：$name (XianXia Mod) v0.1.5", "完成最后步骤：$name (XianXia Mod) v0.1.5", "添加合成配方……", "Mod Load Completed in 2022ms")
    }
    if ($fixture.Launches -in 7,8) {
        $messages += "Adding Content: Boss Checklist v2.2.4"
        if ($fixture.Launches -eq 7) {
            Set-Content -LiteralPath $nativeLog -Value @("Launch Parameters: -tmlsavedirectory $run", "Boss Checklist registered 12/12 XianXia bosses.")
        } else {
            $messages += "Boss Checklist registered 11/12 XianXia bosses."
        }
    }
    if ($fixture.Launches -ge 18 -and $fixture.Launches -le 21) {
        if ($ArgumentList -notcontains "-skipselect") { throw "Missing world entry flag" }
        foreach ($file in "Players/Reader.plr", "Players/Reader.tplr", "Worlds/Probe.wld", "Worlds/Probe.twld") {
            if (!(Test-Path -LiteralPath (Join-Path $run $file))) { throw "Missing isolated fixture $file" }
        }
        $messages += "Loading World: Probe, IsCloud=False, Width: 4200"
        if ($fixture.Launches -ne 19) { $messages += "Entering world with player: Reader, IsCloud=False, Width: 4200" }
        if ($fixture.Launches -eq 20) { $messages += "[Main Thread/ERROR] [tML]: fixture error" }
        if ($fixture.Launches -eq 21) { $messages[-1] = "Entering world with player: ReaderExtra, IsCloud=False, Width: 4200" }
    }
    if ($fixture.Launches -ge 22) {
        $phase = if ($fixture.Launches % 2 -eq 0) { "write" } else { "read" }
        if ($ArgumentList[-1] -ne $phase -or $ArgumentList[-2] -ne "-xianxia-save-probe" -or
            !(Test-Path -LiteralPath (Join-Path $run "save-probe.enabled"))) { throw "Incorrect save probe launch" }
        $messages += "Loading World: SummonProbe, IsCloud=False, Width: 4200"
        $messages += "Entering world with player: Reader0, IsCloud=False, Width: 4200"
        if ($phase -eq "write") {
            $fixture.Run = $run
            [IO.File]::WriteAllText((Join-Path $run "save-probe.txt"), "1,True")
        } else {
            if ($run -ne $fixture.Run) { throw "Reload used a different directory" }
            $messages += "XianXia save probe restored 1,True"
            if ($fixture.Launches -ne 47) { $messages += "XianXia worm retreat and reacquisition passed both chains" }
            if ($fixture.Launches -ne 45) { $messages += "XianXia worm body and tail kills passed four chains" }
            if ($fixture.Launches -ne 43) { $messages += "XianXia 12 expert boss kills and bag pickups passed" }
            if ($fixture.Launches -ne 41) { $messages += "XianXia 12 bag rewards passed full inventory and pickup" }
            if ($fixture.Launches -ne 39) { $messages += "XianXia decoration pickup passed full, single slot and all: 17" }
            if ($fixture.Launches -ne 37) { $messages += "XianXia decorations restored and recovered once: 17" }
            if ($fixture.Launches -ne 35) { $messages += "XianXia masks and robe appearance restored" }
            if ($fixture.Launches -ne 33) { $messages += "XianXia pets passed use repeat switch cancel" }
            $pet = [IO.File]::ReadAllText((Join-Path $run "save-probe.enabled"))
            if ($fixture.Launches -eq 51) { $pet = "tablet" }
            $messages += "XianXia saved pet restored and dismissed: $pet"
            if ($fixture.Launches -ne 31) { $messages += "XianXia wing flights passed 120 and 180" }
            if ($fixture.Launches -ne 29) { $messages += "XianXia cloud jump passed solo and stacked" }
            if ($fixture.Launches -ne 27) { $messages += "XianXia cloud probe equipment cycle passed" }
            if ($fixture.Launches -ne 49) { $messages += "XianXia cloud probe Electrified application passed" }
            if ($fixture.Launches -ne 25) { $messages += "XianXia cultivation probe restored CultivationSnapshot" }
        }
    }
    if ($fixture.Launches -eq 15) { $messages = $messages -replace 'v0[.]1[.]5', 'v0.1.6' }
    if ($fixture.Launches -eq 17) { $messages[1] = "完成最后步骤：XianXia" }
    if ($fixture.Launches -eq 12) { $expectedLanguage = "en-US" }
    if ($fixture.Launches -eq 14) { $messages = @("Device Created", "Finding Mods...") }
    if ($fixture.Launches -ne 13) { $messages = @("[Main Thread/INFO] [tML]: Language: $expectedLanguage") + $messages }
    if ($fixture.Launches -eq 1 -or $fixture.Launches -eq 5) {
        Set-Content -LiteralPath $nativeLog -Value (@("Launch Parameters: -tmlsavedirectory $run") + $messages)
        $messages = @("Starting tModLoader client")
    }
    Set-Content -LiteralPath $RedirectStandardOutput -Value $messages
    if ($fixture.Launches -eq 2) { Set-Content -LiteralPath $RedirectStandardError -Value "MissingResourceException" }
    $fixture.Client = [pscustomobject]@{ HasExited = ($fixture.Launches -eq 4); ExitCode = 7; Disposed = $false }
    $fixture.Client | Add-Member ScriptMethod Kill { $this.HasExited = $true }
    $fixture.Client | Add-Member ScriptMethod WaitForExit {}
    $fixture.Client | Add-Member ScriptMethod Dispose { $this.Disposed = $true }
    return $fixture.Client
}

try {
    $options = @{ TModLoaderDir = $engine; DotNetPath = $dotnet; PackagePath = $package; SaveDir = $root; LoadWaitSeconds = 1 }
    $output = & $tool @options
    if ($output[-1] -notmatch "passed") { throw "Expected successful load" }
    if (!$fixture.Client.HasExited -or !$fixture.Client.Disposed) { throw "Successful run leaked its client process" }
    foreach ($expected in "reported a mod load error", "did not complete within 1 seconds (last observed milestone: adding recipes)", "exit code 7") {
        try {
            & $tool @options | Out-Null
            throw "Expected the run to fail with: $expected"
        } catch {
            if (!$_.Exception.Message.Contains($expected)) { throw }
        }
        if (!$fixture.Client.HasExited -or !$fixture.Client.Disposed) { throw "Failed run leaked its client process" }
    }
    $output = & $tool -Baseline -TModLoaderDir $engine -DotNetPath $dotnet -SaveDir $root -LoadWaitSeconds 1
    if ($output[-1] -notmatch "baseline passed") { throw "Expected successful baseline load" }
    try {
        & $tool -Baseline -TModLoaderDir $engine -DotNetPath $dotnet -SaveDir $root -LoadWaitSeconds 1 | Out-Null
        throw "Expected baseline contamination to fail"
    } catch {
        if (!$_.Exception.Message.Contains("baseline unexpectedly loaded a mod")) { throw }
    }
    if (!$fixture.Client.HasExited -or !$fixture.Client.Disposed) { throw "Failed baseline leaked its client process" }
    $output = & $tool @options -BossChecklistPackagePath $checklist
    if ($output[-1] -notmatch "registered all twelve") { throw "Expected successful compatibility load" }
    try {
        & $tool @options -BossChecklistPackagePath $checklist | Out-Null
        throw "Expected incomplete registrations to fail"
    } catch {
        if (!$_.Exception.Message.Contains("did not register all twelve")) { throw }
    }
    if (!$fixture.Client.HasExited -or !$fixture.Client.Disposed) { throw "Compatibility run leaked its client process" }
    $output = & $tool @options -Language zh-Hans
    if ($output[-1] -notmatch "passed") { throw "Expected Chinese load milestones" }
    try {
        & $tool @options -Language zh-Hans | Out-Null
        throw "Accepted a similarly named mod"
    } catch {
        if (!$_.Exception.Message.Contains("did not complete")) { throw }
    }
    try {
        & $tool -Baseline -Language zh-Hans -TModLoaderDir $engine -DotNetPath $dotnet -SaveDir $root -LoadWaitSeconds 1 | Out-Null
        throw "Accepted a contaminated Chinese baseline"
    } catch {
        if (!$_.Exception.Message.Contains("baseline unexpectedly loaded a mod")) { throw }
    }
    foreach ($expected in "Expected zh-Hans, observed en-US", "did not report its language", "last observed milestone: finding mods") {
        try {
            & $tool @options -Language zh-Hans | Out-Null
            throw "Unexpected client success"
        } catch {
            if (!$_.Exception.Message.Contains($expected)) { throw }
        }
        if (!$fixture.Client.HasExited -or !$fixture.Client.Disposed) { throw "Language check leaked its client process" }
    }
    $output = & $tool @options -Language zh-Hans -ExpectedVersion 0.1.6
    if ($output[-1] -notmatch "passed") { throw "Matching client version rejected" }
    foreach ($expected in "version mismatch", "Missing XianXia client version") {
        try {
            & $tool @options -Language zh-Hans -ExpectedVersion 0.1.6 | Out-Null
            throw "Accepted the wrong build"
        } catch {
            if (!$_.Exception.Message.Contains($expected)) { throw }
        }
        if (!$fixture.Client.HasExited -or !$fixture.Client.Disposed) { throw "Version check leaked its client process" }
    }
    foreach ($file in "Reader.plr", "Reader.tplr", "Probe.wld", "Probe.twld") {
        Set-Content -LiteralPath (Join-Path $root $file) -Value "fixture"
    }
    $entry = @{ PlayerPath = (Join-Path $root "Reader.plr"); WorldPath = (Join-Path $root "Probe.wld"); ExpectedVersion = "0.1.5"; Language = "zh-Hans" }
    $options.LoadWaitSeconds = 9
    $output = & $tool @options @entry
    if (!($output -match "World entry passed")) { throw "Missing world entry evidence" }
    $options.LoadWaitSeconds = 1
    foreach ($expected in "loading world", "runtime error", "checking world entry") {
        try {
            & $tool @options @entry | Out-Null
            throw "Invalid world entry accepted"
        } catch {
            if (!$_.Exception.Message.Contains($expected)) { throw }
        }
        if (!$fixture.Client.HasExited -or !$fixture.Client.Disposed) { throw "World entry check leaked its client process" }
    }
    try {
        & $tool @options @entry -SaveRoundTrip | Out-Null
        throw "Unexpected fixture accepted"
    } catch {
        if (!$_.Exception.Message.Contains("requires Reader0")) { throw }
    }
    foreach ($file in "Reader0.plr", "Reader0.tplr", "SummonProbe.wld", "SummonProbe.twld") {
        Set-Content -LiteralPath (Join-Path $root $file) -Value "fixture"
    }
    $entry.PlayerPath = Join-Path $root "Reader0.plr"
    $entry.WorldPath = Join-Path $root "SummonProbe.wld"
    $options.LoadWaitSeconds = 9
    $output = & $tool @options @entry -SaveRoundTrip
    if ($output[-1] -notmatch "save and reload passed" -or (Test-Path (Join-Path $fixture.Run "save-probe.enabled"))) {
        throw "Save round trip evidence or cleanup missing"
    }
    foreach ($case in @(
        @{ Launch = 25; Proof = "cultivation" },
        @{ Launch = 27; Proof = "equipment" },
        @{ Launch = 29; Proof = "jump" },
        @{ Launch = 31; Proof = "flight" },
        @{ Launch = 33; Proof = "pets" },
        @{ Launch = 35; Proof = "vanity" },
        @{ Launch = 37; Proof = "decorations" },
        @{ Launch = 39; Proof = "pickup" },
        @{ Launch = 41; Proof = "bags" },
        @{ Launch = 43; Proof = "kills" },
        @{ Launch = 45; Proof = "worm deaths" },
        @{ Launch = 47; Proof = "worm retreat" },
        @{ Launch = 49; Proof = "Electrified application" },
        @{ Launch = 51; Proof = "correct restored pet"; SavePet = "golem" }
    )) {
        $missingEvidence = $false
        $petOptions = if ($case.SavePet) { @{ SavePet = $case.SavePet } } else { @{} }
        try { & $tool @options @entry @petOptions -SaveRoundTrip | Out-Null }
        catch {
            if ($_.Exception.Message -notlike "Client load did not complete within *") { throw }
            $missingEvidence = $true
        }
        if (!$missingEvidence -or $fixture.Launches -ne $case.Launch) { throw "Missing $($case.Proof) proof accepted" }
    }
    $output = & $tool @options @entry -SaveRoundTrip -SavePet golem
    if ($output[-1] -notmatch "save and reload passed" -or $fixture.Launches -ne 53) { throw "Golem round trip failed" }
    if ((Get-ChildItem -LiteralPath $root -Directory -Filter "client-*").Count -ne 37) { throw "Runs shared a save directory" }
    if ((Get-Content -LiteralPath $engineLog) -ne "unrelated log") { throw "Unrelated log was modified" }
    Write-Output "Client smoke isolation, errors, baseline and complete/incomplete Boss Checklist registration verified."
} finally {
    $resolved = (Resolve-Path -LiteralPath $root).Path
    if ($resolved -eq $root) { Remove-Item -LiteralPath $resolved -Recurse -Force }
}
