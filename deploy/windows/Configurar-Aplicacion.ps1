# Ejecutar en PowerShell elevado dentro de Windows Server. No contiene secretos.
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][ValidatePattern('^[a-zA-Z0-9.-]+$')][string]$Domain,
    [string]$SitePath = 'C:\Sites\TokenStore',
    [ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$SiteName = 'TokenStore',
    [switch]$Demo
)
$ErrorActionPreference = 'Stop'
$siteRoot = (Resolve-Path -LiteralPath $SitePath).Path
$configPath = Join-Path $siteRoot 'appsettings.Production.json'
if (Test-Path -LiteralPath $configPath) { throw 'Ya existe la configuración. No se sobrescribió; edítala solo para un mantenimiento planificado.' }
$runtimeSecret = Read-Host 'Cadena MySQL del usuario tokenstore (SELECT, INSERT, UPDATE)' -AsSecureString
$maintenanceSecret = Read-Host 'Cadena MySQL de mantenimiento (con permisos DDL sobre la misma BD)' -AsSecureString
$runtimeConnection = (New-Object System.Net.NetworkCredential('', $runtimeSecret)).Password
$maintenanceConnection = (New-Object System.Net.NetworkCredential('', $maintenanceSecret)).Password
$bytes = New-Object byte[] 48
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create(); $rng.GetBytes($bytes); $rng.Dispose()
$jwtKey = [Convert]::ToBase64String($bytes)
$config = @{ AllowedHosts=$Domain; Jwt=@{ Key=$jwtKey; Issuer='TokenStoreAPI'; Audience='TokenStoreFront'; Minutos=60 }; ConnectionStrings=@{ ConexionMySQL=$runtimeConnection } }
# Primero se crea el archivo con ACL restrictiva; después se escriben los secretos.
New-Item -ItemType File -Path $configPath | Out-Null
$acl = Get-Acl -LiteralPath $configPath; $acl.SetAccessRuleProtection($true,$false)
foreach ($sid in @('S-1-5-18','S-1-5-32-544')) {
    $identity = New-Object System.Security.Principal.SecurityIdentifier($sid)
    $acl.AddAccessRule((New-Object System.Security.AccessControl.FileSystemAccessRule($identity,'FullControl','Allow')))
}
$acl.AddAccessRule((New-Object System.Security.AccessControl.FileSystemAccessRule("IIS AppPool\$SiteName",'Read','Allow')))
Set-Acl -LiteralPath $configPath -AclObject $acl
$config | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $configPath -Encoding utf8
$names = @('ASPNETCORE_ENVIRONMENT','ConnectionStrings__ConexionMySQL','Bootstrap__Email','Bootstrap__Password','Bootstrap__Nombre','Bootstrap__Apellido')
$previous = @{}; foreach($name in $names) { $previous[$name]=[Environment]::GetEnvironmentVariable($name,'Process') }
Push-Location -LiteralPath $siteRoot
try {
    $env:ASPNETCORE_ENVIRONMENT = 'Production'
    $env:ConnectionStrings__ConexionMySQL = $maintenanceConnection
    & dotnet .\APIWeb.dll --inicializar-bd
    if ($LASTEXITCODE -ne 0) { throw 'Falló inicialización. Revisa el error; conserva la BD para diagnóstico.' }
    $env:Bootstrap__Email = Read-Host 'Correo del primer administrador'
    $env:Bootstrap__Nombre = Read-Host 'Nombre (máximo 10 caracteres)'
    $env:Bootstrap__Apellido = Read-Host 'Apellido (máximo 20 caracteres)'
    $secret = Read-Host 'Contraseña del administrador (8 a 128 caracteres, mayúscula y número)' -AsSecureString
    $env:Bootstrap__Password = (New-Object System.Net.NetworkCredential('', $secret)).Password
    & dotnet .\APIWeb.dll --crear-admin
    if ($LASTEXITCODE -ne 0) { throw 'Falló alta del administrador. No abras el sitio al público hasta corregirla.' }
    if ($Demo) {
        & dotnet .\APIWeb.dll --datos-demo
        if ($LASTEXITCODE -ne 0) { throw 'Falló catálogo de demostración.' }
    }
}
finally {
    foreach($name in $names) { [Environment]::SetEnvironmentVariable($name,$previous[$name],'Process') }
    $runtimeConnection=$null; $maintenanceConnection=$null; $jwtKey=$null; $config=$null
    Pop-Location
}
Import-Module WebAdministration
Restart-WebAppPool -Name $SiteName
Write-Output 'Aplicación configurada. Emite el certificado HTTPS antes de usar el login.'
