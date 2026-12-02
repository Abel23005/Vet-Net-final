<#
.SYNOPSIS
  Crea en Azure todo lo necesario para VetCitas y publica la aplicación.

.DESCRIPTION
  Crea: grupo de recursos, Azure SQL (servidor + base serverless con la oferta GRATUITA), App Service (plan F1 gratis, Linux, .NET 10),
  configura las variables de entorno y despliega el código. Es repetible: si un recurso ya existe, se reutiliza.

  Requisitos: Azure CLI (az) con sesión iniciada (az login) y .NET 10 SDK.
  Los secretos se generan aquí, se guardan SOLO en las variables de entorno de Azure y en deploy/.secretos-azure.txt (ignorado por Git).

.EXAMPLE
  ./deploy/desplegar-azure.ps1
  ./deploy/desplegar-azure.ps1 -RegionApp westus3 -RegionSql swedencentral
#>
param(
    [string]$Nombre = "vetcitas",
    [string]$Sufijo = "",
    [string]$GrupoRecursos = "rg-vetcitas",
    [string]$RegionApp = "swedencentral",
    [string]$RegionSql = "swedencentral",
    [string]$AdminEmail = "admin@vetcitas.test"
)

$ErrorActionPreference = "Continue"  # los avisos de az salen por stderr; se revisa $LASTEXITCODE en Invoke-Az

function Invoke-Az {
    # Ejecuta az y detiene el script con un mensaje claro si el comando falla.
    & az @args
    if ($LASTEXITCODE -ne 0) { throw "Falló: az $($args -join ' ')" }
}
$raiz = Split-Path -Parent $PSScriptRoot
$archivoSecretos = Join-Path $PSScriptRoot ".secretos-azure.txt"

function Nueva-Clave([int]$largo = 20) {
    # Mayúscula + minúscula + dígito garantizados (cumple la política de Identity y de Azure SQL).
    $letras = (65..90) + (97..122) + (48..57) | ForEach-Object { [char]$_ }
    $clave = -join (1..$largo | ForEach-Object { $letras | Get-Random })
    return "Vc" + $clave + "7a"
}

# Reutiliza el sufijo si ya se desplegó antes (así el script es repetible).
if (-not $Sufijo) {
    if (Test-Path $archivoSecretos) {
        $Sufijo = (Select-String -Path $archivoSecretos -Pattern '^SUFIJO=(.+)$').Matches[0].Groups[1].Value
    } else {
        $Sufijo = -join ((97..122) + (48..57) | Get-Random -Count 5 | ForEach-Object { [char]$_ })
    }
}
$app = "$Nombre-$Sufijo"
$servidorSql = "$Nombre-sql-$Sufijo"
$baseDatos = "VetCitasDb"
$plan = "plan-$Nombre"
$adminSql = "vetadmin"

# Contraseñas: se reutilizan si ya existen en el archivo de secretos.
function Leer-Secreto([string]$clave) {
    if (Test-Path $archivoSecretos) {
        $m = Select-String -Path $archivoSecretos -Pattern "^$clave=(.+)$"
        if ($m) { return $m.Matches[0].Groups[1].Value }
    }
    return $null
}
$claveSql = (Leer-Secreto "SQL_PASSWORD");    if (-not $claveSql)   { $claveSql = Nueva-Clave }
$claveAdmin = (Leer-Secreto "APP_ADMIN_PASSWORD"); if (-not $claveAdmin) { $claveAdmin = Nueva-Clave }

@"
# Secretos de despliegue. NO subir a Git (ignorado por .gitignore). Guardar en un lugar seguro.
SUFIJO=$Sufijo
APP=$app
URL=https://$app.azurewebsites.net
SQL_SERVER=$servidorSql.database.windows.net
SQL_USER=$adminSql
SQL_PASSWORD=$claveSql
APP_ADMIN_EMAIL=$AdminEmail
APP_ADMIN_PASSWORD=$claveAdmin
"@ | Set-Content -Path $archivoSecretos -Encoding utf8

