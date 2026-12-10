export type FinancialDefinitionKind = 'asset' | 'liability';

export interface FinancialDefinitionDetails {
  readonly name: string;
  readonly notes: string | null;
}

export interface FinancialDefinition extends FinancialDefinitionDetails {
  readonly id: number;
  readonly kind: FinancialDefinitionKind;
}
