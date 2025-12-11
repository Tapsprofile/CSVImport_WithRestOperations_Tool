import type { ImportSummary } from '@/types/import';

const DEFAULT_BASE_URL = 'http://localhost:5055';
const API_BASE_URL = (import.meta.env.VITE_API_BASE_URL as string | undefined) ?? DEFAULT_BASE_URL;

export async function runImport(dataFile: File, mappingFile: File): Promise<ImportSummary> {
  const formData = new FormData();
  formData.append('dataFile', dataFile);
  formData.append('mappingFile', mappingFile);

  const response = await fetch(`${API_BASE_URL}/api/import/run`, {
    method: 'POST',
    body: formData,
  });

  if (!response.ok) {
    const message = await response.text();
    throw new Error(message || 'Import failed');
  }

  return (await response.json()) as ImportSummary;
}

export async function fetchRecentRuns(take = 5): Promise<ImportSummary[]> {
  const url = new URL(`${API_BASE_URL}/api/import/runs`);
  url.searchParams.set('take', String(take));

  const response = await fetch(url);

  if (!response.ok) {
    const message = await response.text();
    throw new Error(message || 'Unable to load run history');
  }

  return (await response.json()) as ImportSummary[];
}
