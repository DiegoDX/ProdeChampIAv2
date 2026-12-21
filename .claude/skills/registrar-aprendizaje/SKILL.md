---
name: registrar-aprendizaje
description: Registra en el proyecto Prode lo que se aprendió de un error o corrección (de la revisión, el CI o el usuario) y lo convierte en una regla para que no se repita. Úsalo al final de un ciclo con correcciones, o cuando el usuario diga que algo salió mal o que algo debe hacerse siempre de otra forma.
model: sonnet
effort: low
---

# Registrar un aprendizaje

El objetivo es que cada error se corrija una sola vez: la próxima vez, la regla ya está en el contexto de los agentes.

1. **Identifica qué falló y por qué.** Para cada corrección del ciclo (comentario de la revisión, falla del CI, pedido del usuario), responde:
   - ¿Qué pasó? (el síntoma)
   - ¿Cuál fue la causa? (falta de una regla, regla ambigua, issue incompleto, error puntual)
2. **Descarta lo puntual.** Un error de tipeo o un descuido aislado no genera regla. Solo registra lo que podría repetirse en otro issue.
3. **Decide dónde va la regla**, en este orden de preferencia:
   - Si ya existe una regla que lo cubre pero se ignoró o es ambigua: **reescribe esa regla** para que sea más clara. No agregues otra parecida.
   - Si lo puede verificar una herramienta (test de arquitectura, analizador, paso del CI): **propón un issue** con el skill `nuevo-issue`. Una verificación automática vale más que una regla escrita.
   - Si aplica a todo el proyecto: una línea en la sección correspondiente de `CLAUDE.md`.
   - Si aplica solo a un tipo de tarea (tests, revisión, Angular): una línea en el skill correspondiente.
   - Si el problema fue que el issue estaba incompleto: una línea en el skill `nuevo-issue` para que los próximos issues lo incluyan.
4. **Escribe la regla** en una sola línea, en imperativo y verificable. Bien: "Los endpoints de administrador usan siempre la política `AdminOnly`". Mal: "Tener cuidado con la seguridad".
5. **Agrega la entrada a `docs/aprendizajes.md`** con el formato de ese archivo (fecha, PR, qué pasó, causa, regla, dónde quedó).
6. **Mantén `CLAUDE.md` corto.** Si supera unas 150 líneas, propone mover las reglas de un tema a su skill o eliminar las que ya cubre una verificación automática.
7. **Commit separado** en la rama del PR actual: `Record lesson from #<n>`. Menciona en la descripción del PR qué regla se agregó o cambió, para que el usuario la apruebe junto con el merge.
