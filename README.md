# CSV Import Orchestrator

A lightweight Postman-style tool that lets you upload:

1. **Data sheet** – CSV rows containing attributes for multiple downstream entities.
2. **Mapping sheet** – CSV that maps each column header to the UUID/field identifier required by the receiving API, the execution order, and the exact endpoint to call.

The Vue 3 UI coordinates the uploads, displays summary metrics, and surfaces detailed pass/fail diagnostics. The C# backend parses the CSVs, builds ordered payloads, and executes chained REST POST calls where every entity depends on the identifier returned by the previous entity.

## Architecture

| Layer | Stack | Description |
| --- | --- | --- |
| Frontend | Vue 3 + Vite + TypeScript | File uploads, previews, run orchestration, and visualization of row/entity level outcomes. |
| Backend | ASP.NET Core 8 Web API | Validates CSVs, builds per-entity payloads, executes sequential POSTs against the remote service, and captures telemetry for the UI. |

## Mapping Sheet Layout

```
Sequence,Entity,Header,FieldUuid,Endpoint
1,Company,Company Name,uuid-company-name,http://localhost:7070/api/accounts
1,Company,Company Email,uuid-company-email,http://localhost:7070/api/accounts
2,Contact,Contact Name,uuid-contact-name,http://localhost:7070/api/contacts
2,Contact,Contact Email,uuid-contact-email,http://localhost:7070/api/contacts
```

- **Sequence** – Order in which entity POSTs run. All rows with the same number are sent together before the service moves to the next entity.
- **Entity** – Friendly label shown in the UI.
- **Header** – Column name in the data sheet.
- **FieldUuid** – UUID/key expected by the target API.
- **Endpoint** – Absolute URL or relative path (combined with `RemoteApi:BaseUrl`) that determines where the POST request for that entity is sent.

Each successful entity call reads the identifier returned by the remote service (searching for `id`, `Id`, `entityId`, etc.). That ID is injected into the next entity payload as `__parentId`, so dependent POSTs can reuse the newly created identifier.

👉 See `samples/sample-data.csv` and `samples/sample-mapping.csv` for a ready-to-run example pair.

## Running Locally

### 1. Mock remote API (optional but handy for local testing)

The repository includes a lightweight service that echoes payloads and returns fresh IDs so you can validate the full orchestration loop without touching a real backend.

```bash
dotnet run --project mock-api/mock-api.csproj --urls http://localhost:7070
```

### 2. Backend (ASP.NET Core)

```bash
dotnet restore backend/backend.csproj
dotnet run --project backend/backend.csproj --urls http://localhost:5055
```

The API exposes:

- `POST /api/import/run` – `multipart/form-data` with `dataFile` and `mappingFile`.
- `GET /api/import/runs?take=5` – Recent executions kept in-memory for quick review.

Configure the outbound REST destination in `backend/appsettings.Development.json` (or via environment variables):

```jsonc
"RemoteApi": {
  "BaseUrl": "http://localhost:7070",
  "DefaultHeaders": {
    "Authorization": "Bearer <token-if-needed>"
  }
}
```

- `BaseUrl` is optional; relative `Endpoint` values from the mapping sheet are combined with it when present.
- `DefaultHeaders` apply to every outbound POST (keep auth, tenant, etc. out of the CSV).

### 3. Frontend (Vue 3)

```bash
cd frontend
npm install
npm run dev -- --host
```

By default the UI targets `http://localhost:5055`. Override via `VITE_API_BASE_URL` if you host the API elsewhere.

## Typical Flow

1. Upload your CSV data sheet.
2. Upload the mapping sheet describing entity order + UUID bindings.
3. Click **Execute POST pipeline** to push each row’s entity chain to the configured REST service.
4. Inspect real-time row diagnostics:
   - Input payload preview
   - Entity-by-entity POST results
   - Generated IDs and chained dependencies
   - Failure reasons (missing headers, validation errors, etc.)
5. Review the **Recent runs** panel to confirm aggregate success/failure trends.

## Extensibility

- Swap `ImportRunStore` with a persistence layer (SQL, Redis, queue) to keep a durable audit trail.
- Extend the mapping schema (default values, per-field transforms, per-entity headers) to match downstream contracts.
- Replace the simple dictionary payload with typed DTOs or templating if your target API expects nested structures.

The project is structured for clear separation of concerns so backend changes do not leak into the UI, and vice versa. PRs welcome!💡