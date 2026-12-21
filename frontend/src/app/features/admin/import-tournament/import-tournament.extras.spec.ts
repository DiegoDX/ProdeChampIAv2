import type { Mock } from 'vitest';
import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Subject } from 'rxjs';
import { ImportTournamentResponse } from '../tournament-import.models';
import { TournamentImportService } from '../tournament-import.service';
import { ImportTournamentComponent } from './import-tournament.component';

// Comportamiento agregado al implementar, que no cubren los tests escritos a partir del issue.
describe('ImportTournamentComponent extras', () => {
  let fixture: ComponentFixture<ImportTournamentComponent>;
  let importTournament: Mock;
  let response: Subject<ImportTournamentResponse>;

  beforeEach(() => {
    response = new Subject();
    importTournament = vi.fn(() => response);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: TournamentImportService, useValue: { importTournament } },
      ],
    });
    fixture = TestBed.createComponent(ImportTournamentComponent);
    fixture.detectChanges();
  });

  function element(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function text(): string {
    fixture.detectChanges();
    return element().textContent ?? '';
  }

  function input(): HTMLInputElement {
    return element().querySelector<HTMLInputElement>('input[type="file"]')!;
  }

  // Archivo cuya lectura termina cuando el test lo decide.
  function choose(read: Promise<string>, name = 'torneo.json'): void {
    const file = { name, text: () => read } as File;
    Object.defineProperty(input(), 'files', { value: [file], configurable: true });
    input().dispatchEvent(new Event('change'));
  }

  async function chooseAndSend(): Promise<void> {
    choose(Promise.resolve('{"name":"Copa"}'));
    await vi.waitFor(() => expect(text()).toContain('0 equipos'));
    element().querySelector('button')!.click();
    fixture.detectChanges();
  }

  // Simula el valor que el navegador guarda del archivo elegido.
  function trackValue(): { value: string } {
    const state = { value: 'C:\\fakepath\\torneo.json' };
    Object.defineProperty(input(), 'value', {
      get: () => state.value,
      set: (value: string) => (state.value = value),
      configurable: true,
    });
    return state;
  }

  function openSelector(): void {
    const click = new MouseEvent('click', { cancelable: true });
    click.preventDefault();
    input().dispatchEvent(click);
  }

  it('chooseFile_ReadFails_ShowsInvalidFileMessage', async () => {
    choose(Promise.reject(new Error('NotReadableError')));

    await vi.waitFor(() => expect(text()).toContain('JSON'));
    expect(element().querySelector('[role="alert"]')).not.toBeNull();
  });

  it('chooseFile_FirstReadEndsAfterSecond_KeepsLastFile', async () => {
    let endFirst!: (content: string) => void;
    choose(new Promise((resolve) => (endFirst = resolve)), 'primero.json');
    choose(Promise.resolve('{"name":"Segunda copa"}'), 'segundo.json');
    await vi.waitFor(() => expect(text()).toContain('Segunda copa'));

    endFirst('{"name":"Primera copa"}');
    await new Promise((resolve) => setTimeout(resolve));

    expect(text()).toContain('segundo.json');
    expect(text()).toContain('Segunda copa');
    expect(text()).not.toContain('Primera copa');
  });

  it('preview_OneTeamWithoutName_UsesSingularAndPlaceholder', async () => {
    choose(Promise.resolve('{"teams":[{}],"matches":[{}]}'));

    await vi.waitFor(() => expect(text()).toContain('Sin nombre'));
    expect(text()).toMatch(/1 equipo · 1 partido(?!s)/);
  });

  it('import_Sending_DisablesFileInput', async () => {
    await chooseAndSend();

    expect(input().disabled).toBe(true);
  });

  // El navegador no emite `change` si se elige el mismo archivo sin limpiar antes la selección.
  it('openSelector_AfterRejectedFile_ClearsSelectionToAllowSameFile', async () => {
    await chooseAndSend();
    response.error(new HttpErrorResponse({ status: 400, error: { errors: { name: ['x'] } } }));
    fixture.detectChanges();
    const selection = trackValue();

    openSelector();

    expect(selection.value).toBe('');
  });

  it('openSelector_AfterSuccess_KeepsSelection', async () => {
    await chooseAndSend();
    response.next({ id: 1, name: 'Copa', teamsCount: 0, matchesCount: 0 });
    fixture.detectChanges();
    const selection = trackValue();

    openSelector();

    expect(selection.value).not.toBe('');
  });

  // Un tipo incorrecto (ej. "name": 5) falla antes de validar: 400 sin `errors`.
  it.each([
    ['without body', null],
    ['with technical title', { title: 'Microsoft.AspNetCore.Http.BadHttpRequestException' }],
  ])('import_400WithoutErrorList_ShowsWrongTypeMessage (%s)', async (_case, body) => {
    await chooseAndSend();

    response.error(new HttpErrorResponse({ status: 400, error: body }));

    expect(text()).toContain('tipo incorrecto');
    expect(text()).not.toContain('Microsoft');
  });

  it('import_400_ShowsLocationInSpanish', async () => {
    await chooseAndSend();

    response.error(
      new HttpErrorResponse({ status: 400, error: { errors: { 'matches[3].stage': ['mal'] } } }),
    );
    fixture.detectChanges();

    expect(element().querySelector('li')?.textContent).toContain('Partido 4, fase');
  });
});
