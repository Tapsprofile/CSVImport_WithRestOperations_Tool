export interface EntityOperationResult {
  sequence: number;
  entityName: string;
  endpoint: string;
  success: boolean;
  message: string;
  generatedEntityId?: string;
  parentEntityId?: string;
  statusCode: number;
  responseSnippet: string;
  payload: Record<string, string>;
}

export interface RowProcessResult {
  rowNumber: number;
  inputValues: Record<string, string>;
  failureReasons: string[];
  entityResults: EntityOperationResult[];
  isSuccess: boolean;
}

export interface ImportSummary {
  runId: string;
  startedAt: string;
  completedAt: string;
  totalRecords: number;
  successCount: number;
  failureCount: number;
  rows: RowProcessResult[];
}
