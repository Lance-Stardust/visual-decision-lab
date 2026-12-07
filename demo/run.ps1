$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$src = Join-Path $repo 'project\src'
$compiler = @('Framework64', 'Framework') | ForEach-Object {
    Join-Path $env:WINDIR "Microsoft.NET\$_\v4.0.30319\csc.exe"
} | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
if (-not $compiler) { throw 'This demo requires Windows and the .NET Framework 4.x C# compiler.' }
$sources = @(
    (Join-Path $PSScriptRoot 'OfflineDemo.cs'),
    (Join-Path $src 'GroundHazardVision.cs'),
    (Join-Path $src 'BattleMemory.cs')
)
foreach ($source in $sources) {
    if (-not (Test-Path -LiteralPath $source -PathType Leaf)) { throw "Missing source: $source" }
}
$output = Join-Path ([IO.Path]::GetTempPath()) ('visual-decision-' + [guid]::NewGuid().ToString('N') + '.exe')
try {
    & $compiler /nologo /target:exe /codepage:65001 /r:System.Drawing.dll "/out:$output" @sources
    if ($LASTEXITCODE -ne 0) { throw "C# compiler returned $LASTEXITCODE" }
    & $output
    if ($LASTEXITCODE -ne 0) { throw "A demo expectation failed (exit $LASTEXITCODE)." }
} finally {
    if (Test-Path -LiteralPath $output -PathType Leaf) { Remove-Item -LiteralPath $output }
}