Write-Host "==> Grupo de recursos $GrupoRecursos ($RegionApp)" -ForegroundColor Cyan
Invoke-Az group create -n $GrupoRecursos -l $RegionApp -o none

Write-Host "==> Servidor Azure SQL $servidorSql ($RegionSql)" -ForegroundColor Cyan
Invoke-Az sql server create -g $GrupoRecursos -n $servidorSql -l $RegionSql -u $adminSql -p $claveSql -o none
# 0.0.0.0 significa "servicios de Azure" (el App Service), no "todo Internet".
Invoke-Az sql server firewall-rule create -g $GrupoRecursos -s $servidorSql -n PermitirServiciosAzure `
    --start-ip-address 0.0.0.0 --end-ip-address 0.0.0.0 -o none

Write-Host "==> Base de datos $baseDatos (serverless, oferta gratuita, pausa automática)" -ForegroundColor Cyan
Invoke-Az sql db create -g $GrupoRecursos -s $servidorSql -n $baseDatos `
    --edition GeneralPurpose --compute-model Serverless --family Gen5 --capacity 2 --min-capacity 0.5 `
    --auto-pause-delay 60 --backup-storage-redundancy Local `
    --use-free-limit --free-limit-exhaustion-behavior AutoPause -o none

Write-Host "==> App Service ($plan F1 Linux) y aplicación $app" -ForegroundColor Cyan
Invoke-Az appservice plan create -g $GrupoRecursos -n $plan -l $RegionApp --is-linux --sku F1 -o none
Invoke-Az webapp create -g $GrupoRecursos -p $plan -n $app --runtime "DOTNETCORE:10.0" -o none
Invoke-Az webapp update -g $GrupoRecursos -n $app --https-only true -o none

Write-Host "==> Variables de entorno (no quedan en el código)" -ForegroundColor Cyan
$cadena = "Server=tcp:$servidorSql.database.windows.net,1433;Database=$baseDatos;User ID=$adminSql;Password=$claveSql;Encrypt=True;TrustServerCertificate=False;Connection Timeout=60;"
Invoke-Az webapp config appsettings set -g $GrupoRecursos -n $app -o none --settings `
    "ConnectionStrings__Default=$cadena" `
    "Seed__AdminEmail=$AdminEmail" `
    "Seed__AdminPassword=$claveAdmin" `
    "Seed__DatosDemo=true" `
    "Seed__DemoPassword=$claveAdmin" `
    "ASPNETCORE_ENVIRONMENT=Production" `
    "ASPNETCORE_FORWARDEDHEADERS_ENABLED=true"

Write-Host "==> Compilando y publicando" -ForegroundColor Cyan
$publicar = Join-Path $env:TEMP "vetcitas-publish"
$zip = Join-Path $env:TEMP "vetcitas.zip"
if (Test-Path $publicar) { Remove-Item $publicar -Recurse -Force }
if (Test-Path $zip) { Remove-Item $zip -Force }
dotnet publish (Join-Path $raiz "src/VetCitas.Web") -c Release -o $publicar --nologo -v q
if ($LASTEXITCODE -ne 0) { throw "Falló dotnet publish" }
# Se usa tar (bsdtar de Windows) y no Compress-Archive: este último guarda las rutas con "\" y en Linux
# provoca el error de rsync 123 al desplegar (los archivos quedan con nombres rotos).
tar -a -c -f $zip -C $publicar .
if ($LASTEXITCODE -ne 0) { throw "Falló la creación del zip" }
Invoke-Az webapp deploy -g $GrupoRecursos -n $app --src-path $zip --type zip -o none

Write-Host ""
Write-Host "Listo: https://$app.azurewebsites.net" -ForegroundColor Green
Write-Host "La primera visita puede tardar ~1 minuto (arranque de la app y de la base gratuita)."
Write-Host "Credenciales guardadas en $archivoSecretos"
