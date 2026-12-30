# Despliegue en Azure

Pasos para volver a desplegar Prode desde cero. Los comandos son para PowerShell, con [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) (`az login`) y [GitHub CLI](https://cli.github.com/) (`gh auth login`), y se ejecutan desde la raíz del repositorio en una misma ventana.

Ninguna contraseña, clave ni cadena de conexión va en el repositorio.

## Recursos

| Parte | Servicio | Nombre | Región | Plan |
|---|---|---|---|---|
| Base de datos | Azure SQL Database | `prode-db`, en el servidor `prode-sql-dx` | Central US | Oferta gratuita |
| API | App Service (Windows, .NET 10) | `prode-api-dx`, en el plan `plan-prode` | West US 2 | F1 |
| Frontend | Static Web Apps | `prode-web-dx` | West US 2 | Free |

- Todo está en el resource group `rg-prode`. El costo esperado es 0.
- La API y la base están en regiones distintas porque la suscripción no tenía cuota F1 en Central US ni podía crear el servidor SQL en East US 2.
- Los nombres `prode-sql-dx` y `prode-api-dx` son únicos en todo Azure. Si cambian, hay que actualizar `environment.ts`, `ci.yml` y este documento.

## 1. Resource group y proveedores

```powershell
az group create --name rg-prode --location eastus2
az provider register --namespace Microsoft.Sql
az provider register --namespace Microsoft.Web
```

## 2. Base de datos

En el portal: **SQL databases** → **Create**, y aplicar la oferta gratuita (*Apply offer*). Si la oferta no aparece aplicada, no seguir.

- Base `prode-db`, servidor nuevo `prode-sql-dx` con autenticación de SQL y usuario `prodeadmin`.
- **Behavior when free limit reached:** *Auto-pause the database until next month*, para que nunca genere cobros.
- En el servidor, **Networking** → *Selected networks*: agregar la IP propia y marcar *Allow Azure services and resources to access this server*.

## 3. Migraciones

Se aplican a mano, no al arrancar la API ni en el CI. **Si un cambio trae una migración, hay que aplicarla antes del merge a `main`**, porque el merge publica la API nueva. La migración tiene que ser compatible con la versión que sigue publicada hasta ese momento.

Ejecutar primero esta línea sola y escribir la contraseña de `prodeadmin`:

```powershell
$segura = Read-Host "Contraseña de prodeadmin" -AsSecureString
```

Luego:

```powershell
$clave = [System.Net.NetworkCredential]::new("", $segura).Password.Replace("'", "''")
$cs = "Server=tcp:prode-sql-dx.database.windows.net,1433;Database=prode-db;User ID=prodeadmin;Password='$clave';Encrypt=True;Connection Timeout=60"
dotnet ef database update --project backend/src/Prode.Infrastructure --startup-project backend/src/Prode.Api --context ProdeDbContext --connection "$cs"
Remove-Variable clave, segura, cs
```

## 4. API

```powershell
$app = "prode-api-dx"
az appservice plan create --name plan-prode --resource-group rg-prode --location westus2 --sku F1 --is-linux false
az webapp create --name $app --resource-group rg-prode --plan plan-prode --runtime "dotnet:10"
```

Configuración de la app (**Settings** → **Environment variables** en el portal, o `az webapp config appsettings set`):

| Variable | Valor |
|---|---|
| `ConnectionStrings__Default` | Cadena de conexión de `prode-db` |
| `Jwt__SigningKey` | Clave aleatoria de 32 caracteres o más |
| `Admin__Email` | Email con el que se registrará el administrador |
| `Cors__AllowedOrigins__0` | URL del frontend, con `https://` y sin barra final |

El administrador es quien se registra con el email de `Admin__Email`, así que hay que configurarlo antes de registrarse.

## 5. Frontend

```powershell
az staticwebapp create --name prode-web-dx --resource-group rg-prode --location westus2 --sku Free
$web = "https://" + (az staticwebapp show --name prode-web-dx --resource-group rg-prode --query defaultHostname --output tsv)
az webapp config appsettings set --name $app --resource-group rg-prode --settings "Cors__AllowedOrigins__0=$web" --output none
az staticwebapp secrets list --name prode-web-dx --resource-group rg-prode --query "properties.apiKey" --output tsv | gh secret set AZURE_STATIC_WEB_APPS_API_TOKEN --repo DiegoDX/ProdeChampIAv2
```

La URL de la API que usa Angular está en `frontend/src/environments/environment.ts`.

## 6. Permiso para que GitHub publique la API

GitHub entra a Azure con OIDC: un token temporal por despliegue, sin contraseña guardada. La identidad solo tiene permiso sobre `prode-api-dx`, y Azure solo la acepta desde el entorno `production-api` de este repositorio.

```powershell
$appId = az ad app create --display-name "prode-github-deploy" --query appId --output tsv
$spId = az ad sp create --id $appId --query id --output tsv
$webappId = az webapp show --name prode-api-dx --resource-group rg-prode --query id --output tsv
az role assignment create --role "Website Contributor" --assignee-object-id $spId --assignee-principal-type ServicePrincipal --scope $webappId --output none

$credencial = Join-Path $env:TEMP "prode-credential.json"
@{
  name = "github-production-api"
  issuer = "https://token.actions.githubusercontent.com"
  subject = "repo:DiegoDX@3064036/ProdeChampIAv2@1472301492:environment:production-api"
  audiences = @("api://AzureADTokenExchange")
} | ConvertTo-Json | Set-Content $credencial -Encoding ascii
az ad app federated-credential create --id $appId --parameters "@$credencial" --output none
Remove-Item $credencial

gh secret set AZURE_CLIENT_ID --repo DiegoDX/ProdeChampIAv2 --body $appId
gh secret set AZURE_TENANT_ID --repo DiegoDX/ProdeChampIAv2 --body (az account show --query tenantId --output tsv)
gh secret set AZURE_SUBSCRIPTION_ID --repo DiegoDX/ProdeChampIAv2 --body (az account show --query id --output tsv)
```

Los números del `subject` son los ids de la cuenta y del repositorio en GitHub, que [los repositorios creados desde el 15 de julio de 2026 incluyen en el token](https://github.blog/changelog/2026-04-23-immutable-subject-claims-for-github-actions-oidc-tokens). Si el login falla con `AADSTS700213`, el mensaje muestra el `subject` recibido: tiene que coincidir exactamente con el de la credencial.

## 7. Despliegue automático

En cada push a `main`, si pasan los jobs `backend` y `frontend`, `ci.yml` publica las dos partes:

- `deploy-frontend`: compila Angular y lo sube a Static Web Apps.
- `deploy-api`: publica la API en App Service y comprueba `/health`.

Para repetir un despliegue sin cambios: pestaña **Actions** → la última ejecución de `main` → **Re-run jobs**.

## 8. Comprobación

1. `https://prode-api-dx.azurewebsites.net/health` responde `ok`.
2. En la URL pública del frontend: registrarse, crear una liga, pronosticar y ver el ranking.

## Límites del plan gratuito

- **La base se pausa** cuando nadie la usa. La primera petición puede fallar mientras despierta: esperar un minuto y repetir.
- **App Service F1** tiene 60 minutos de CPU al día. Al superarlos, la API deja de responder hasta el día siguiente.
