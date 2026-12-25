param([string]$Godot = $env:GODOT_PATH, [switch]$Rendered, [switch]$SkipBuild)

$ErrorActionPreference = 'Stop'
if (!$Godot) { throw 'Pass -Godot with the Godot .NET executable.' }
$root = Split-Path $PSScriptRoot -Parent
$profilePath = Join-Path $root "tmpbuild/phase7125/$([Guid]::NewGuid())"
New-Item -ItemType Directory -Path $profilePath -Force | Out-Null
$log = Join-Path $profilePath 'flow.log'
if (!$SkipBuild) {
    dotnet build (Join-Path $root 'ThreeKingdom.csproj') --no-restore -v:q
    if ($LASTEXITCODE -ne 0) { throw 'Godot build failed.' }
}

$original = $env:APPDATA
try {
    $env:APPDATA = $profilePath
    $mode = @('--headless')
    if ($Rendered) {
        $mode = @('--resolution','1280x720','--rendering-method','gl_compatibility','--audio-driver','Dummy')
    }
    Write-Output "Phase 7.1.25 output $profilePath"
    & $Godot @mode --max-fps 60 --path $root --quit-after 15000 --log-file $log res://tests/Phase7125Flow.tscn | Out-Host
    if ($LASTEXITCODE -ne 0 -or !(Select-String -LiteralPath $log -Pattern '^FLOW25 PASS$' -Quiet) -or
        (Select-String -LiteralPath $log -Pattern '^(SCRIPT )?ERROR:' -Quiet)) {
        throw "Phase 7.1.25 flow failed. See $log"
    }
} finally {
    $env:APPDATA = $original
}
