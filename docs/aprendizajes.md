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

### 2026-12-21 · PR #43 · Foco perdido y error no anunciado
- **Qué pasó:** la revisión marcó dos problemas importantes en la pantalla de resultado final. Al pulsar "Guardar", el botón se reemplazaba por la confirmación y el foco se perdía. El error por no elegir campeón no se anunciaba a los lectores de pantalla ni estaba asociado al selector.
- **Causa:** faltaba una regla de accesibilidad en las convenciones de Angular. La verificación en Chrome se hizo con clics, así que no mostró el problema.
- **Regla:**
  - Si una acción quita el elemento con foco, el foco se mueve a lo que aparece en su lugar.
  - Los errores que aparecen tras una acción llevan `role="alert"`, y los de un campo se asocian a él con `aria-invalid` y `aria-describedby`.
- **Dónde quedó:** `.claude/skills/angular-convenciones/SKILL.md`, sección Interfaz.

### 2026-12-21 · PR #38 · Valor de un enum del API mostrado en inglés
- **Qué pasó:** la revisión detectó que la tarjeta de resultados mostraba la fase del partido como llega del API ("Group", "Knockout"). Se veía en las capturas de la verificación en Chrome y no se advirtió. La tarjeta de pronósticos ya tenía el mismo defecto.
- **Causa:** la regla de textos en español no mencionaba los valores que vienen del API. Los tests no podían detectarlo: usaban `stage: 'Grupo A'`, un valor que el API nunca devuelve.
- **Regla:**
  - Los valores de enums del API se traducen con un pipe de `shared/` antes de mostrarlos.
  - Los datos simulados de los tests usan valores que el API devuelve de verdad.
- **Dónde quedó:** `.claude/skills/angular-convenciones/SKILL.md`, secciones Interfaz y Pruebas.

### 2026-12-01 · PR #30 · Hora congelada, guardado sin estado y verificación no hecha
- **Qué pasó:** la revisión marcó tres problemas importantes.
  - El bloqueo del pronóstico se calculaba con un `computed` sobre `CLOCK.now()`, que no es reactivo. Con la pantalla abierta, un partido que empezaba seguía editable.
  - Guardar un pronóstico no mostraba carga ni confirmación.
  - El PR declaraba que no se podía verificar el flujo en un navegador porque "no hay SQL Server", sin haberlo comprobado (había LocalDB). Además afirmaba que no había desplazamiento a 375px sin haberlo medido.

  Además, al comprobar los tests nuevos quitando el comportamiento, apareció que `expect(undefined).toContain(fn)` pasa en Vitest.
- **Causa:**
  - Faltaba una regla sobre el estado que depende de la hora en la interfaz.
  - La regla de estado de carga era ambigua: se leía solo como carga de datos.
  - Ninguna regla pedía verificar en un navegador los criterios visibles, ni comprobar qué hay disponible antes de dar algo por imposible.
- **Regla:**
  - Lo que depende de la hora se calcula con la signal `CurrentTime.now()`, y las acciones vuelven a mirar `CLOCK.now()`.
  - El estado de carga incluye las acciones (botón deshabilitado y confirmación).
  - Los criterios visibles se verifican en un navegador real, comprobando antes qué hay en la máquina. Nunca se afirma un resultado no comprobado.
  - Para buscar funciones u objetos en una lista, se usa `includes(...)` y no `toContain`.
- **Dónde quedó:**
  - `.claude/skills/angular-convenciones/SKILL.md`: secciones Componentes, Interfaz y Pruebas.
  - `.claude/skills/implementar-issue/SKILL.md`: paso 7.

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
