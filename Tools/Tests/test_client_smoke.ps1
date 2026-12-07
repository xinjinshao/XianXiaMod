$ErrorActionPreference = "Stop"
$tool = Join-Path $PSScriptRoot "../tmodloader_client_smoke_test.ps1"
$root = Join-Path ([IO.Path]::GetTempPath()) ("xianxia client " + [guid]::NewGuid().ToString("N"))
[IO.Directory]::CreateDirectory($root) | Out-Null
$engine = Join-Path $root "engine"
[IO.Directory]::CreateDirectory($engine) | Out-Null
New-Item -ItemType File -Path (Join-Path $engine "tModLoader.dll") | Out-Null
$package = Join-Path $root "fixture.tmod"
Set-Content -LiteralPath $package -Value "fixture package"
$engineLog = Join-Path $engine "client.log"
Set-Content -LiteralPath $engineLog -Value "unrelated log"
$dotnet = (Get-Process -Id $PID).Path
$fixture = @{ Launches = 0; Client = $null }
function Start-Process {
    param($FilePath, $ArgumentList, $WorkingDirectory, $WindowStyle, [switch]$PassThru, $RedirectStandardOutput, $RedirectStandardError)
    $fixture.Launches++
    $run = Split-Path $RedirectStandardOutput
    if ($ArgumentList[3] -ne ('"' + $run + '"') -or $ArgumentList[5] -ne ('"' + (Join-Path $run Mods) + '"')) {
        throw "Launch arguments must preserve spaces in both isolated paths"
    }
    if ((Get-Content -Raw -LiteralPath (Join-Path $run "Mods/XianXia.tmod")).Trim() -ne "fixture package") {
        throw "The requested package was not staged"
    }
    if ((Get-Content -Raw -LiteralPath (Join-Path $run "Mods/enabled.json") | ConvertFrom-Json) -ne "XianXia") {
        throw "The requested mod was not enabled in the isolated save"
    }
    $messages = @("Adding Content: XianXia", "Finalizing Content: XianXia", "Adding Recipes", "Mod Load Completed")
    if ($fixture.Launches -eq 3) { $messages = $messages[0..2] }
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
    foreach ($expected in "reported a mod load error", "did not complete within 1 seconds", "exit code 7") {
        try {
            & $tool @options | Out-Null
            throw "Expected the run to fail with: $expected"
        } catch {
            if (!$_.Exception.Message.Contains($expected)) { throw }
        }
        if (!$fixture.Client.HasExited -or !$fixture.Client.Disposed) { throw "Failed run leaked its client process" }
    }
    if ((Get-ChildItem -LiteralPath $root -Directory -Filter "client-*").Count -ne 4) { throw "Runs shared a save directory" }
    if ((Get-Content -LiteralPath $engineLog) -ne "unrelated log") { throw "Unrelated log was modified" }
    Write-Output "Client smoke isolation, success, resource error, timeout and failed exit verified."
} finally {
    $resolved = (Resolve-Path -LiteralPath $root).Path
    if ($resolved -eq $root) { Remove-Item -LiteralPath $resolved -Recurse -Force }
}
