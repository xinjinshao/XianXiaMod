param(
    [Parameter(Mandatory)] [string] $TModLoaderDir,
    [Parameter(Mandatory)] [string] $DotNetPath,
    [Parameter(Mandatory)] [string] $PackagePath,
    [string] $PythonPath = 'python'
)

$ErrorActionPreference = 'Stop'
$verifier = Join-Path $PSScriptRoot 'verify_registered_summons.py'
$commonArgs = @('--dotnet', $DotNetPath, '--tml', $TModLoaderDir, '--package', $PackagePath,
    '--difficulty', '1', '--language', 'zh-Hans', '--timeout', '420')
$routes = @('RebuildHeaven', 'SeverHeaven', 'AcceptStarAbyss')

function Invoke-HoneyAudit([string[]] $AuditArguments) {
    $output = & $PythonPath $verifier @commonArgs @AuditArguments 2>&1
    $exitCode = $LASTEXITCODE
    $output | ForEach-Object { Write-Host $_ }
    if ($exitCode -ne 0) {
        throw "Honey world audit failed with exit code $exitCode"
    }
    $roots = @($output | ForEach-Object {
        if ("$_" -match '^Isolated summon run: (.+)$') { $Matches[1] }
    })
    if ($roots.Count -ne 1) {
        throw 'Expected one isolated audit directory'
    }
    return $roots[0]
}

$generated = Invoke-HoneyAudit @(
    '--generate-world', '--world-size', '1', '--seed', 'not the bees', '--require-special-world', 'NotTheBeesWorld',
    '--scope', 'gold-chest', '--require-gold-supplies'
)
$world = Join-Path $generated 'save/Worlds/SummonProbe.wld'
$full = Invoke-HoneyAudit @('--world', $world, '--require-foundation-archives', '--save-route-archives')
$archives = Join-Path $full 'save/XianXia/RouteWorlds'
$characters = @()
foreach ($route in $routes) {
    $archive = Join-Path $archives "$route.wld"
    $restart = Invoke-HoneyAudit @('--world', $archive, '--scope', 'route-world', '--expect-route', $route)
    $report = Get-Content -LiteralPath (Join-Path $restart 'save/XianXia/summon-audit.json') -Raw | ConvertFrom-Json
    if ($report.checks -notcontains 'native route archive loaded seed not the bees; hive=True') {
        throw "Route archive did not retain the honey seed and flag: $route"
    }
    $equipped = @(Get-ChildItem -LiteralPath (Join-Path $restart 'save/XianXia/RouteRewardEquippedCharacter') -Filter '*.plr')
    if ($equipped.Count -ne 1) {
        throw "Expected one equipped character from the restart of $route"
    }
    $characters += @('--route-character', $equipped[0].FullName)
}
foreach ($route in $routes) {
    $archive = Join-Path $archives "$route.wld"
    $null = Invoke-HoneyAudit (@('--world', $archive, '--scope', 'route-world', '--expect-route', $route) + $characters)
}
