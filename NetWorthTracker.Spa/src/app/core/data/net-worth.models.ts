import { FinancialDefinitionKind } from './financial-definition.models';

export interface EntryBalance {
  readonly definitionId: number;
  readonly amount: string;
}

export interface RecordedBalance extends EntryBalance {
  readonly name: string;
  readonly kind: FinancialDefinitionKind;
}

export interface EntryRequest {
  readonly entryDate: string;
  readonly version?: string;
  readonly values: readonly EntryBalance[];
}

interface EntryHeader {
  readonly id: number;
  readonly entryDate: string;
  readonly updatedAt: string;
  readonly version: string;
}

export interface Entry extends EntryHeader {
  readonly values: readonly RecordedBalance[];
}

export interface NetWorthSummary extends EntryHeader {
  readonly netWorth: string | null;
  readonly assets: string | null;
  readonly liabilities: string | null;
  readonly amount: string | null;
}

export interface EntryPage {
  readonly entries: readonly NetWorthSummary[];
  readonly hasMore: boolean;
}
