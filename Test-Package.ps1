param([string]$Package = (Join-Path $PSScriptRoot 'artifacts/package'))
$ErrorActionPreference = 'Stop'
$packagePath = [IO.Path]::GetFullPath($Package)
$room = Join-Path $packagePath 'OasisMahjong.exe'
$root = Join-Path $PSScriptRoot ('artifacts/test-' + [Guid]::NewGuid().ToString('N'))
$previous = $env:GAMEOASIS_DATA_DIRECTORY
$env:GAMEOASIS_DATA_DIRECTORY = $root
function RunRoom([string]$arguments) {
    $process = Start-Process $room -ArgumentList $arguments -NoNewWindow -PassThru
    if (!$process.WaitForExit(90000)) {
        $process.Kill($true)
        throw '対局室がタイムアウトしました。'
    }
    if ($process.ExitCode) { throw "テスト失敗 $arguments" }
}
try {
    dotnet (Join-Path $packagePath 'engines/Bakelite/KifuwarabeMahjongBakelite.dll') --self-test
    if ($LASTEXITCODE) { throw 'エンジンのテスト失敗' }
    RunRoom '--register-package'
    RunRoom '--register-package'
    $apps = Get-Content "$root/local-applications.local.json" -Raw | ConvertFrom-Json
    $players = (Get-Content "$root/Players/player-list.json" -Raw | ConvertFrom-Json).players
    if (@($apps).Count -ne 1 -or $players.Count -ne 2) { throw '登録件数が違います。' }
    RunRoom ('--test-ui "' + $root + '"')
    if (!(Test-Path "$root/ui-game/*/record.json")) { throw '対局記録がありません。' }
    Write-Host "OK $root"
}
finally { $env:GAMEOASIS_DATA_DIRECTORY = $previous }
