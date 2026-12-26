param([string]$Godot = $env:GODOT_PATH, [switch]$SkipBuild)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
if (!$SkipBuild) {
    dotnet build (Join-Path $root 'ThreeKingdom.csproj') --no-restore -v:q
    if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
}
$old = $env:APPDATA
try {
    foreach ($case in 'MOD','FALLBACK') {
        $env:APPDATA = (New-Item -ItemType Directory -Path (Join-Path $root "tmpbuild/pack-$([guid]::NewGuid())")).FullName
        $log = Join-Path $env:APPDATA 'test.log'
        $options = if ($case -eq 'FALLBACK') { '--invalid' } else { '--valid' }
        & $Godot --headless --path $root --log-file $log --quit-after 1000 res://tests/StoryContentFlow.tscn -- $options 2>&1 | Out-Host
        if ($LASTEXITCODE -ne 0 -or !(Select-String -LiteralPath $log -Pattern "^PACK $case PASS$" -Quiet)) {
            throw "Failed $case. See $log"
        }
        if ($case -eq 'MOD') {
            foreach ($phase in 'managed','restored') {
                $log = Join-Path $env:APPDATA "$phase.log"
                & $Godot --headless --path $root --log-file $log --quit-after 1000 res://tests/StoryContentFlow.tscn -- "--$phase" 2>&1 | Out-Host
                if ($LASTEXITCODE -ne 0 -or !(Select-String -LiteralPath $log -Pattern "^PACK $phase PASS$" -Quiet)) {
                    throw "Failed $phase. See $log"
                }
            }
        }
    }
} finally { $env:APPDATA = $old }
