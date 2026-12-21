---
name: ciclo-issues
description: Trabaja los issues del proyecto Prode en cadena como una fábrica (tests primero, implementación, revisión independiente, registro de aprendizajes), deteniéndose antes de cada merge. Úsalo cuando el usuario pida trabajar varios issues seguidos o continuar con el siguiente.
---

# Ciclo de issues (fábrica)

Recibe el número del issue inicial. Si no lo recibe, usa el issue abierto con el número más bajo (`gh issue list --state open`).

Cada etapa con "subagente nuevo" se lanza en un contexto separado, para que ningún agente evalúe su propio trabajo.

Para cada issue, en orden:

1. **Preparar.** Actualiza `main` (`git checkout main` y `git pull`). Lee `CLAUDE.md` y `docs/aprendizajes.md`. Comprueba que los issues de los que depende estén cerrados; si no, detente y avisa. Si el issue tiene una "Decisión pendiente", pide la decisión al usuario antes de seguir.
2. **Crear la rama** `feature/<n>-<descripcion-corta>`.
3. **Tests primero (subagente nuevo).** Lanza un subagente con `model: sonnet` que siga el skill `escribir-tests` usando solo el issue y `CLAUDE.md`, sin ver ni proponer la implementación. Debe dejar los tests en la rama, compilando y en rojo. Haz commit: `Add tests for #<n>`.
4. **Implementar.** Sigue el skill `implementar-issue` desde su paso 6, en la misma rama. Los tests del paso 3 son el contrato: no se borran, no se desactivan ni se cambian sus aserciones. Si un test parece incorrecto, no lo cambies: explícalo en el PR y espera la decisión del usuario.
5. **Abrir el PR** según `implementar-issue` (pasos 7 a 9).
6. **Revisión independiente (subagente nuevo).** Lanza un subagente con `model: sonnet` que siga el skill `revisar-pr`.
7. **Corregir.** Si la revisión marca problemas bloqueantes o importantes, corrígelos en la misma rama y repite el paso 6 con un subagente nuevo. Máximo 2 rondas; si persisten, detente y explícalo.
8. **Esperar el CI** con `gh pr checks <n> --watch`. Si falla, corrígelo según el paso 11 de `implementar-issue`.
9. **Registrar aprendizajes.** Si en los pasos 4, 7 u 8 hubo que corregir algo, sigue el skill `registrar-aprendizaje` antes de entregar. Si todo salió bien a la primera, sáltate este paso.
10. **Entregar y detenerse.** Cuando el CI esté en verde y la revisión diga "listo para merge", entrega al usuario:
    - El enlace del PR.
    - El resumen de la revisión y sus tres preguntas de entrevista.
    - Los aprendizajes registrados, si los hubo, con lo que cambió en `CLAUDE.md` o en los skills.
    - La frase: "Haz el merge y escríbeme 'listo' para seguir con el issue #<siguiente>."
11. **Nunca hagas el merge tú mismo.**
12. **Continuar.** Cuando el usuario responda "listo", comprueba con `gh pr view <n> --json state` que el PR quedó en estado `MERGED` y vuelve al paso 1 con el siguiente issue. Si no está merged, avísale y espera.
