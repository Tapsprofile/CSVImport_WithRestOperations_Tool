using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.MapGet("/", () => Results.Redirect("/api/ping"));

app.MapGet("/api/ping", () =>
{
    var payload = new
    {
        status = "ok",
        service = "mock-api",
        at = DateTimeOffset.UtcNow
    };
    return Results.Ok(payload);
});

app.MapPost("/api/accounts", HandleResource("accounts"));
app.MapPost("/api/contacts", HandleResource("contacts"));
app.MapPost("/api/subscriptions", HandleResource("subscriptions"));

app.Run();

static Delegate HandleResource(string resourceName) =>
    async (HttpRequest request) =>
    {
        Dictionary<string, JsonElement>? payload;

        try
        {
            payload = await JsonSerializer.DeserializeAsync<Dictionary<string, JsonElement>>(request.Body) ?? new();
        }
        catch (JsonException ex)
        {
            return Results.BadRequest(new { error = $"Invalid JSON body: {ex.Message}" });
        }

        payload ??= new Dictionary<string, JsonElement>();

        payload.TryGetValue("__parentId", out var parentElement);
        var parentId = parentElement.ValueKind == JsonValueKind.String ? parentElement.GetString() : null;

        var response = new
        {
            id = Guid.NewGuid().ToString(),
            parentId,
            resource = resourceName,
            receivedAt = DateTimeOffset.UtcNow,
            echo = payload
        };

        return Results.Json(response, statusCode: StatusCodes.Status201Created);
    };
