[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$target = [System.IO.Path]::GetFullPath($OutputDirectory)
if ((Test-Path -LiteralPath $target) -and (Get-ChildItem -LiteralPath $target -Force | Select-Object -First 1)) {
    throw 'La carpeta de salida debe estar vacía. Usa una carpeta nueva.'
}
New-Item -ItemType Directory -Path $target -Force | Out-Null
& dotnet publish (Join-Path $repo 'APIWeb_Paginacion\APIWeb\APIWeb.csproj') -c Release -r win-x64 --self-contained false -o $target --nologo
if ($LASTEXITCODE -ne 0) { throw 'Falló dotnet publish.' }
foreach ($name in @('appsettings.Development.json','appsettings.Local.json','appsettings.Production.json','usuarios.txt')) {
    if (Test-Path -LiteralPath (Join-Path $target $name)) { throw "El paquete contiene un archivo privado: $name" }
}
$webConfig = Join-Path $target 'web.config'
[xml]$xml = Get-Content -LiteralPath $webConfig -Raw
$server = $xml.configuration.location.'system.webServer'
$errors = $xml.CreateElement('httpErrors'); $errors.SetAttribute('existingResponse','PassThrough'); [void]$server.AppendChild($errors)
$headers = $xml.CreateElement('httpProtocol'); $custom = $xml.CreateElement('customHeaders'); $remove = $xml.CreateElement('remove'); $remove.SetAttribute('name','X-Powered-By'); [void]$custom.AppendChild($remove); [void]$headers.AppendChild($custom); [void]$server.AppendChild($headers)
$xml.Save($webConfig)
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Configurar-IIS.ps1') -Destination $target
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Configurar-Aplicacion.ps1') -Destination $target
$zip = $target.TrimEnd('\') + '.zip'
if (Test-Path -LiteralPath $zip) { throw "Ya existe $zip. No se sobrescribió." }
Compress-Archive -Path (Join-Path $target '*') -DestinationPath $zip -CompressionLevel Optimal
Write-Output "Paquete creado: $zip"
