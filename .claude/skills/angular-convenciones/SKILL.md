---
name: angular-convenciones
description: Convenciones del frontend Angular del proyecto Prode (estructura, componentes, servicios, estilos y pruebas). Úsalo al crear o modificar cualquier código dentro de /frontend.
---

# Convenciones del frontend Angular

Aplica estas reglas a todo el código en `/frontend`, además de las de `CLAUDE.md`.

## Estructura
- `src/app/core/`: servicios globales, interceptores, guards y modelos compartidos.
- `src/app/features/<feature>/`: una carpeta por funcionalidad (`admin`, `auth`, `leagues`, `predictions`, `ranking`), con sus componentes, servicios y rutas.
- `src/app/shared/`: componentes, pipes y utilidades reutilizables sin lógica de negocio.

## Componentes
- Solo componentes *standalone*; sin `NgModule`.
- Rutas de cada feature con carga diferida (`loadComponent` o `loadChildren`).
- Formularios reactivos, nunca formularios por plantilla.
- Componentes de presentación sin llamadas HTTP: reciben datos por `input` y emiten eventos por `output`.
- Usa signals para el estado local y del servicio cuando simplifique el código.
- Lo que depende de la hora actual (por ejemplo, "el partido ya comenzó") se calcula con la signal `CurrentTime.now()`, no con `CLOCK.now()` dentro de un `computed`, que no se recalcula al pasar el tiempo. Las acciones (guardar, pedir datos) vuelven a mirar `CLOCK.now()` en ese momento.

## Servicios y datos
- Toda llamada HTTP vive en un servicio de la feature, nunca en el componente.
- Interfaces TypeScript que reflejan los DTO del backend, en inglés.
- La URL del API sale de `environment`, nunca escrita a mano.
- Las fechas llegan en UTC y se muestran en la zona horaria del navegador.

## Interfaz
- Textos visibles en español; nombres de código en inglés. Los valores de enums del API (`Group`, `Finished`) nunca se muestran tal como llegan: se traducen con un pipe de `shared/` (ej. `matchStageLabel`).
- Diseño adaptable a celular primero (375px de ancho como referencia).
- Siempre mostrar estado de carga y mensajes de error en español, también en las acciones: mientras se guarda, el botón se deshabilita y lo indica, y al terminar bien se confirma.
- Si una acción quita de la pantalla el elemento con foco (ej. un botón que se reemplaza por una confirmación), mueve el foco a lo que aparece en su lugar.
- Los errores que aparecen tras una acción llevan `role="alert"`; los de un campo, además, se asocian a él con `aria-invalid` y `aria-describedby`.

## Pruebas
- Los datos simulados usan valores que el API devuelve de verdad (`stage: 'Group'`, no `'Grupo A'`): compruébalos en los DTO y enums del backend.
- Cada servicio con pruebas usando `HttpClient` simulado.
- Todo componente con lógica tiene su spec: validaciones, deshabilitar o resaltar, estados de carga, error y lista vacía, y acciones (navegar, cerrar sesión). Solo quedan sin spec los que únicamente alojan rutas o muestran texto fijo.
- Para comprobar que una lista contiene una función u objeto, usa `includes(...)` con `toBe(true)` o `toEqual`: en Vitest, `expect(undefined).toContain(fn)` pasa.
- Ejecutar `ng build` y `ng test --watch=false` antes de abrir el PR.
