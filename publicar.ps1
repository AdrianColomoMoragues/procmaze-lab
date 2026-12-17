<#
.SYNOPSIS
  Genera la versión instalable de ProcMaze Lab.

.DESCRIPTION
  1. Publica la app para Windows x64 con .NET incluido (perfil Windows-x64.pubxml)
     en publicacion\ProcMazeLab\.
  2. Crea publicacion\ProcMazeLab-<versión>-win-x64.zip (versión portable: descomprimir y abrir).
  3. Si Inno Setup (6 o posterior) está instalado, crea también el instalador
     publicacion\ProcMazeLab-<versión>-instalador.exe (instalador\ProcMazeLab.iss).

  El .zip y el instalador son los archivos que se suben a GitHub → Releases.

.EXAMPLE
  .\publicar.ps1
  .\publicar.ps1 -Version 0.2.0

  Si PowerShell no deja ejecutar scripts:
  powershell -ExecutionPolicy Bypass -File .\publicar.ps1
#>
param(
    [string]$Version = "0.1.0"
)

$ErrorActionPreference = "Stop"
$raiz = $PSScriptRoot
$salida = Join-Path $raiz "publicacion"
$carpetaApp = Join-Path $salida "ProcMazeLab"
$proyecto = Join-Path $raiz "Aplicacion_WPF\Aplicacion_WPF.csproj"

Write-Host "== ProcMaze Lab $Version ==" -ForegroundColor Yellow

# 1. Publicar (se borra la publicación anterior para no mezclar versiones)
if (Test-Path $carpetaApp) { Remove-Item $carpetaApp -Recurse -Force }
Write-Host "Publicando la app (la primera vez descarga .NET para Windows x64 y tarda un poco)..."
dotnet publish $proyecto -p:PublishProfile=Windows-x64 -p:Version=$Version
if ($LASTEXITCODE -ne 0) { throw "dotnet publish ha fallado: revisa los errores de arriba." }

# El README va junto al .exe, para tener a mano los requisitos (el proyecto de Python)
Copy-Item (Join-Path $raiz "README.md") $carpetaApp

# 2. Versión portable en .zip
$zip = Join-Path $salida "ProcMazeLab-$Version-win-x64.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $carpetaApp "*") -DestinationPath $zip
Write-Host "Portable: $zip" -ForegroundColor Green

# 3. Instalador con Inno Setup (opcional): se busca cualquier versión (Inno Setup 6, 7...),
#    primero en las carpetas de instalación habituales y después en el PATH
$carpetas = @("$env:ProgramFiles", "${env:ProgramFiles(x86)}", "$env:LOCALAPPDATA\Programs") | Where-Object { $_ -and (Test-Path $_) }
$iscc = Get-ChildItem -Path $carpetas -Filter "Inno Setup*" -Directory -ErrorAction SilentlyContinue |
    Sort-Object Name -Descending |
    ForEach-Object { Join-Path $_.FullName "ISCC.exe" } |
    Where-Object { Test-Path $_ } |
    Select-Object -First 1
if (-not $iscc) {
    $iscc = (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source
}

if ($iscc) {
    Write-Host "Creando el instalador con $iscc"
    & $iscc "/DVersion=$Version" (Join-Path $raiz "instalador\ProcMazeLab.iss")
    if ($LASTEXITCODE -ne 0) { throw "Inno Setup ha fallado: revisa los errores de arriba." }
    Write-Host "Instalador: $(Join-Path $salida "ProcMazeLab-$Version-instalador.exe")" -ForegroundColor Green
}
else {
    Write-Host "No se ha creado el instalador .exe: no se encuentra Inno Setup (ISCC.exe). Instálalo desde https://jrsoftware.org/isdl.php" -ForegroundColor DarkYellow
    Write-Host "El .zip portable sirve igual."
}
