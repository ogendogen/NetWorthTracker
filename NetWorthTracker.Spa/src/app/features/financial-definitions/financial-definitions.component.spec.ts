import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { InteractivityChecker } from '@angular/cdk/a11y';
import { TestbedHarnessEnvironment } from '@angular/cdk/testing/testbed';
import { Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatButtonHarness } from '@angular/material/button/testing';
import { MATERIAL_ANIMATIONS } from '@angular/material/core';
import { MatDialogHarness } from '@angular/material/dialog/testing';
import { MatFormFieldHarness } from '@angular/material/form-field/testing';
import { MatInputHarness } from '@angular/material/input/testing';
import { provideTranslateService, TranslateService } from '@ngx-translate/core';
import { firstValueFrom } from 'rxjs';
import translations from '../../../../public/i18n/en.json';
import { API_BASE_URL } from '../../app.config';
import {
  FinancialDefinition,
  FinancialDefinitionKind,
} from '../../core/data/financial-definition.models';
import { AssetsPageComponent } from '../assets/assets.page';
import { LiabilitiesPageComponent } from '../liabilities/liabilities.page';

describe('Financial definition pages', () => {
  const baseUrl = 'https://api.example.test';
  const url = `${baseUrl}/financial-definitions`;
  const gold: FinancialDefinition = {
    id: 1,
    kind: 'asset',
    isArchived: false,
    name: 'Gold',
    notes: null,
  };
  let http: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideTranslateService({ lang: 'en' }),
        { provide: API_BASE_URL, useValue: baseUrl },
        { provide: MATERIAL_ANIMATIONS, useValue: { animationsDisabled: true } },
      ],
    }).compileComponents();

    // jsdom supports DOM focus but has no layout for the CDK's visibility check.
    vi.spyOn(TestBed.inject(InteractivityChecker), 'isVisible').mockReturnValue(true);
    http = TestBed.inject(HttpTestingController);
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', translations);
    await firstValueFrom(translate.use('en'));
  });

  afterEach(() => http.verify());

  function render(
    page: Type<unknown>,
    kind: FinancialDefinitionKind,
    definitions: readonly FinancialDefinition[],
  ) {
    const fixture = TestBed.createComponent(page);
    fixture.detectChanges();
    http
      .expectOne({ method: 'GET', url: `${url}?kind=${kind}&includeArchived=true` })
      .flush(definitions);
    fixture.detectChanges();

    return {
      page: TestbedHarnessEnvironment.loader(fixture),
      overlays: TestbedHarnessEnvironment.documentRootLoader(fixture),
    };
  }

  it.each([
    ['asset', AssetsPageComponent, 'Add asset'],
    ['liability', LiabilitiesPageComponent, 'Add liability'],
  ] as const)('loads and creates definitions of kind %s', async (kind, component, addText) => {
    const { page, overlays } = render(component, kind, []);
    await (await page.getHarness(MatButtonHarness.with({ text: addText }))).click();
    const dialog = await overlays.getHarness(MatDialogHarness);
    const name = await dialog.getHarness(
      MatInputHarness.with({ selector: '[formControlName="name"]' }),
    );
    const save = await dialog.getHarness(MatButtonHarness.with({ text: 'Save' }));

    await name.setValue('   ');
    await save.click();
    http.expectNone({ method: 'POST', url });
    const nameField = await dialog.getHarness(
      MatFormFieldHarness.with({ floatingLabelText: 'Name' }),
    );
    expect(await nameField.getTextErrors()).toContain('Enter a name.');

    await name.setValue(' Example ');
    await save.click();
    const create = http.expectOne({ method: 'POST', url });
    expect(create.request.body).toEqual({ kind, name: 'Example', notes: null });
    create.flush(
      { id: 3, kind, name: 'Example', notes: null },
      {
        status: 201,
        statusText: 'Created',
      },
    );

    await expect
      .poll(() =>
        page.hasHarness(MatButtonHarness.with({ selector: '[aria-label="Edit Example"]' })),
      )
      .toBe(true);
  });

  it('keeps failed edits and restores focus after reordering a renamed definition', async () => {
    const { page, overlays } = render(AssetsPageComponent, 'asset', [
      gold,
      { ...gold, id: 2, name: 'Cash' },
    ]);
    const editButton = await page.getHarness(
      MatButtonHarness.with({ selector: '[aria-label="Edit Gold"]' }),
    );
    await editButton.focus();
    await editButton.click();
    const dialog = await overlays.getHarness(MatDialogHarness);
    const name = await dialog.getHarness(
      MatInputHarness.with({ selector: '[formControlName="name"]' }),
    );
    const notes = await dialog.getHarness(
      MatInputHarness.with({ selector: '[formControlName="notes"]' }),
    );
    const save = await dialog.getHarness(MatButtonHarness.with({ text: 'Save' }));
    expect(await name.getValue()).toBe('Gold');

    await name.setValue('Cash');
    await notes.setValue('Keep these notes');
    await save.click();
    const updateUrl = `${url}/${gold.id}`;
    const duplicate = http.expectOne({ method: 'PUT', url: updateUrl });
    expect(duplicate.request.body).toEqual({ name: 'Cash', notes: 'Keep these notes' });
    duplicate.flush(
      {
        code: 'duplicate_name',
        errors: { name: ['A definition with that name already exists in this list.'] },
      },
      { status: 400, statusText: 'Bad Request' },
    );

    const nameField = await dialog.getHarness(
      MatFormFieldHarness.with({ floatingLabelText: 'Name' }),
    );
    expect(await nameField.getTextErrors()).toContain('That name is already in this list.');
    expect(await name.isFocused()).toBe(true);

    await name.setValue('Bonds');
    await save.click();
    http.expectOne({ method: 'PUT', url: updateUrl }).flush(
      {},
      {
        status: 500,
        statusText: 'Internal Server Error',
      },
    );
    expect(await dialog.getContentText()).toContain('We could not save the definition.');
    expect(await notes.getValue()).toBe('Keep these notes');

    await save.click();
    http.expectOne({ method: 'PUT', url: updateUrl }).flush({
      ...gold,
      name: 'Bonds',
      notes: 'Keep these notes',
    });
    await expect
      .poll(() => page.hasHarness(MatButtonHarness.with({ selector: '[aria-label="Edit Bonds"]' })))
      .toBe(true);
    expect(await editButton.isFocused()).toBe(true);
  });

  it('archives and restores a definition only after confirmation in the app', async () => {
    const { page, overlays } = render(AssetsPageComponent, 'asset', [gold]);
    await (await page.getHarness(MatButtonHarness.with({ text: 'Archive' }))).click();
    const archive = await overlays.getHarness(MatDialogHarness);
    expect(await archive.getContentText()).toContain('Gold');
    http.expectNone(`${url}/${gold.id}/archive`);
    await (await archive.getHarness(MatButtonHarness.with({ text: 'Archive' }))).click();
    http.expectOne({ method: 'POST', url: `${url}/${gold.id}/archive` }).flush(null);
    expect(await page.hasHarness(MatButtonHarness.with({ text: 'Edit' }))).toBe(false);

    document.querySelector<HTMLInputElement>('input[type="checkbox"]')!.click();
    const restore = await page.getHarness(MatButtonHarness.with({ text: 'Restore' }));
    await restore.focus();
    await restore.click();
    const dialog = await overlays.getHarness(MatDialogHarness);
    expect(await dialog.getTitleText()).toBe('Restore definition?');
    expect(await dialog.getContentText()).toContain('Gold');
    const cancel = await dialog.getHarness(MatButtonHarness.with({ text: 'Cancel' }));
    expect(await cancel.isFocused()).toBe(true);
    await cancel.click();
    http.expectNone(`${url}/${gold.id}/restore`);
    expect(await restore.isFocused()).toBe(true);

    await restore.click();
    const confirmation = await overlays.getHarness(MatDialogHarness);
    await (await confirmation.getHarness(MatButtonHarness.with({ text: 'Restore' }))).click();
    http.expectOne({ method: 'POST', url: `${url}/${gold.id}/restore` }).flush(null);
    expect(await page.hasHarness(MatButtonHarness.with({ text: 'Archive' }))).toBe(true);
  });

  it('deletes only after confirmation and focuses Add after the triggering row is removed', async () => {
    const { page, overlays } = render(AssetsPageComponent, 'asset', [gold]);
    const removeButton = await page.getHarness(
      MatButtonHarness.with({ selector: '[aria-label="Delete permanently: Gold"]' }),
    );
    const deleteRequest = { method: 'DELETE', url: `${url}/${gold.id}?confirmation=current` };
    const preview = () =>
      http.expectOne(`${url}/${gold.id}/deletion-impact`).flush({
        name: 'Gold account',
        affectedEntries: 24,
        emptyEntries: 2,
        confirmation: 'current',
      });

    await removeButton.focus();
    await removeButton.click();
    preview();
    const dialog = await overlays.getHarness(MatDialogHarness);
    const cancel = await dialog.getHarness(MatButtonHarness.with({ text: 'Cancel' }));
    expect(await dialog.getRole()).toBe('alertdialog');
    expect(await dialog.getContentText()).toContain('Gold account');
    expect(await dialog.getContentText()).toContain('recalculate: 24');
    expect(await dialog.getContentText()).toContain('“No data”: 2');
    expect(await cancel.isFocused()).toBe(true);
    await cancel.click();
    http.expectNone(deleteRequest);
    expect(await removeButton.isFocused()).toBe(true);

    await removeButton.click();
    preview();
    const confirmation = await overlays.getHarness(MatDialogHarness);
    await (
      await confirmation.getHarness(MatButtonHarness.with({ text: 'Delete permanently' }))
    ).click();
    http.expectOne(deleteRequest).flush(null, { status: 204, statusText: 'No Content' });

    const addButton = await page.getHarness(MatButtonHarness.with({ text: 'Add asset' }));
    expect(await addButton.isFocused()).toBe(true);
    expect(
      await page.hasHarness(
        MatButtonHarness.with({ selector: '[aria-label="Delete permanently: Gold"]' }),
      ),
    ).toBe(false);
  });
});
