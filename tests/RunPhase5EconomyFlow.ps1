param([string]$Godot = $env:GODOT_PATH)

$ErrorActionPreference = 'Stop'
if (!$Godot) { throw 'Set GODOT_PATH or pass -Godot with the Godot .NET executable.' }
$root = Split-Path $PSScriptRoot -Parent
$scratch = Join-Path $root 'tmpbuild'
$profilePath = Join-Path $scratch 'phase5-profile'
New-Item -ItemType Directory -Path $profilePath -Force | Out-Null
$marker = Join-Path $scratch '.gdignore'
if (!(Test-Path -LiteralPath $marker)) { New-Item -ItemType File -Path $marker | Out-Null }
dotnet build (Join-Path $root 'ThreeKingdom.csproj') --no-restore -v:q
if ($LASTEXITCODE -ne 0) { throw 'Godot project build failed.' }

$original = $env:APPDATA
try {
    $env:APPDATA = $profilePath
    $log = Join-Path $scratch "phase5-flow-$PID.log"
    # Piping also waits for the Windows GUI executable to finish writing the log.
    & $Godot --headless --path $root --quit-after 600 --log-file $log res://tests/Phase5EconomyFlow.tscn | Out-Host
    if ($LASTEXITCODE -ne 0 -or !(Select-String -LiteralPath $log -Pattern '^PHASE5_FLOW PASS$' -Quiet) -or
        (Select-String -LiteralPath $log -Pattern '^(SCRIPT )?ERROR:' -Quiet)) {
        throw "Phase 5 flow failed. See $log"
    }
} finally {
    $env:APPDATA = $original
}
