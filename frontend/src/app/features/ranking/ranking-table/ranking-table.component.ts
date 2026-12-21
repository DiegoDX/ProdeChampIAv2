import { Component, input } from '@angular/core';
import { RankingEntryDto } from '../ranking.models';

// Tabla del ranking de una liga. Componente de presentación: resalta la fila del usuario actual.
// El orden y las posiciones (con empates 1, 1, 3) ya vienen calculados por el backend.
@Component({
  selector: 'app-ranking-table', // la etiqueta HTML para usarlo: <app-ranking-table>
  // template el HTML (aquí escrito dentro del mismo archivo)
  template: `
    <table>
      <thead>
        <tr>
          <th scope="col">#</th>
          <th scope="col">Nombre</th>
          <th scope="col" title="Puntos">Pts</th>
          <th scope="col" title="Resultados exactos">Exactos</th>
          <th scope="col" title="Aciertos de ganador o empate">Ganador</th>
        </tr>
      </thead>
      <tbody>
        @for (entry of entries(); track entry.userId) {
          <tr [class.current-user]="entry.userId === currentUserId()">
            <td>{{ entry.position }}</td>
            <td>{{ entry.displayName }}</td>
            <td>{{ entry.totalPoints }}</td>
            <td>{{ entry.exactHits }}</td>
            <td>{{ entry.outcomeHits }}</td>
          </tr>
        }
      </tbody>
    </table>
  `,
  // el CSS, que solo afecta a este componente
  styles: `
    table {
      width: 100%;
      border-collapse: collapse;
    }

    th,
    td {
      padding: 0.5rem 0.4rem;
      text-align: right;
      border-bottom: 1px solid #dde1e7;
    }

    th:nth-child(2),
    td:nth-child(2) {
      text-align: left;
      overflow-wrap: anywhere;
    }

    .current-user {
      background: #e6f4ec;
      font-weight: 600;
    }
  `,
})
export class RankingTableComponent {
  readonly entries = input.required<RankingEntryDto[]>(); // dato que recibe del padre
  readonly currentUserId = input<number | null>(null);
}
