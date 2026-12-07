# Genera la edición que se entrega a los clientes:
# solo pueden importar catálogos, no crearlos.
& "$PSScriptRoot\publicar.ps1" -Edicion Cliente -Zip
Read-Host "Presiona Enter para cerrar"
