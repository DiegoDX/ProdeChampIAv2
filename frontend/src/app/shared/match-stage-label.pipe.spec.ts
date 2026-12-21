import { MatchStageLabelPipe } from './match-stage-label.pipe';

describe('MatchStageLabelPipe', () => {
  it.each([
    ['Group', 'Fase de grupos'],
    ['Knockout', 'Eliminatoria'],
    ['Otra', 'Otra'],
  ])('transform_%s_Returns%s', (stage, expected) => {
    expect(new MatchStageLabelPipe().transform(stage)).toBe(expected);
  });
});
