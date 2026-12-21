import { Component, input, numberAttribute } from '@angular/core';

// Esqueleto sin lógica: los tests de #34 se escriben antes que la implementación.
@Component({
  selector: 'app-final-result',
  template: '',
})
export class FinalResultComponent {
  readonly id = input.required<number, unknown>({ transform: numberAttribute });
}
