# Consultas de Afiliados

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

## Estructura del proyecto

```
/
├── backend/     # API REST (.NET 8 · EF Core · SQLite)
└── frontend/    # SPA (Vue 3 · Vite)
```
