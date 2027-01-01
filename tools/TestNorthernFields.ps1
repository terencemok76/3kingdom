# Use a separate Godot process and profile. Normal game audio stays untouched.
param(
    [ValidatePattern('^(0[1-9]|[1-3][0-9]|4[0-8])-[12]$')]
    [string]$Preview,
    [ValidateSet('NE','NW')][string]$Direction = 'NE',
    [ValidateSet('bf13c','bf13d','bf13e','bf13f','bf13g')][string]$Batch = 'bf13c'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$exe = $env:GODOT_PATH -replace '(?<!_console)\.exe$', '_console.exe'
if (-not $exe -or -not (Test-Path -LiteralPath $exe)) { throw 'Set GODOT_PATH to the Godot .NET executable.' }
if ($Preview) { $Batch = if ([int]$Preview.Substring(0,2) -gt 12) { 'bf13g' } elseif ([int]$Preview.Substring(0,2) -gt 9) { 'bf13f' } elseif ([int]$Preview.Substring(0,2) -gt 6) { 'bf13e' } elseif ([int]$Preview.Substring(0,2) -gt 3) { 'bf13d' } else { 'bf13c' } }
$profilePath = (New-Item -ItemType Directory -Force -Path (Join-Path $root "tmpbuild/$Batch/silent")).FullName
$oldAppData = $env:APPDATA
$oldLocal = $env:LOCALAPPDATA
try {
    $env:APPDATA = $env:LOCALAPPDATA = $profilePath
    $options = @('--audio-driver','Dummy','--path',$root,'--log-file',"$profilePath/run.log")
    if ($Preview) {
        $city, $slot = $Preview.Split('-')
        $folder = (Get-ChildItem -Directory "$root/scenes/battle/maps/cities" -Filter "${city}_*").Name
        $catalog = Get-Content -LiteralPath "$root/scenes/battle/maps/cities/$folder/battlefield.json" -Raw | ConvertFrom-Json
        $map = $catalog.fieldMaps[([int]$slot - 1)].id
        & $exe @options --windowed --resolution 1600x900 "res://scenes/battle/maps/cities/$folder/field/$map/$Direction.tscn"
    } else {
        & $exe @options --headless res://tests/FieldAtlasWindow.tscn -- "--$($Batch.ToLowerInvariant())"
        if ($LASTEXITCODE -ne 0 -or @(Select-String -LiteralPath "$profilePath/run.log" -Pattern "^$Batch PASS ").Count -ne $(if ($Batch -eq 'bf13g') {144} else {12})) {
            throw "Northern field validation failed. See $profilePath/run.log"
        }
    }
} finally {
    $env:APPDATA = $oldAppData
    $env:LOCALAPPDATA = $oldLocal
}

