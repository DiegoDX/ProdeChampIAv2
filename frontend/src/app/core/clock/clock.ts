import { InjectionToken } from '@angular/core';

// Reloj de la aplicación. Los componentes obtienen la hora actual con CLOCK y nunca con
// `new Date()` directo, para que los tests puedan fijar el instante (equivale al TimeProvider
// del backend). `now()` devuelve un Date: la comparación con las fechas UTC del API se hace
// con getTime(), que no depende de la zona horaria.
export interface Clock {
  now(): Date;
}

export const CLOCK = new InjectionToken<Clock>('CLOCK', {
  providedIn: 'root',
  factory: () => ({ now: () => new Date() }),
});
