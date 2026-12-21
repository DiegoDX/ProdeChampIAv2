import { Pipe, PipeTransform } from '@angular/core';

// Nombres en español de las fases que envía el API (MatchStage del dominio).
const STAGE_LABELS: Record<string, string> = {
  Group: 'Fase de grupos',
  Knockout: 'Eliminatoria',
};

// Muestra en español la fase de un partido. Una fase desconocida se muestra como llega.
@Pipe({ name: 'matchStageLabel' })
export class MatchStageLabelPipe implements PipeTransform {
  transform(stage: string): string {
    return STAGE_LABELS[stage] ?? stage;
  }
}
