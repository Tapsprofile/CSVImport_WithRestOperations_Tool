using Backend.Models;
using Microsoft.AspNetCore.Http;

namespace Backend.Services.Interfaces;

public interface ICsvImportService
{
    Task<ImportSummary> ProcessAsync(IFormFile dataFile, IFormFile mappingFile, CancellationToken cancellationToken);
}
