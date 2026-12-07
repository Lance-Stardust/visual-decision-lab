$ErrorActionPreference = 'Stop'
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compilerPath)) {
    throw 'The 64-bit .NET Framework 4.x C# compiler is required on Windows.'
}
$buildDirectory = Join-Path $PSScriptRoot 'build'
New-Item -Path $buildDirectory -ItemType Directory -Force | Out-Null
$executablePath = Join-Path $buildDirectory 'VisualDecisionPrototype.exe'
$sourcePaths = (Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs').FullName
$manifestPath = Join-Path $PSScriptRoot 'app.manifest'
& $compilerPath /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 "/out:$executablePath" "/win32manifest:$manifestPath" /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Runtime.Serialization.dll $sourcePaths
if ($LASTEXITCODE -ne 0) { throw "Compiler exit code: $LASTEXITCODE" }
Write-Output "Compiled $($sourcePaths.Count) source files."
