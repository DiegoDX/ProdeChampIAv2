# Verificaciones independientes de calidad en el CI

## Objetivo
Agregar al CI chequeos que no dependen de los tests escritos por el agente. Hoy los tests los escribe la misma IA que escribe el código; si ambos se equivocan igual, el CI queda en verde igual. Estas verificaciones son deterministas y difíciles de engañar.

## Detalle técnico
1. **Analizadores de .NET con advertencias como errores**
   - Archivo `backend/Directory.Build.props` que aplique a todos los proyectos:
     - `<Nullable>enable</Nullable>`
     - `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`
     - `<AnalysisLevel>latest-recommended</AnalysisLevel>`
     - `<EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>`
   - Archivo `backend/.editorconfig` con las reglas de estilo del proyecto (nombres, llaves, `var`, espacios).
   - Las advertencias que existan hoy se corrigen en este mismo PR. Si alguna regla no tiene sentido para el proyecto, se desactiva en `.editorconfig` con un comentario en español explicando por qué; nunca con `#pragma` en el código.

2. **Formato verificado**
   - Paso en el CI: `dotnet format --verify-no-changes`. Si el código no respeta el formato, el CI falla.

3. **Tests de arquitectura**
   - Nuevo proyecto `tests/Prode.ArchitectureTests` usando la librería NetArchTest (o equivalente) que verifique:
     - `Prode.Domain` no depende de `Application`, `Infrastructure`, `Api` ni de `Microsoft.EntityFrameworkCore`.
     - `Prode.Application` no depende de `Infrastructure` ni de `Api`.
     - Los controladores (si existen) no dependen directamente de `Prode.Infrastructure`.
     - Ninguna clase fuera de los tests usa `DateTime.Now` ni `DateTime.UtcNow` (se debe usar `TimeProvider`).
   - Estos tests protegen las reglas de `CLAUDE.md` aunque un agente las olvide.

4. **Dependencias vulnerables**
   - Paso en el CI: `dotnet list package --vulnerable --include-transitive`. Si encuentra paquetes vulnerables, el CI falla.

5. **Orden del job `backend` en `ci.yml`**
   restore → format → build → tests unitarios → tests de arquitectura → dependencias vulnerables.

## Criterios de aceptación
- [ ] `dotnet build` falla ante cualquier advertencia nueva
- [ ] El CI falla si el código no respeta el formato
- [ ] Los tests de arquitectura existen y pasan
- [ ] Se comprobó que los tests de arquitectura detectan una violación (en un commit temporal que se revierte; se documenta en el PR)
- [ ] El CI falla si hay paquetes vulnerables
- [ ] El README explica en una sección breve qué verifica el CI y cómo correr esas verificaciones localmente

## Tests requeridos
- Los tests de arquitectura listados en el punto 3.

## Fuera de alcance
Análisis de cobertura, herramientas externas de pago y chequeos del frontend (se agregan cuando exista Angular).

## Depende de
Issue del CI (integración continua) cerrado.
