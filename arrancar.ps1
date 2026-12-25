# Arranca Mis Finanzas entera: su MySQL (puerto 3308) y la web (http://localhost:5150).
# Es lo que lanza la tarjeta «Mis Finanzas» de MisApps.
& (Join-Path $PSScriptRoot "arrancar_mysql.ps1")
Set-Location (Join-Path $PSScriptRoot "MisFinanzas")
dotnet run --no-launch-browser --launch-profile MisFinanzas
