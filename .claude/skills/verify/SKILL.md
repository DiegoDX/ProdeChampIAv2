---
name: verify
description: Comprueba un cambio del proyecto Prode usándolo como lo haría un usuario, intenta romperlo y arregla lo que falle antes de darlo por terminado. Úsalo cada vez que termines algo que se pueda abrir o ejecutar, antes de decir que está listo, o cuando el usuario pida verificar un cambio.
---

# Verificar antes de decir que está listo

1. **Ábrelo como un usuario.** Levanta lo que haga falta según "Cómo ejecutarlo" del `README.md` y recorre el flujo completo: las pantallas, en un navegador real, también a 375px de ancho; un cambio solo del API, con peticiones reales. Usa datos de prueba en una base local, nunca datos reales.
2. **Intenta romperlo.** Prueba lo que haría un usuario distraído o malintencionado con lo que cambiaste: campos vacíos o inválidos, doble clic, recargar a mitad del flujo, entrar sin sesión o sin permiso, un partido ya comenzado.
3. **Arregla lo que falle** dentro del alcance del cambio y repite solo el paso que falló. Lo ajeno al cambio se anota y no se toca. Si después de 3 intentos sigue fallando, detente y explica el problema.
4. **Recién ahí di que está listo**, con una captura de lo que viste (o la respuesta real, si no hay pantalla), qué intentaste romper y qué arreglaste. No subas las capturas al repositorio.

Si algo no se pudo abrir o probar, dilo y márcalo como pendiente: no digas que está listo ni afirmes resultados que no comprobaste.
