param(
    [switch]$Test
)

$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
$outputDirectory = Join-Path $projectRoot 'dist'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path -LiteralPath $compiler)) {
    throw 'Windows with .NET Framework 4.x is required to build this application.'
}

New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
$program = Join-Path $outputDirectory 'FileAssociationCleaner.exe'
& $compiler /nologo /warnaserror /target:winexe /platform:anycpu /optimize+ /codepage:65001 `
    "/win32icon:$projectRoot\src\Cleaner.ico" `
    "/win32manifest:$projectRoot\src\app.manifest" `
    "/out:$program" /r:System.Windows.Forms.dll /r:System.Drawing.dll `
    "$projectRoot\src\Associations.cs" "$projectRoot\src\Program.cs"
if ($LASTEXITCODE -ne 0) {
    throw 'Application compilation failed.'
}

if ($Test) {
    $testDirectory = Join-Path $outputDirectory ('test-' + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $testDirectory | Out-Null
    $testProgram = Join-Path $testDirectory 'SmokeTest.exe'
    & $compiler /nologo /warnaserror /target:exe /codepage:65001 "/out:$testProgram" `
        "$projectRoot\src\Associations.cs" "$projectRoot\tests\SmokeTest.cs"
    if ($LASTEXITCODE -ne 0) {
        throw 'Smoke test compilation failed.'
    }
    Set-Content -LiteralPath (Join-Path $testDirectory 'blocked-root') -Value 'Block directory creation for the backup-failure test.'
    & $testProgram $testDirectory
    if ($LASTEXITCODE -ne 0) {
        throw 'Smoke tests failed.'
    }
}

Get-Item -LiteralPath $program | Select-Object Name, Length
Get-FileHash -LiteralPath $program -Algorithm SHA256
