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

### 2026-12-01 · PR #29 · Comportamiento agregado al implementar sin sus tests
- **Qué pasó:** la revisión marcó dos problemas importantes. El origen de CORS por defecto, que solo se permite en Development, no tenía tests: nada impedía abrir `localhost` en producción. Y el componente "Mis ligas", con estados de carga, error, lista vacía y logout, no tenía spec.
- **Causa:** el ciclo escribe los tests antes de implementar, a partir del issue, así que no cubren las decisiones de la implementación. Ninguna regla pedía probar lo que se agrega después. La regla de Angular sobre componentes con lógica era ambigua: sus ejemplos (deshabilitar, resaltar, validar) no incluían estados ni acciones.
- **Regla:** todo comportamiento que se agregue y que no cubran los tests escritos antes lleva sus propios tests en el mismo PR, y se comprueba que fallen si se quita; todo componente de Angular con estados o acciones tiene su spec.
- **Dónde quedó:** `.claude/skills/implementar-issue/SKILL.md`, paso 7, y `.claude/skills/angular-convenciones/SKILL.md`, sección Pruebas (regla reescrita).

### 2026-11-30 · PR #28 · Tests en rojo por la preparación, no por el código faltante
- **Qué pasó:** al implementar, 3 tests de `MatchResultServiceTests` seguían fallando con `ArgumentOutOfRangeException: Cannot go back in time`. Fallaban antes de llamar al servicio: el `FakeTimeProvider` se creaba después del partido y los tests lo retrocedían. El subagente de tests había informado que todos fallaban por `NotImplementedException`. El usuario decidió reescribirlos con un subagente nuevo.
- **Causa:** falta de regla. El skill `escribir-tests` pedía que los tests compilaran y fallaran, pero no que se comprobara por qué fallaban.
- **Regla:** verifica en la salida de `dotnet test` que cada test nuevo falle por el código que falta y no por su preparación; si falla en la preparación, corrígelo antes de entregarlo.
- **Dónde quedó:** `.claude/skills/escribir-tests/SKILL.md`, paso 4.

### 2026-11-30 · PR #25 · Paso del CI que nunca fallaba
- **Qué pasó:** el paso "Vulnerable dependencies" se dio por bueno sin probarlo con un paquete vulnerable. La primera revisión detectó que el README describía mal qué corta el CI (en realidad lo corta la auditoría de NuGet en el restore); la segunda, que el paso nunca fallaba: `dotnet list package` hacía su propio restore, que fallaba sin listar paquetes, y sin `pipefail` el `tee` ocultaba el error.
- **Causa:** falta de regla. Solo se exigía probar con una violación los tests de arquitectura, no cada verificación nueva del CI.
- **Regla:** cada verificación nueva del CI se comprueba haciéndola fallar con un caso real, ejecutando el paso tal como lo corre el CI, y el resultado se documenta en el PR.
- **Dónde quedó:** `.claude/skills/implementar-issue/SKILL.md`, paso 7.
