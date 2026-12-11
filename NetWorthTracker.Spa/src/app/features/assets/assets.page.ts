import { ChangeDetectionStrategy, Component } from '@angular/core';
import { FinancialDefinitionsComponent } from '../financial-definitions/financial-definitions.component';

@Component({
  selector: 'app-assets-page',
  imports: [FinancialDefinitionsComponent],
  template: `<app-financial-definitions kind="asset" />`,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AssetsPageComponent {}
