# Compila MoonlySpaceWar.exe con el compilador de C# que ya trae Windows (.NET Framework 4).
# Uso:  powershell -ExecutionPolicy Bypass -File build.ps1
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$args = @("/nologo", "/nowarn:1690,649,219,414", "/codepage:65001", "/target:winexe", "/optimize+",
          "/out:MoonlySpaceWar.exe", "/r:System.Drawing.dll", "/r:System.Windows.Forms.dll")
if (Test-Path "assets\logo.ico") { $args += "/win32icon:assets\logo.ico" }          # icono del .exe
if (Test-Path "assets\logo.png") { $args += "/resource:assets\logo.png,logo.png" }  # logo dentro del panel
$args += "/resource:assets\orion.frag,orion.frag"                                      # fondo animado
$args += (Get-ChildItem src\*.cs | ForEach-Object { $_.FullName })
& $csc @args
if ($LASTEXITCODE -ne 0) { throw "Error al compilar" }
Write-Host "Listo: MoonlySpaceWar.exe"
