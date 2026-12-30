# Prode

[![CI](https://github.com/DiegoDX/ProdeChampIAv2/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/DiegoDX/ProdeChampIAv2/actions/workflows/ci.yml)

Aplicación web para pronósticos de fútbol entre amigos. Un grupo crea una liga sobre un torneo (Mundial, Copa América), cada integrante pronostica los partidos y elige campeón y goleador. Gana quien acumule más puntos.

**App publicada:** https://salmon-wave-08e07fb1e.4.azurestaticapps.net

## Reglas de puntaje
| Acierto | Puntos |
|---|---|
| Resultado exacto | 5 |
| Solo ganador o empate | 3 |
| Campeón | 10 |
| Goleador | 10 |

Los pronósticos de un partido se cierran al comenzar el partido.

## Stack
- Backend: .NET, C#, EF Core, SQL Server (carpeta `backend`)
- Frontend: Angular (carpeta `frontend`)

## Estado
En construcción. El trabajo está dividido en issues; cada issue se entrega en un pull request.

## Cómo ejecutarlo

### Ejecutar el backend

**Requisitos**
- [.NET SDK 10](https://dotnet.microsoft.com/download) (LTS), versión 10.0.401 o un parche posterior de la misma banda (10.0.4xx), fijada en `backend/global.json`
- SQL Server (local, LocalDB o en Docker)

**Estructura** (`/backend`)
- `src/Prode.Domain`: entidades y reglas puras, sin dependencias.
- `src/Prode.Application`: casos de uso e interfaces; depende solo de Domain.
- `src/Prode.Infrastructure`: EF Core (`ProdeDbContext`) e implementaciones de las interfaces.
- `src/Prode.Api`: Web API (configuración, inyección de dependencias y endpoints).
- `tests/Prode.UnitTests`: tests con xUnit.
- `tests/Prode.IntegrationTests`: tests de los endpoints con `WebApplicationFactory` y SQLite en memoria (no requieren SQL Server).
- `tests/Prode.ArchitectureTests`: tests de arquitectura (dependencias entre capas y uso de `TimeProvider`).

**Configurar la cadena de conexión**

La clave `ConnectionStrings:Default` está vacía en `appsettings.json`. El valor real se guarda con *user-secrets* y nunca se sube al repositorio:

```bash
cd backend
dotnet user-secrets set "ConnectionStrings:Default" "Server=localhost;Database=Prode;Trusted_Connection=True;TrustServerCertificate=True" --project src/Prode.Api
```

**Configurar la autenticación (JWT) y el administrador**

La API no arranca sin una clave de firma JWT de al menos 32 caracteres. Emisor y audiencia tienen valores por defecto en `appsettings.json` (sección `Jwt`); la clave (`Jwt:SigningKey`) está vacía y se guarda con *user-secrets*. El administrador global es el usuario que se registra con el email configurado en `Admin:Email`:

```bash
cd backend
dotnet user-secrets set "Jwt:SigningKey" "<una-clave-aleatoria-de-al-menos-32-caracteres>" --project src/Prode.Api
dotnet user-secrets set "Admin:Email" "<email-del-administrador>" --project src/Prode.Api
```

En producción se configuran con variables de entorno (`Jwt__SigningKey`, `Admin__Email`).

**Aplicar las migraciones**

Las migraciones de EF Core están en `src/Prode.Infrastructure/Persistence/Migrations`. La herramienta `dotnet-ef` se instala como herramienta local del repositorio (`backend/dotnet-tools.json`), así que no hace falta instalarla de forma global:

```bash
cd backend
dotnet tool restore
dotnet ef database update --project src/Prode.Infrastructure --startup-project src/Prode.Api
```

El comando usa la cadena de conexión `ConnectionStrings:Default` configurada antes y crea la base si no existe.

Para crear una migración nueva después de cambiar el modelo:

```bash
dotnet ef migrations add <Nombre> --project src/Prode.Infrastructure --startup-project src/Prode.Api --output-dir Persistence/Migrations
```

**Compilar, probar y ejecutar**

```bash
cd backend
dotnet build
dotnet test
dotnet run --project src/Prode.Api --launch-profile http
```

- Salud: `GET http://localhost:5231/health` responde `{ "status": "ok" }`.
- Swagger UI (solo en desarrollo): `http://localhost:5231/swagger`.
- Autenticación: `POST /auth/register`, `POST /auth/login` y `GET /auth/me` (protegido). En Swagger UI, el botón **Authorize** permite pegar el token devuelto por login o registro.
- Torneos (cualquier usuario autenticado): `GET /tournaments` lista los torneos y `GET /tournaments/{id}/matches` devuelve los partidos ordenados por fecha, con filtro opcional `?status=Scheduled` o `?status=Finished`.
- Campeón y goleador (miembros de la liga): `PUT /leagues/{id}/special-prediction` guarda la elección hasta que comienza el primer partido del torneo, y `GET /leagues/{id}/special-prediction/me` la devuelve. Desde ese momento, `GET /leagues/{id}/special-predictions` muestra la de todos los miembros.
- Resultado final (solo administrador, desde el primer partido del torneo): `GET /admin/tournaments/{id}/final-result` lista los nombres de goleador que escribieron los usuarios, y `PUT` en la misma ruta, con `{ "championTeamId": 1, "topScorerNames": ["Messi", "Lionel Messi"] }`, marca el torneo como finalizado y calcula los puntos. Se puede repetir para corregir.

**Importar un torneo**

Solo el administrador (el usuario registrado con el email de `Admin:Email`) puede cargar torneos. La carga se hace desde la app, en `/admin` → "Importar torneo", o enviando un archivo JSON a `POST /admin/tournaments/import`. En `backend/samples/sample-tournament.json` hay un ejemplo con 4 equipos y 6 partidos ficticios:

```json
{
  "name": "Nombre del torneo",
  "teams": [
    { "name": "Equipo A", "code": "EQA" }
  ],
  "matches": [
    { "homeCode": "EQA", "awayCode": "EQB", "kickoffUtc": "2026-06-15T19:00:00Z", "stage": "Group" }
  ]
}
```

Para importarlo sin la app:

1. Iniciar sesión como administrador (`POST /auth/login`) y copiar el `token` de la respuesta.
2. Enviar el archivo:

```bash
cd backend
curl -X POST http://localhost:5231/admin/tournaments/import \
  -H "Authorization: Bearer <token>" \
  -H "Content-Type: application/json" \
  --data-binary @samples/sample-tournament.json
```

La respuesta `201` incluye el id del torneo y la cantidad de equipos y partidos creados. También se puede importar desde Swagger UI pegando el contenido del archivo en el cuerpo de la solicitud.

Reglas del archivo:
- El código de equipo tiene exactamente 3 letras y no se repite. Los nombres de equipo tampoco se repiten.
- Los partidos solo pueden usar códigos de equipos del archivo, y un equipo no puede jugar contra sí mismo.
- `kickoffUtc` va en UTC con formato ISO 8601 `yyyy-MM-ddTHH:mm:ss` (segundos obligatorios, fracciones opcionales) y sufijo `Z` u offset `+00:00`. Una fecha sin zona horaria, con otro offset o en otro formato se rechaza.
- `stage` es `Group` o `Knockout`.
- Si ya existe un equipo con el mismo código (por ejemplo, de otro torneo), se reutiliza y se ignora el nombre del archivo.
- La importación es todo o nada: si hay algún error, la API responde `400` con los mensajes por campo (ej. `matches[1].awayCode`) y no guarda nada. Un usuario que no es administrador recibe `403`.

**Verificaciones del CI**

En cada PR y en cada push a `main`, el job `backend` del CI ejecuta en este orden (cualquier fallo lo deja en rojo):

1. **Formato**: `dotnet format --verify-no-changes` comprueba que el código respeta `backend/.editorconfig`.
2. **Build con advertencias como errores**: `backend/Directory.Build.props` activa los analizadores de .NET (`latest-recommended`) y las reglas de estilo, y trata toda advertencia como error.
3. **Tests unitarios y de integración.**
4. **Tests de arquitectura**: Domain no depende de Application, Infrastructure, Api ni EF Core; Application no depende de Infrastructure ni Api; los controladores no dependen de Infrastructure; ningún código de producción usa `DateTime.Now` ni `DateTime.UtcNow`.
5. **Dependencias vulnerables**: `dotnet list package --vulnerable --include-transitive` no debe encontrar paquetes con vulnerabilidades conocidas.

En la práctica, un paquete vulnerable corta el CI antes, en el restore: la auditoría de NuGet (que incluye las dependencias transitivas) emite una advertencia `NU190x` y `TreatWarningsAsErrors` la convierte en error. El paso 5 queda como respaldo. Consecuencias: si se publica una vulnerabilidad nueva en cualquier dependencia, `dotnet restore` y `dotnet build` fallan en local y en todos los PR hasta actualizar el paquete afectado; y si NuGet no puede descargar los datos de vulnerabilidades (`NU1900`), el restore también falla.

Para correrlas localmente:

```bash
cd backend
dotnet format --verify-no-changes   # sin el flag, corrige el formato
dotnet build
dotnet test tests/Prode.UnitTests
dotnet test tests/Prode.IntegrationTests
dotnet test tests/Prode.ArchitectureTests
dotnet list package --vulnerable --include-transitive --no-restore
```

Si una regla del analizador no tiene sentido para el proyecto, se desactiva en `backend/.editorconfig` con un comentario que explique por qué; nunca con `#pragma` en el código.

### Ejecutar el frontend

**Requisitos**
- [Node.js](https://nodejs.org/) 22.22.3 o posterior dentro de la 22, 24.15.0 o posterior dentro de la 24, o 26 en adelante (lo exige Angular 22). El CI usa Node 26.
- El backend corriendo (ver arriba). En desarrollo la API permite CORS desde `http://localhost:4200`; para otros orígenes se configura la lista `Cors:AllowedOrigins`.

**Configuración**
- La URL de la API está en `frontend/src/environments/environment.development.ts` (`apiUrl`, por defecto `http://localhost:5231`, el perfil `http` de `launchSettings.json`). Para producción, en `environment.ts`, apunta a la API publicada en Azure; esa API debe permitir el dominio del sitio en `Cors:AllowedOrigins`.

**Comandos** (desde la carpeta `frontend`)
```bash
npm ci                     # instala las dependencias fijadas en package-lock.json
npm start                  # servidor de desarrollo en http://localhost:4200
npm run build              # compilación de producción en dist/frontend
npm test -- --watch=false  # tests (Vitest), una sola pasada
```

**Qué hay**
- Registro, inicio de sesión y cierre de sesión. El token se guarda en `localStorage` y se envía en cada petición al API.
- "Mis ligas" como pantalla de inicio, protegida: sin sesión redirige al login, y si la API responde 401 (token vencido) se cierra la sesión y vuelve al login.
- Detalle de liga con las pestañas Partidos y Ranking. En Partidos, la sección "Campeón y goleador" se puede editar hasta que comienza el primer partido del torneo; después queda en solo lectura.
- Zona de administración en `/admin`, con enlace desde "Mis ligas" solo para el administrador. Permite importar un torneo desde un archivo JSON, con vista previa (`/admin/tournaments/import`). Lista los torneos cargados y, desde cada uno, se cargan y corrigen los resultados de los partidos ya comenzados (`/admin/tournaments/:id/results`) y, desde que empieza el torneo, el campeón y los goleadores (`/admin/tournaments/:id/final-result`); un usuario común que entra a mano vuelve a "Mis ligas".
- Estructura: `src/app/core` (sesión, guards e interceptor), `src/app/features/<funcionalidad>` y `src/app/shared`. Las convenciones están en el skill `angular-convenciones`.

## Arquitectura y despliegue

La app corre en Azure, en planes gratuitos:

| Parte | Servicio | Qué hace |
|---|---|---|
| Frontend | Static Web Apps | Sirve Angular como sitio estático con HTTPS |
| API | App Service | Corre `Prode.Api`; solo acepta llamadas del navegador desde el dominio del frontend (CORS) |
| Base de datos | Azure SQL Database | Guarda los datos; solo la usa la API |

El navegador carga Angular desde Static Web Apps, Angular llama a la API por HTTPS y la API consulta la base de datos.

En cada push a `main`, si pasan los jobs `backend` y `frontend` del CI, se publican las dos partes (`deploy-frontend` y `deploy-api`). La cadena de conexión, la clave JWT y el email del administrador son variables de entorno de App Service, nunca del repositorio. Las migraciones se aplican a mano.

Los pasos para desplegar desde cero están en [docs/deployment.md](docs/deployment.md).
