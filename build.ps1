$ErrorActionPreference = 'Stop'
$dir = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $dir

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) {
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path $csc)) {
    Write-Host 'Не найден компилятор C# (.NET Framework 4).'
    exit 1
}

$sources = @(
    'Core.cs', 'Hardware.cs', 'Controls.cs',
    'MainForm.cs', 'AddGameForm.cs', 'ScanForm.cs', 'GameScanner.cs',
    'SteamWeb.cs', 'OnlineForm.cs', 'Program.cs'
)

& $csc /nologo /codepage:65001 /target:winexe /optimize+ '/out:Проверка требований.exe' `
    /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
    /r:System.Management.dll /r:System.Web.Extensions.dll $sources

if ($LASTEXITCODE -ne 0) {
    Write-Host ''
    Write-Host 'Ошибка сборки.'
    exit 1
}

Write-Host ''
Write-Host 'Готово: Проверка требований.exe'
