import { Pipe, PipeTransform } from '@angular/core';

const SECTIONS: Record<string, string> = {
  name: 'Nombre del torneo',
  teams: 'Equipos',
  matches: 'Partidos',
};

const ITEMS: Record<string, string> = { teams: 'Equipo', matches: 'Partido' };

const FIELDS: Record<string, string> = {
  name: 'nombre',
  code: 'código',
  homeCode: 'código del local',
  awayCode: 'código del visitante',
  kickoffUtc: 'fecha',
  stage: 'fase',
};

// Traduce la clave de un error de importación: "matches[3].kickoffUtc" → "Partido 4, fecha".
// El API numera desde 0 y aquí se cuenta desde 1. Una clave desconocida se devuelve igual.
@Pipe({ name: 'importErrorLocation' })
export class ImportErrorLocationPipe implements PipeTransform {
  transform(key: string): string {
    const match = /^(teams|matches)\[(\d+)\]\.(\w+)$/.exec(key);
    if (!match) {
      return SECTIONS[key] ?? key;
    }
    const [, list, index, field] = match;
    return `${ITEMS[list]} ${Number(index) + 1}, ${FIELDS[field] ?? field}`;
  }
}
