param(
    [ValidateSet("Cliente", "Vendedor")]
    [string]$Edicion = "Cliente",
    [string]$Out = "",
    [switch]$Zip
)

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
if ([string]::IsNullOrWhiteSpace($Out)) { $Out = "dist\PresuElec-$Edicion-win-x64" }

Push-Location $root
try {
    dotnet publish "src\PresuElec\PresuElec.csproj" -c Release -r win-x64 `
        --self-contained true -p:PublishSingleFile=false -p:Edicion=$Edicion -o $Out

    Copy-Item "README.md" (Join-Path $Out "README.md") -Force

    # Seguridad: la edición cliente nunca debe incluir la clave privada del vendedor.
    if ($Edicion -ne "Vendedor") {
        $clave = Join-Path $Out "vendedor.key"
        if (Test-Path $clave) { Remove-Item $clave -Force }
    }

    if ($Zip) {
        $zipPath = "$Out.zip"
        if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
        Compress-Archive -Path "$Out\*" -DestinationPath $zipPath
        Write-Host ""
        Write-Host "Paquete listo: $zipPath"
    }

    Write-Host ""
    Write-Host "Edición: $Edicion"
    Write-Host "Listo. Distribuye la carpeta: $Out"
}
finally {
    Pop-Location
}
