import type { Mock } from 'vitest';
import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Subject } from 'rxjs';
import { ImportTournamentResponse } from '../tournament-import.models';
import { TournamentImportService } from '../tournament-import.service';
import { ImportTournamentComponent } from './import-tournament.component';

const GENERIC_ERROR = 'No se pudo completar la solicitud. Intenta de nuevo.';
const INVALID_FILE = /json/i;

const validFile = {
  name: 'Copa Ficticia 2026',
  teams: [
    { name: 'Atlántida', code: 'ATL' },
    { name: 'Borealia', code: 'BOR' },
    { name: 'Costa Esmeralda', code: 'CES' },
  ],
  matches: [
    { homeCode: 'ATL', awayCode: 'BOR', kickoffUtc: '2026-06-15T19:00:00Z', stage: 'Group' },
    { homeCode: 'CES', awayCode: 'ATL', kickoffUtc: '2026-06-15T22:00:00Z', stage: 'Group' },
  ],
};

const created: ImportTournamentResponse = {
  id: 5,
  name: 'Copa Ficticia 2026',
  teamsCount: 3,
  matchesCount: 2,
};

describe('ImportTournamentComponent', () => {
  let fixture: ComponentFixture<ImportTournamentComponent>;
  let importTournament: Mock;
  // Una respuesta pendiente por cada llamada, en orden.
  let responses: Subject<ImportTournamentResponse>[];

  beforeEach(async () => {
    responses = [];
    importTournament = vi.fn(() => {
      const response = new Subject<ImportTournamentResponse>();
      responses.push(response);
      return response;
    });
    await TestBed.configureTestingModule({
      imports: [ImportTournamentComponent],
      providers: [
        provideRouter([]),
        { provide: TournamentImportService, useValue: { importTournament } },
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(ImportTournamentComponent);
    await render();
  });

  async function render(): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  function element(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function text(): string {
    return element().textContent ?? '';
  }

  function button(): HTMLButtonElement {
    const found = Array.from(element().querySelectorAll('button')).find((b) =>
      /importar/i.test(b.textContent ?? ''),
    );
    return found as HTMLButtonElement;
  }

  async function chooseFile(content: string): Promise<void> {
    const input = element().querySelector<HTMLInputElement>('input[type="file"]')!;
    const file = new File([content], 'torneo.json', { type: 'application/json' });
    Object.defineProperty(input, 'files', { value: [file], configurable: true });
    input.dispatchEvent(new Event('change'));
    await vi.waitFor(async () => {
      await render();
      expect(text()).toMatch(/equipos|json/i);
    });
  }

  async function chooseValid(): Promise<void> {
    await chooseFile(JSON.stringify(validFile));
  }

  async function failWith(error: HttpErrorResponse): Promise<void> {
    responses[responses.length - 1].error(error);
    await render();
  }

  it('render_Initial_HasFileInputAndDisabledImportButton', () => {
    const input = element().querySelector<HTMLInputElement>('input[type="file"]');

    expect(input).not.toBeNull();
    expect(input!.accept).toContain('.json');
    expect(button().disabled).toBe(true);
  });

  it('chooseFile_Valid_ShowsPreviewWithNameAndCountsAndSendsNothing', async () => {
    await chooseValid();

    expect(text()).toContain('Copa Ficticia 2026');
    expect(text()).toMatch(/3\s+equipos/i);
    expect(text()).toMatch(/2\s+partidos/i);
    expect(importTournament).not.toHaveBeenCalled();
    expect(button().disabled).toBe(false);
  });

  it('import_ValidFile_SendsParsedContentOnce', async () => {
    await chooseValid();

    button().click();

    expect(importTournament).toHaveBeenCalledTimes(1);
    expect(importTournament).toHaveBeenCalledWith(validFile);
  });

  it.each([
    ['unreadable JSON', '{"name": "X", '],
    ['empty file', ''],
    ['whitespace only', '   \n '],
    ['array', '[1, 2]'],
    ['string', '"hola"'],
    ['number', '42'],
    ['null', 'null'],
  ])('chooseFile_%s_ShowsMessageAndSendsNothing', async (_case, content) => {
    await chooseFile(content);

    const alert = element().querySelector('[role="alert"]');
    expect(alert?.textContent).toMatch(INVALID_FILE);
    expect(button().disabled).toBe(true);
    expect(importTournament).not.toHaveBeenCalled();
  });

  // Las reglas del torneo las valida el backend: la vista previa no debe romperse.
  it.each([
    ['without teams', { name: 'Solo nombre', matches: [] }],
    ['without matches', { name: 'Solo nombre', teams: [] }],
    ['teams and matches not arrays', { name: 'X', teams: 'a', matches: 3 }],
    ['empty object', {}],
  ])('chooseFile_Object%s_ShowsPreviewWithoutFailing', async (_case, content) => {
    await chooseFile(JSON.stringify(content));

    expect(element().querySelector('[role="alert"]')).toBeNull();
    expect(text()).toMatch(/0\s+equipos|0\s+partidos/i);
    expect(button().disabled).toBe(false);
  });

  it('import_ApiReturns400WithSeveralErrors_ListsAllWithTheirLocation', async () => {
    await chooseValid();
    button().click();

    await failWith(
      new HttpErrorResponse({
        status: 400,
        error: {
          title: 'El archivo del torneo tiene datos inválidos. No se guardó nada.',
          errors: {
            'teams[0].code': ['El código del equipo debe tener exactamente 3 letras (ej. ARG).'],
            'teams[2].name': ['El equipo repetido.', 'Nombre demasiado largo.'],
            'matches[1].homeCode': ['El código de equipo no corresponde a ningún equipo.'],
          },
        },
      }),
    );

    expect(text()).toContain('El archivo del torneo tiene datos inválidos');
    const items = Array.from(element().querySelectorAll('li')).map((li) => li.textContent ?? '');
    const itemWith = (message: string) => items.find((i) => i.includes(message)) ?? '';
    expect(itemWith('exactamente 3 letras')).toContain('teams[0].code');
    expect(itemWith('El equipo repetido.')).toContain('teams[2].name');
    expect(itemWith('Nombre demasiado largo.')).toContain('teams[2].name');
    expect(itemWith('no corresponde a ningún equipo')).toContain('matches[1].homeCode');
  });

  it('import_ApiReturns400_AllowsRetry', async () => {
    await chooseValid();
    button().click();

    await failWith(
      new HttpErrorResponse({ status: 400, error: { title: 'x', errors: { teams: ['Faltan'] } } }),
    );

    expect(button().disabled).toBe(false);
  });

  it('import_NoServerResponse_ShowsGenericMessageAndAllowsRetry', async () => {
    await chooseValid();
    button().click();

    await failWith(new HttpErrorResponse({ status: 0, error: new ProgressEvent('error') }));

    expect(element().querySelector('[role="alert"]')?.textContent).toContain(GENERIC_ERROR);
    expect(button().disabled).toBe(false);

    button().click();
    expect(importTournament).toHaveBeenCalledTimes(2);
  });

  it('import_Sending_DisablesButtonAndIgnoresSecondClick', async () => {
    await chooseValid();

    button().click();
    button().click();
    await render();

    expect(importTournament).toHaveBeenCalledTimes(1);
    expect(button().disabled).toBe(true);
    expect(text()).toMatch(/importando/i);
  });

  it('import_Success_ShowsConfirmationAndKeepsButtonDisabled', async () => {
    await chooseValid();
    button().click();

    responses[0].next(created);
    responses[0].complete();
    await render();

    const status = element().querySelector('[role="status"]');
    expect(status?.textContent).toContain('Copa Ficticia 2026');
    expect(status?.textContent).toMatch(/importad/i);
    expect(button().disabled).toBe(true);

    button().click();
    expect(importTournament).toHaveBeenCalledTimes(1);
  });

  it('import_Success_ShowsLinkToAdmin', async () => {
    await chooseValid();
    button().click();

    responses[0].next(created);
    await render();

    expect(element().querySelector('a[href="/admin"]')).not.toBeNull();
  });

  it('chooseFile_AnotherAfterSuccess_ReenablesButtonAndHidesConfirmation', async () => {
    await chooseValid();
    button().click();
    responses[0].next(created);
    await render();

    await chooseFile(JSON.stringify({ ...validFile, name: 'Otra copa' }));

    expect(element().querySelector('[role="status"]')).toBeNull();
    expect(text()).toContain('Otra copa');
    expect(button().disabled).toBe(false);
  });

  it('chooseFile_AfterError_ClearsPreviousErrors', async () => {
    await chooseValid();
    button().click();
    await failWith(new HttpErrorResponse({ status: 0 }));

    await chooseValid();

    expect(element().querySelector('[role="alert"]')).toBeNull();
  });
});
