import { TestBed } from '@angular/core/testing';
import { CLOCK } from './clock';
import { CURRENT_TIME_REFRESH_MS, CurrentTime } from './current-time';

// La hora reactiva se actualiza sola cada cierto tiempo, para que la pantalla se bloquee
// cuando empieza un partido aunque nadie recargue la página.
describe('CurrentTime', () => {
  let now: Date;

  beforeEach(() => {
    vi.useFakeTimers();
    now = new Date('2026-06-11T18:59:00Z');
    TestBed.configureTestingModule({
      providers: [{ provide: CLOCK, useValue: { now: () => now } }],
    });
  });

  afterEach(() => {
    TestBed.resetTestingModule();
    vi.useRealTimers();
  });

  it('now_Created_ReturnsClockTime', () => {
    const time = TestBed.inject(CurrentTime);

    expect(time.now()).toEqual(new Date('2026-06-11T18:59:00Z'));
  });

  it('now_AfterRefreshInterval_ReturnsNewClockTime', () => {
    const time = TestBed.inject(CurrentTime);
    now = new Date('2026-06-11T19:00:00Z');

    vi.advanceTimersByTime(CURRENT_TIME_REFRESH_MS);

    expect(time.now()).toEqual(new Date('2026-06-11T19:00:00Z'));
  });

  it('now_BeforeRefreshInterval_KeepsPreviousTime', () => {
    const time = TestBed.inject(CurrentTime);
    now = new Date('2026-06-11T19:00:00Z');

    vi.advanceTimersByTime(CURRENT_TIME_REFRESH_MS - 1);

    expect(time.now()).toEqual(new Date('2026-06-11T18:59:00Z'));
  });

  it('refresh_Called_ReadsClockImmediately', () => {
    const time = TestBed.inject(CurrentTime);
    now = new Date('2026-06-11T19:00:00Z');

    time.refresh();

    expect(time.now()).toEqual(new Date('2026-06-11T19:00:00Z'));
  });

  // Al destruirse el inyector, el temporizador se detiene.
  it('destroy_InjectorReset_StopsTimer', () => {
    TestBed.inject(CurrentTime);

    TestBed.resetTestingModule();

    expect(vi.getTimerCount()).toBe(0);
  });
});
