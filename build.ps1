# Baut VCacheTrayLite.exe und VCacheTrayLite-Setup.exe mit dem in Windows enthaltenen C#-Compiler (.NET Framework 4.x).
# Kein Visual Studio / .NET SDK noetig.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "csc.exe nicht gefunden: $csc" }

$refs = '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.ServiceProcess.dll'
New-Item -ItemType Directory -Force dist | Out-Null

& $csc /nologo /optimize+ /target:winexe /win32manifest:src\app.manifest /win32icon:src\app.ico `
    /main:VCacheTrayLite.Program /out:dist\VCacheTrayLite.exe @refs src\VCacheTrayLite.cs src\Installer.cs
if ($LASTEXITCODE) { throw 'Build der App fehlgeschlagen' }

& $csc /nologo /optimize+ /target:winexe /win32manifest:src\app.manifest /win32icon:src\app.ico `
    /main:VCacheTrayLite.SetupProgram /resource:dist\VCacheTrayLite.exe,VCacheTrayLite.exe `
    /out:dist\VCacheTrayLite-Setup.exe @refs src\Setup.cs src\Installer.cs src\VCacheTrayLite.cs
if ($LASTEXITCODE) { throw 'Build des Setups fehlgeschlagen' }

Get-ChildItem dist\*.exe | ForEach-Object { '{0}  {1}' -f (Get-FileHash $_ -Algorithm SHA256).Hash, $_.Name }
