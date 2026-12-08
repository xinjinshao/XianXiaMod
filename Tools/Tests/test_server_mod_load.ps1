$ErrorActionPreference = "Stop"
$scriptPath = Join-Path $PSScriptRoot "../verify_build.ps1"
$tokens = $null
$parseErrors = $null
$scriptAst = [System.Management.Automation.Language.Parser]::ParseFile($scriptPath, [ref]$tokens, [ref]$parseErrors)
if ($parseErrors) { throw ($parseErrors -join "`n") }
$functionAst = $scriptAst.Find({
    param($node)
    $node -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq "Test-ServerModLoad"
}, $false)
if (!$functionAst) { throw "Missing Test-ServerModLoad" }
. ([scriptblock]::Create($functionAst.Extent.Text))

$save = "C:\isolated runs\run-123\save"
$console = "Adding Content: Boss Checklist v2.2.4`r`nFinalizing Content: Boss Checklist v2.2.4"
$adding = "[05:06:33.103] [Main Thread/INFO] [tML]: Adding Content: BossChecklist (Boss Checklist) v2.2.4"
$finalizing = "[05:06:34.314] [Main Thread/INFO] [tML]: Finalizing Content: BossChecklist (Boss Checklist) v2.2.4"
$location = "[05:06:23.940] [Main Thread/INFO] [tML]: Saves Are Located At: $save"
$native = "$location`r`n$adding`r`n$finalizing"

if (!(Test-ServerModLoad $console $native $save BossChecklist BossChecklist)) { throw "Internal name should match the current native log" }
if (!(Test-ServerModLoad $console "" $save BossChecklist "Boss Checklist")) { throw "Explicit display name should still work" }
if (Test-ServerModLoad $console $native "$save-old" BossChecklist BossChecklist) { throw "Stale native log must not prove a load" }
if (Test-ServerModLoad $console "$location`r`n$adding" $save BossChecklist BossChecklist) { throw "Adding content alone must not prove a load" }
if (Test-ServerModLoad "" ($native.Replace("BossChecklist (", "BossChecklistExtra (")) $save BossChecklist BossChecklist) { throw "A different internal name must not match" }
if (Test-ServerModLoad ($console.Replace("Boss Checklist v", "Boss Checklist Extra v")) "" $save BossChecklist "Boss Checklist") { throw "Display-name prefixes must not match" }
"Server mod load detection verified (6 checks)."
