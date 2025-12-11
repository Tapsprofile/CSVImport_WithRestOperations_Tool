# CSV Import Orchestrator

A lightweight Postman-style tool that lets you upload:

1. **Data sheet** – CSV rows containing attributes for multiple downstream entities.
2. **Mapping sheet** – CSV that maps each column header to the UUID/field identifier required by the receiving API plus the execution order.

The Vue 3 UI coordinates the uploads, displays summary metrics, and surfaces detailed pass/fail diagnostics. The C# backend parses the CSVs, builds ordered payloads, and simulates chained POST calls where every entity depends on the identifier returned by the previous entity.

## Architecture

| Layer | Stack | Description |
| --- | --- | --- |
| Frontend | Vue 3 + Vite + TypeScript | File uploads, previews, run orchestration, and visualization of row/entity level outcomes. |
| Backend | ASP.NET Core 8 Web API | Validates CSVs, builds per-entity payloads, simulates sequential POSTs, and captures telemetry for the UI. |

## Mapping Sheet Layout

```
Sequence,Entity,Header,FieldUuid
1,Company,Company Name,uuid-company-name
1,Company,Company Email,uuid-company-email
2,Contact,Contact Name,uuid-contact-name
2,Contact,Contact Email,uuid-contact-email
```

- **Sequence** – Order in which entity POSTs run. All rows with the same number are sent together before the service moves to the next entity.
- **Entity** – Friendly label shown in the UI.
- **Header** – Column name in the data sheet.
- **FieldUuid** – UUID/key expected by the target API.

Each successful entity call generates a synthetic GUID. That ID is injected into the next entity payload as `__parentId`, so dependent POSTs can reuse the newly created identifier.

## Running Locally

### 1. Backend (ASP.NET Core)

```bash
dotnet restore backend/backend.csproj
dotnet run --project backend/backend.csproj --urls http://localhost:5055
```

The API exposes:

- `POST /api/import/run` – `multipart/form-data` with `dataFile` and `mappingFile`.
- `GET /api/import/runs?take=5` – Recent executions kept in-memory for quick review.

### 2. Frontend (Vue 3)

```bash
cd frontend
npm install
npm run dev -- --host
```

By default the UI targets `http://localhost:5055`. Override via `VITE_API_BASE_URL` if you host the API elsewhere.

## Typical Flow

1. Upload your CSV data sheet.
2. Upload the mapping sheet describing entity order + UUID bindings.
3. Click **Execute POST pipeline** to kick off the sequential operations.
4. Inspect real-time row diagnostics:
   - Input payload preview
   - Entity-by-entity POST results
   - Generated IDs and chained dependencies
   - Failure reasons (missing headers, validation errors, etc.)
5. Review the **Recent runs** panel to confirm aggregate success/failure trends.

## Extensibility

- Replace the simulated POST logic in `CsvImportService.ProcessRow` with a real HTTP client call to your downstream system.
- Swap `ImportRunStore` with a persistence layer (SQL, Redis, queue) to keep a durable audit trail.
- Extend the mapping schema (e.g., add default values or transformation rules) as your target API evolves.

The project is structured for clear separation of concerns so backend changes do not leak into the UI, and vice versa. PRs welcome!💡