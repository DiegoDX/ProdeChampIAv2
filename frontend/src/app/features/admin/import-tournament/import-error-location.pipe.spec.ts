import { ImportErrorLocationPipe } from './import-error-location.pipe';

describe('ImportErrorLocationPipe', () => {
  // Claves que genera TournamentService en el backend.
  it.each([
    ['name', 'Nombre del torneo'],
    ['teams', 'Equipos'],
    ['matches', 'Partidos'],
    ['teams[0].name', 'Equipo 1, nombre'],
    ['teams[11].code', 'Equipo 12, código'],
    ['matches[0].homeCode', 'Partido 1, código del local'],
    ['matches[1].awayCode', 'Partido 2, código del visitante'],
    ['matches[3].kickoffUtc', 'Partido 4, fecha'],
    ['matches[4].stage', 'Partido 5, fase'],
  ])('transform_ApiKey_ReturnsSpanishLocation (%s)', (key, expected) => {
    expect(new ImportErrorLocationPipe().transform(key)).toBe(expected);
  });

  it('transform_UnknownKey_ReturnsKeyUnchanged', () => {
    expect(new ImportErrorLocationPipe().transform('venues[0].city')).toBe('venues[0].city');
  });
});
