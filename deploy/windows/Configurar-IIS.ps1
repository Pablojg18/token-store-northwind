# Ejecutar como administrador EN LA VM, después de instalar IIS y Hosting Bundle .NET 10.
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][ValidatePattern('^[a-zA-Z0-9.-]+$')][string]$Domain,
    [string]$SitePath = 'C:\Sites\TokenStore',
    [ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$SiteName = 'TokenStore'
)
$ErrorActionPreference = 'Stop'
Import-Module WebAdministration
$siteRoot = (Resolve-Path -LiteralPath $SitePath).Path
if (!(Test-Path -LiteralPath (Join-Path $siteRoot 'APIWeb.dll'))) { throw 'Extrae antes el paquete publicado dentro de SitePath.' }
if (Test-Path "IIS:\Sites\$SiteName") { throw 'El sitio ya existe. Este script es solo para la instalación inicial.' }
if (!(Test-Path "IIS:\AppPools\$SiteName")) { New-WebAppPool -Name $SiteName | Out-Null }
Set-ItemProperty "IIS:\AppPools\$SiteName" -Name managedRuntimeVersion -Value ''
Set-ItemProperty "IIS:\AppPools\$SiteName" -Name enable32BitAppOnWin64 -Value $false
New-Website -Name $SiteName -Port 80 -HostHeader $Domain -PhysicalPath $siteRoot -ApplicationPool $SiteName | Out-Null
$principal = "IIS AppPool\$SiteName"
$acl = Get-Acl -LiteralPath $siteRoot
$rule = New-Object System.Security.AccessControl.FileSystemAccessRule($principal,'ReadAndExecute','ContainerInherit,ObjectInherit','None','Allow')
$acl.AddAccessRule($rule); Set-Acl -LiteralPath $siteRoot -AclObject $acl
Write-Output 'Sitio IIS creado. Configura la aplicación y después emite el certificado con win-acme.'
