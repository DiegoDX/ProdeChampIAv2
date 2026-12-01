import { DestroyRef, Injectable, Signal, inject, signal } from '@angular/core';
import { CLOCK } from './clock';

// Cada cuánto se actualiza la hora reactiva. El backend decide igual en el límite exacto;
// esto es para que la pantalla se bloquee sola si queda abierta cuando empieza un partido.
export const CURRENT_TIME_REFRESH_MS = 10_000;

// Hora actual como signal, leída de CLOCK. Los `computed` que dependen de "ya comenzó" la usan
// para recalcularse con el paso del tiempo; CLOCK.now() solo no es reactivo.
@Injectable({ providedIn: 'root' })
export class CurrentTime {
  private readonly clock = inject(CLOCK);
  private readonly current = signal(this.clock.now());

  readonly now: Signal<Date> = this.current.asReadonly();

  constructor() {
    const timer = setInterval(() => this.refresh(), CURRENT_TIME_REFRESH_MS);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }

  refresh(): void {
    this.current.set(this.clock.now());
  }
}
