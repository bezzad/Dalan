# Installs the Dalan agent (AGT-10). Run in PowerShell: irm __DALAN_URL__/install.ps1 | iex
# Puts one file, dalan.exe, in %LOCALAPPDATA%\dalan and adds that folder to your PATH. Needs no admin and no .NET.
$ErrorActionPreference = 'Stop'
if (-not [Environment]::Is64BitOperatingSystem) { throw 'Sorry, the Dalan agent needs 64-bit Windows.' }

$dir = Join-Path $env:LOCALAPPDATA 'dalan'
New-Item -ItemType Directory -Force -Path $dir | Out-Null
$exe = Join-Path $dir 'dalan.exe'
# DEL-12: the native file for an ARM64 PC; a 32-bit shell there names the real CPU in PROCESSOR_ARCHITEW6432.
$file = if ($env:PROCESSOR_ARCHITECTURE -eq 'ARM64' -or $env:PROCESSOR_ARCHITEW6432 -eq 'ARM64') { 'dalan-windows-arm64.exe' } else { 'dalan-windows-x64.exe' }
$url = "__DALAN_URL__/downloads/$file"
# AGT-41: the address for dalan 3 and newer, empty while there is none. A dalan older than 3 (or one that does not say its
# version) first gets the last full version above, which moves its console before the next step.
$v3 = '__DALAN_V3__'
if ($v3) {
  $installed = if (Test-Path $exe) { $exe } else { Get-Command dalan -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty Source }
  $version = if ($installed) { try { [string](& $installed version) } catch { 'old' } } else { 'dalan 3.0.0' }
  if ($version -match '^dalan ([3-9]|[1-9]\d+)\.') { $url = "$v3/$file" }
}
Write-Host "Downloading $file"
$ProgressPreference = 'SilentlyContinue'
Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile "$exe.new"
Move-Item -Force "$exe.new" $exe
Write-Host "Installed: $exe ($(& $exe version))"

$path = [string][Environment]::GetEnvironmentVariable('Path', 'User')
if (($path -split ';') -notcontains $dir) {
  [Environment]::SetEnvironmentVariable('Path', ($path.TrimEnd(';') + ';' + $dir).TrimStart(';'), 'User')
  $env:Path += ';' + $dir
  Write-Host 'Open a new terminal so the command dalan is found.'
}
Write-Host 'Next: the login command from the My apps page.'
