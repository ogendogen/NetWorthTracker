import { ChangeDetectionStrategy, Component } from '@angular/core';
import { FinancialDefinitionsComponent } from '../financial-definitions/financial-definitions.component';

@Component({
  selector: 'app-liabilities-page',
  imports: [FinancialDefinitionsComponent],
  template: `<app-financial-definitions kind="liability" />`,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LiabilitiesPageComponent {}
