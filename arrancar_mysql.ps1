# Arranca la MySQL propia de Mis Finanzas en el puerto 3308 (base 'misfinanzas').
# Los datos se guardan en MisFinanzas\mysql3308 (no se borran al reiniciar).
# Es una instancia aparte: no toca otras MySQL que haya en el equipo.
# La clave de root se lee de MisFinanzas\appsettings.json (BaseDatos:strClave).
$strMysqlBin = "C:\Program Files\MySQL\MySQL Server 8.4\bin"
$strBase = Join-Path $PSScriptRoot "mysql3308"
$strDatos = Join-Path $strBase "data"
$strIni = Join-Path $strBase "my.ini"

if (Get-NetTCPConnection -State Listen -LocalPort 3308 -ErrorAction SilentlyContinue) {
    Write-Host "La MySQL de Mis Finanzas ya está escuchando en 3308."
    return
}

$bNueva = -not (Test-Path $strDatos)
if ($bNueva) {
    New-Item -ItemType Directory -Force $strBase | Out-Null
    $strBaseFw = $strBase -replace '\\', '/'
    @"
[mysqld]
port=3308
datadir=$strBaseFw/data
bind-address=127.0.0.1
mysqlx=OFF
character-set-server=utf8mb4
log-error=$strBaseFw/mysql.err
"@ | Out-File -Encoding ascii $strIni
    & "$strMysqlBin\mysqld.exe" --defaults-file="$strIni" --initialize-insecure --console
}

Start-Process -FilePath "$strMysqlBin\mysqld.exe" -ArgumentList "--defaults-file=`"$strIni`"" -WindowStyle Hidden

# Espera a que acepte conexiones
for ($i = 0; $i -lt 30; $i++) {
    if (Get-NetTCPConnection -State Listen -LocalPort 3308 -ErrorAction SilentlyContinue) { break }
    Start-Sleep -Seconds 1
}

if ($bNueva) {
    # La primera vez se pone la clave de root que hay en appsettings.json
    $strAjustes = Get-Content (Join-Path $PSScriptRoot "MisFinanzas\appsettings.json") -Raw
    $strClave = [regex]::Match($strAjustes, 'Password=([^;]+);').Groups[1].Value
    & "$strMysqlBin\mysql.exe" --host=127.0.0.1 --port=3308 -uroot -e "ALTER USER 'root'@'localhost' IDENTIFIED BY '$strClave'; CREATE DATABASE IF NOT EXISTS misfinanzas CHARACTER SET utf8mb4 COLLATE utf8mb4_spanish_ci;"
}
Write-Host "MySQL de Mis Finanzas en 127.0.0.1:3308 (base misfinanzas)."
