export type FinancialDefinitionKind = 'asset' | 'liability';

export interface FinancialDefinitionDetails {
  readonly name: string;
  readonly notes: string | null;
}

export interface FinancialDefinition extends FinancialDefinitionDetails {
  readonly id: number;
  readonly kind: FinancialDefinitionKind;
  readonly isArchived: boolean;
}

export interface DeletionImpact {
  readonly name: string;
  readonly affectedEntries: number;
  readonly emptyEntries: number;
  readonly confirmation: string;
}

// Mirrors FinancialDefinition.NameMaxLength and NotesMaxLength, which the API publishes as maxLength in OpenAPI.
export const FINANCIAL_DEFINITION_LIMITS = {
  nameMaxLength: 100,
  notesMaxLength: 500,
} as const;

export const DUPLICATE_NAME_ERROR_CODE = 'duplicate_name';
