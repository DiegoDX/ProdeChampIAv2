---
name: ciclo-issues
description: Trabaja los issues del proyecto Prode en cadena como una fábrica (tests primero, implementación, revisión independiente, registro de aprendizajes). Hace el merge automático de los PRs de bajo riesgo y se detiene en los que necesitan aprobación humana y después de 3 issues seguidos. Úsalo cuando el usuario pida trabajar varios issues seguidos o continuar con el siguiente.
---

# Ciclo de issues (fábrica)

Recibe el número del issue inicial. Si no lo recibe, usa el issue abierto con el número más bajo (`gh issue list --state open`).

Cada etapa con "subagente nuevo" se lanza en un contexto separado, para que ningún agente evalúe su propio trabajo.

Para cada issue, en orden:

1. **Preparar.** Actualiza `main` (`git checkout main` y `git pull`). Lee `CLAUDE.md` y `docs/aprendizajes.md`. Comprueba que los issues de los que depende estén cerrados; si no, detente y avisa. Si el issue tiene una "Decisión pendiente", pide la decisión al usuario antes de seguir.
2. **Crear la rama** `feature/<issue>-<descripcion-corta>`.
3. **Tests primero (subagente nuevo).** Lanza un subagente con `model: sonnet` que siga el skill `escribir-tests` en esa rama, usando solo el issue y `CLAUDE.md`, sin ver ni proponer la implementación. Debe dejar los tests en la rama, compilando y en rojo. Haz commit: `Add tests for #<issue>`.
4. **Implementar.** Sigue el skill `implementar-issue` desde su paso 6, en la misma rama. Los tests del paso 3 son el contrato: no se borran, no se desactivan ni se cambian sus aserciones. Si un test parece incorrecto, no lo cambies: explícalo en el PR y espera la decisión del usuario.
5. **Verificar y abrir el PR** según `implementar-issue` (pasos 7 a 9). El paso 7 incluye el skill `verify`: no abras el PR sin haberlo seguido si el cambio se puede abrir o ejecutar.
6. **Revisión independiente (subagente nuevo).** Lanza un subagente con `model: sonnet` que siga el skill `revisar-pr` con el número del PR. Es de solo lectura: no edita archivos, no hace commits ni cambia de rama.
7. **Corregir.** Si la revisión marca problemas bloqueantes o importantes, corrígelos en la misma rama, sigue otra vez `verify` solo sobre lo corregido (si se puede abrir o ejecutar) y repite el paso 6 con un subagente nuevo. Máximo 2 rondas; si persisten, detente y explícalo.
8. **Esperar el CI** con `gh pr checks <pr> --watch`. Si falla, corrígelo según el paso 11 de `implementar-issue`.
9. **Registrar aprendizajes.** Si en los pasos 4, 7 u 8 hubo que corregir algo, sigue el skill `registrar-aprendizaje` antes de entregar. Si todo salió bien a la primera, sáltate este paso.
10. **Clasificar el PR.** Con el CI en verde y la revisión en "listo para merge", mira qué cambia: `gh pr view <pr> --json files,additions,deletions` y `gh pr diff <pr>`. Necesita aprobación humana si cumple al menos una de estas condiciones:
    - Toca migraciones o el esquema de la base de datos.
    - Toca autenticación, JWT, contraseñas o permisos de administrador.
    - Cambia las reglas de puntaje.
    - Modifica o borra un test que ya existía en `main`.
    - Cambia `CLAUDE.md`, skills, agentes, hooks o workflows de `.github` (incluye lo que haya cambiado el paso 9).
    - Agrega o actualiza paquetes NuGet o npm.
    - Toca despliegue, Azure o secretos.
    - Cambia más de 400 líneas de código (agregadas más borradas). No cuentan los tests, la documentación (`.md`) ni los archivos generados. Se calcula con el comando de abajo.
    - La revisión encontró problemas bloqueantes o importantes en cualquiera de sus rondas, aunque ya estén corregidos.

    Si dudas de si una condición se cumple, trátala como cumplida.

    Líneas de código del PR:

    ```bash
    gh pr view <pr> --json files --jq '[.files[] | select(.path | test("^backend/tests/|\\.spec\\.ts$|\\.md$|/Migrations/|package-lock\\.json$") | not) | .additions + .deletions] | add // 0'
    ```
11. **Merge.**
    - **Si necesita aprobación humana**, no hagas el merge. Detente y entrega al usuario:
      - El enlace del PR y las condiciones del paso 10 que cumple.
      - Lo que se comprobó con `verify`, con su captura, y lo que quedó pendiente de probar.
      - El resumen de la revisión y sus tres preguntas de entrevista.
      - Los aprendizajes registrados, si los hubo, con lo que cambió en `CLAUDE.md` o en los skills.
      - La frase: "Haz el merge y escríbeme 'listo' para seguir con el issue #<siguiente>."

      Cuando responda "listo", comprueba con `gh pr view <pr> --json state` que el PR quedó en estado `MERGED`. Si no lo está, avísale y espera.
    - **Si es de bajo riesgo:**
      1. Comprueba con `gh pr checks <pr>` que todos los checks del último commit pasaron. No confíes en que `--auto` los espere: solo espera los que la protección de `main` exige.
      2. Ejecuta `gh pr merge <pr> --auto --squash --delete-branch`.
      3. Espera a que `gh pr view <pr> --json state` devuelva `MERGED`. Si no ocurre en 10 minutos, detente y explica qué lo bloquea. Nunca uses `--admin` ni cambies la protección de la rama para forzarlo.
      4. Registra el merge en `docs/bitacora.md`, con el formato que indica ese archivo. Hazlo desde `main` actualizado, en una rama `docs/bitacora-<pr>` con su propio PR, y haz el merge con el mismo comando cuando su CI esté en verde. Ese PR solo puede tocar `docs/bitacora.md`; no lleva revisión ni entrada propia, y no cuenta como issue.
12. **Continuar.** Vuelve al paso 1 con el siguiente issue abierto. **Detente siempre después de 3 issues seguidos**, aunque todos sean de bajo riesgo. Cuentan todos los issues terminados desde el inicio del ciclo o desde el último resumen, también los que aprobó el usuario. Muestra un resumen con cada issue, su PR, qué se hizo, si el merge fue automático o del usuario, y los aprendizajes registrados. Espera a que el usuario pida seguir.
