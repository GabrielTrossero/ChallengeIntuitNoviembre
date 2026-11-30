# Consultas de Afiliados

[![CI](https://github.com/GabrielTrossero/ChallengeIntuitNoviembre/actions/workflows/ci.yml/badge.svg?branch=develop)](https://github.com/GabrielTrossero/ChallengeIntuitNoviembre/actions/workflows/ci.yml)

Sistema de gestión de consultas médicas para los afiliados de un plan de salud. Permite registrar afiliados, asignar consultas con profesionales de distintas especialidades y hacer seguimiento del estado de cada consulta.

## Requisitos

- [.NET 8 SDK](https://dotnet.microsoft.com/download)
- [Node.js 18+](https://nodejs.org/)

---

## Backend

```bash
cd backend
dotnet run
```

El servidor levanta en **http://localhost:5000**.

La base de datos SQLite (`consultas.db`) se crea automáticamente en la primera ejecución junto con los datos iniciales.

**Swagger:** http://localhost:5000/swagger

### Conexión a la base de datos

La API lee la conexión de `ConnectionStrings:Consultas`:

- **Desarrollo:** se toma de `appsettings.Development.json` (`Data Source=consultas.db`). `dotnet run` y Visual Studio arrancan en Development, así que no hace falta configurar nada.
- **Otra base en tu máquina** (por ejemplo, un archivo distinto mientras trabajás en una rama con otro esquema, o una base con credenciales): usá user secrets, que se guardan en tu perfil y no en el repo. En Visual Studio: clic derecho en el proyecto → *Administrar secretos de usuario*. Por consola:

  ```bash
  cd backend
  dotnet user-secrets set "ConnectionStrings:Consultas" "Data Source=consultas-otra-rama.db"
  dotnet user-secrets remove "ConnectionStrings:Consultas"   # para volver a la base por defecto
  ```

- **Otros ambientes:** `appsettings.json` no incluye ninguna conexión. Se configura con la variable de entorno `ConnectionStrings__Consultas` o con el gestor de secretos de la plataforma. Si falta, la API no arranca e indica cómo configurarla.

### Migraciones de base de datos

El esquema se versiona con migraciones de EF Core (`backend/Migrations`). Al arrancar, la API aplica las migraciones pendientes, así que no hace falta ningún paso manual para levantarla.

Las bases creadas antes de incorporar migraciones (sin la tabla `__EFMigrationsHistory`) se marcan automáticamente con la migración base `EsquemaInicial` y conservan sus datos.

Para crear una migración después de cambiar el modelo, usá la herramienta `dotnet-ef` local del repo (no requiere instalación global):

```bash
dotnet tool restore
cd backend
dotnet ef migrations add NombreDeLaMigracion
```

---

## Frontend

```bash
cd frontend
npm install
npm run dev
```

El cliente levanta en **http://localhost:5173**.

---

## Tests

```bash
dotnet test backend/ConsultasPlan.sln
```

---

## Integración continua

Cada push y cada pull request a `develop` o `main` ejecuta el workflow [`.github/workflows/ci.yml`](.github/workflows/ci.yml) en GitHub Actions, con dos jobs en paralelo:

- **Backend:** restaura, compila en Release y ejecuta los tests.
- **Frontend:** instala las dependencias con `npm ci` y compila con `npm run build`.

---

## Estructura del proyecto

```
/
├── .github/     # Workflow de integración continua
├── backend/     # API REST (.NET 8 · EF Core · SQLite)
├── frontend/    # SPA (Vue 3 · Vite)
└── tests/       # Tests de los servicios (xUnit · SQLite en memoria)
```
