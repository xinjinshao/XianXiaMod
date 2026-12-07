param(
    [Parameter(Mandatory)][string]$TModLoaderDir,
    [Parameter(Mandatory)][string]$PackagePath,
    [string]$DotNetPath = "dotnet",
    [string]$SaveDir = (Join-Path $PSScriptRoot "../.tml-test"),
    [ValidateRange(1, 3600)][int]$LoadWaitSeconds = 90
)

$ErrorActionPreference = "Stop"
$engine = (Resolve-Path -LiteralPath $TModLoaderDir).Path
$package = (Resolve-Path -LiteralPath $PackagePath).Path
$dotnetExe = (Get-Command $DotNetPath -CommandType Application -ErrorAction Stop).Source
if (!(Test-Path -LiteralPath (Join-Path $engine "tModLoader.dll") -PathType Leaf)) {
    throw "Missing tModLoader.dll in $engine"
}
if (!(Test-Path -LiteralPath $package -PathType Leaf) -or [IO.Path]::GetExtension($package) -ne ".tmod") {
    throw "Expected a XianXia .tmod package: $package"
}

$runRoot = Join-Path ([IO.Path]::GetFullPath($SaveDir)) ("client-" + [guid]::NewGuid().ToString("N"))
$mods = Join-Path $runRoot "Mods"
[IO.Directory]::CreateDirectory($mods) | Out-Null
Copy-Item -LiteralPath $package -Destination (Join-Path $mods "XianXia.tmod")
'["XianXia"]' | Set-Content -LiteralPath (Join-Path $mods "enabled.json") -Encoding UTF8
$stdout = Join-Path $runRoot "client.log"
$stderr = Join-Path $runRoot "client.err.log"
Write-Output "Isolated client logs: $stdout; $stderr"

function Read-ClientLog([string]$Path) {
    if (!(Test-Path -LiteralPath $Path)) { return "" }
    $stream = [IO.File]::Open($Path, "Open", "Read", "ReadWrite")
    $reader = [IO.StreamReader]::new($stream)
    try { return $reader.ReadToEnd() } finally { $reader.Dispose() }
}

$arguments = @("tModLoader.dll", "-nosteam", "-tmlsavedirectory", ('"' + $runRoot + '"'), "-modpath", ('"' + $mods + '"'))
$client = Start-Process -FilePath $dotnetExe -ArgumentList $arguments -WorkingDirectory $engine -WindowStyle Hidden -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr
$timer = [Diagnostics.Stopwatch]::StartNew()
try {
    do {
        Start-Sleep -Milliseconds 500
        $log = Read-ClientLog $stdout
        $failed = ($log + (Read-ClientLog $stderr)) -match "MissingResourceException|Asset could not be found|An error occurred while loading XianXia"
        $loaded = $log -match "Adding Content: XianXia" -and $log -match "Finalizing Content: XianXia" -and $log -match "Adding Recipes" -and $log -match "Mod Load Completed"
    } while (!$failed -and !$loaded -and !$client.HasExited -and $timer.Elapsed.TotalSeconds -lt $LoadWaitSeconds)

    if ($failed) {
        throw "Client reported a mod load error. See isolated logs in $runRoot"
    }
    if ($client.HasExited -and (!$loaded -or $client.ExitCode -ne 0)) {
        throw "Client exited before a successful load (exit code $($client.ExitCode)). See isolated logs in $runRoot"
    }
    if (!$loaded) {
        throw "Client load did not complete within $LoadWaitSeconds seconds. See isolated logs in $runRoot"
    }
    Write-Output "tModLoader client smoke test passed: XianXia loaded successfully."
} finally {
    if (!$client.HasExited) { $client.Kill(); $client.WaitForExit() }
    $client.Dispose()
}
