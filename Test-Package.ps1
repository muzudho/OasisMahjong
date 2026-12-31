param([string]$Package = (Join-Path $PSScriptRoot 'artifacts/package'))
$ErrorActionPreference = 'Stop'
$packagePath = [IO.Path]::GetFullPath($Package)
$room = Join-Path $packagePath 'OasisMahjong.exe'
$root = Join-Path $PSScriptRoot ('artifacts/test-' + [Guid]::NewGuid().ToString('N'))
$previous = $env:GAMEOASIS_DATA_DIRECTORY
$env:GAMEOASIS_DATA_DIRECTORY = $root
function RunRoom([string]$arguments, [int]$expected = 0) {
    $process = Start-Process $room -ArgumentList $arguments -NoNewWindow -PassThru
    if (!$process.WaitForExit(90000)) {
        $process.Kill($true)
        throw '対局室がタイムアウトしました。'
    }
    if ($process.ExitCode -ne $expected) { throw "テスト失敗 $arguments" }
}
try {
    dotnet (Join-Path $packagePath 'engines/Bakelite/KifuwarabeMahjongBakelite.dll') --self-test
    if ($LASTEXITCODE) { throw 'エンジンのテスト失敗' }
    RunRoom '--register-package'
    RunRoom '--register-package'
    $apps = Get-Content "$root/local-applications.local.json" -Raw | ConvertFrom-Json
    $players = (Get-Content "$root/Players/player-list.json" -Raw | ConvertFrom-Json).players
    if (@($apps).Count -ne 1 -or $players.Count -ne 2) { throw '登録件数が違います。' }
    $request = Join-Path $root "launch.json"
    @{schemaVersion=1; requestId="mahjong-ui"; engines=@(); entries=@(); humanEntries=@(
        @{id="east"; name="A"},@{id="south"; name="B"}
    )} | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $request -Encoding utf8NoBOM
    RunRoom ('--test-launch "' + $root + '/missing.json"') 1
    $report = "$root/reports/oasismahjong-local/record-folders.json"
    Move-Item -LiteralPath "$root/reports" -Destination "$root/first-reports"
    RunRoom ('--test-launch "' + $request + '"')
    if (!(Test-Path $report)) { throw "保存先レポートの再作成失敗" }
    $env:GAMEOASIS_DATA_DIRECTORY = $request
    RunRoom ('--test-launch "' + $request + '"')
    $env:GAMEOASIS_DATA_DIRECTORY = $root
    RunRoom ('--test-ui "' + $root + '"')
    if (!(Test-Path "$root/ui-game/*/record.json")) { throw '対局記録がありません。' }
    Write-Host "OK $root"
}
finally { $env:GAMEOASIS_DATA_DIRECTORY = $previous }
