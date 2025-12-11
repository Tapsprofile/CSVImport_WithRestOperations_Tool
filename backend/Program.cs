using Backend.Options;
using Backend.Services;
using Backend.Services.Interfaces;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var allowedOrigins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>() ?? new[]
{
    "http://localhost:5173"
};

builder.Services.AddCors(options =>
{
    options.AddPolicy("SpaClient", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

builder.Services.Configure<RemoteApiOptions>(builder.Configuration.GetSection(RemoteApiOptions.SectionName));

builder.Services.AddHttpClient("RemoteApi", (sp, client) =>
{
    var options = sp.GetRequiredService<IOptions<RemoteApiOptions>>().Value;

    if (!string.IsNullOrWhiteSpace(options.BaseUrl))
    {
        client.BaseAddress = new Uri(options.BaseUrl);
    }

    foreach (var header in options.DefaultHeaders)
    {
        client.DefaultRequestHeaders.TryAddWithoutValidation(header.Key, header.Value);
    }
});

builder.Services.AddScoped<ICsvImportService, CsvImportService>();
builder.Services.AddSingleton<IImportRunStore, ImportRunStore>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseCors("SpaClient");
app.UseAuthorization();

app.MapControllers();

app.Run();
