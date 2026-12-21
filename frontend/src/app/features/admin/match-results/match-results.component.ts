import { Component, input } from '@angular/core';

// Stub del issue #32: todavía sin implementar.
@Component({
  selector: 'app-match-results',
  template: '',
})
export class MatchResultsComponent {
  readonly id = input.required<string>();
}
