# Aprendizajes de la fábrica

Registro de errores que ocurrieron al construir el proyecto y la regla que se agregó para que no se repitan. Lo mantiene el skill `registrar-aprendizaje`.

Cómo leerlo: la regla vigente vive en el lugar indicado en "Dónde quedó" (`CLAUDE.md`, un skill o una verificación del CI). Este archivo es el historial: explica por qué existe cada regla.

## Formato de cada entrada

### AAAA-MM-DD · PR #n · título corto
- **Qué pasó:** el síntoma (qué detectó la revisión, el CI o el usuario).
- **Causa:** por qué ocurrió (falta de regla, regla ambigua, issue incompleto).
- **Regla:** la regla en una línea, en imperativo.
- **Dónde quedó:** archivo y sección (o número del issue de la verificación automática).

---

<!-- Las entradas nuevas van debajo de esta línea, la más reciente primero. -->

### 2026-11-30 · PR #25 · Paso del CI que nunca fallaba
- **Qué pasó:** el paso "Vulnerable dependencies" se dio por bueno sin probarlo con un paquete vulnerable. La primera revisión detectó que el README describía mal qué corta el CI (en realidad lo corta la auditoría de NuGet en el restore); la segunda, que el paso nunca fallaba: `dotnet list package` hacía su propio restore, que fallaba sin listar paquetes, y sin `pipefail` el `tee` ocultaba el error.
- **Causa:** falta de regla. Solo se exigía probar con una violación los tests de arquitectura, no cada verificación nueva del CI.
- **Regla:** cada verificación nueva del CI se comprueba haciéndola fallar con un caso real, ejecutando el paso tal como lo corre el CI, y el resultado se documenta en el PR.
- **Dónde quedó:** `.claude/skills/implementar-issue/SKILL.md`, paso 7.
