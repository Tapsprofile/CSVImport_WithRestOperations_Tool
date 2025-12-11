using Backend.Models;
using Backend.Services.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Backend.Controllers;

[ApiController]
[Route("api/import")]
public sealed class ImportController : ControllerBase
{
    private readonly ICsvImportService _csvImportService;
    private readonly IImportRunStore _runStore;

    public ImportController(ICsvImportService csvImportService, IImportRunStore runStore)
    {
        _csvImportService = csvImportService;
        _runStore = runStore;
    }

    [HttpPost("run")]
    [ProducesResponseType(typeof(ImportSummary), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Run([FromForm] ImportRunRequest request, CancellationToken cancellationToken)
    {
        if (request.DataFile is null || request.MappingFile is null)
        {
            return BadRequest("Both dataFile and mappingFile form-data fields are mandatory.");
        }

        var summary = await _csvImportService.ProcessAsync(request.DataFile, request.MappingFile, cancellationToken);
        return Ok(summary);
    }

    [HttpGet("runs")]
    [ProducesResponseType(typeof(IEnumerable<ImportSummary>), StatusCodes.Status200OK)]
    public IActionResult GetRecent([FromQuery] int take = 5)
    {
        var runs = _runStore.GetRecent(take);
        return Ok(runs);
    }
}

public sealed class ImportRunRequest
{
    [FromForm(Name = "dataFile")]
    public IFormFile? DataFile { get; init; }

    [FromForm(Name = "mappingFile")]
    public IFormFile? MappingFile { get; init; }
}
