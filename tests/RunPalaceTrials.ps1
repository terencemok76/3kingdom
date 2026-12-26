param([string]$Godot = $env:GODOT_PATH, [switch]$SkipBuild, [int[]]$Case = @(1,2,3,4,5,6))
$ErrorActionPreference = 'Stop'
if (!$Godot) { throw 'Pass -Godot with the Godot .NET executable.' }
$root = Split-Path $PSScriptRoot -Parent
$output = Join-Path $root "tmpbuild/phase7125/g8-$([Guid]::NewGuid())"
$trials = @{
    1 = @('--force=3000')
    2 = @('--force=3000','--mixed')
    3 = @('--force=6000','--mixed')
    4 = @('--force=9000','--mixed','--siege','--g8')
    5 = @('--force=9000','--mixed','--siege','--northwest','--g8')
    6 = @('--force=6000','--mixed','--g8')
    7 = @('--force=3000','--mixed','--extended')
    8 = @('--force=6000','--mixed','--extended')
    9 = @('--force=9000','--mixed','--siege','--extended')
    10 = @('--force=9000','--mixed','--siege','--northwest','--extended')
    11 = @('--force=9000','--mixed','--siege','--northwest','--remnant-check','--trace-actions')
}
if (!$SkipBuild) {
    dotnet build (Join-Path $root 'ThreeKingdom.csproj') --no-restore -v:q
    if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
}
$original = $env:APPDATA
try {
    Write-Output "G8 output $output"
    foreach ($id in $Case) {
        if (!$trials.ContainsKey($id)) { throw "Unknown case $id" }
        $env:APPDATA = (New-Item -ItemType Directory -Path (Join-Path $output $id)).FullName
        $log = Join-Path $env:APPDATA 'trial.log'
        $options = $trials[$id]
        $frameLimit = if ('--extended' -in $options) { 60000 } else { 20000 }
        & $Godot --headless --fixed-fps 10 --path $root --quit-after $frameLimit --log-file $log res://tests/Phase7125Flow.tscn -- --palace --g7 @options 2>&1 | Tee-Object -FilePath "$log.console" | Out-Host
        if ($LASTEXITCODE -ne 0 -or !(Select-String -LiteralPath $log -Pattern '^FLOW25 PASS$' -Quiet) -or
            (Select-String -LiteralPath $log,"$log.console" -Pattern '^(SCRIPT )?ERROR:' -Quiet)) { throw "Failed case $id, see $log" }
        if (('--g8' -in $options -or '--extended' -in $options) -and !(Select-String -LiteralPath $log -Pattern '^G8 PASS$' -Quiet)) {
            throw "Missing continuation for case $id"
        }
        $period = 1
        if ('--remnant-check' -in $options -and !(Select-String -LiteralPath $log -Pattern '^G9 REMNANT PASS$' -Quiet)) {
            throw "Missing remnant check for case $id"
        }
        $rows = foreach ($line in Get-Content -LiteralPath $log) {
            if ($line -match '^G8 restored ') { $period++ }
            if ($line -match '^G7 (\w+) (\d+) (\w+) A=(\d+) D=(\d+) G=(\d+) actions=(\d+) exposed=(\d+) empty=(\d+) stock=(\d*)/(\d*) breach=(\d+) ') {
                [pscustomobject]@{Case=$id; Period=$period; Status=$Matches[1]; Turn=$Matches[2]; Map=$Matches[3];
                    Attackers=$Matches[4]; Defenders=$Matches[5]; Guards=$Matches[6]; Actions=$Matches[7];
                    Exposed=$Matches[8]; Empty=$Matches[9]; Arrows=$Matches[10]; Medicine=$Matches[11]; Breach=$Matches[12]}
            }
        }
        if (!$rows -or $rows[-1].Status -notin 'attack','defense','draw','limit','month') { throw "Missing outcome for case $id" }
        $rows | Export-Csv -LiteralPath (Join-Path $output 'trials.csv') -Append
    }
} finally {
    $env:APPDATA = $original
}
