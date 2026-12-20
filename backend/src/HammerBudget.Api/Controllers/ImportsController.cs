using HammerBudget.Application.Auth;
using HammerBudget.Application.Ingestion;
using HammerBudget.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HammerBudget.Api.Controllers;

[ApiController]
[Route("api/v1/imports")]
[Authorize]
public class ImportsController : ControllerBase
{
    private readonly IIngestionPipeline _pipeline;
    private readonly IExcelTemplateService _templateService;

    public ImportsController(IIngestionPipeline pipeline, IExcelTemplateService templateService)
    {
        _pipeline = pipeline;
        _templateService = templateService;
    }

    [HttpGet("templates/{datasetName}")]
    public IActionResult DownloadTemplate(string datasetName)
    {
        if (!DatasetNames.All.Contains(datasetName))
        {
            return NotFound(new ProblemDetails { Title = $"Unknown dataset '{datasetName}'." });
        }

        byte[] bytes = _templateService.GenerateTemplateXlsx(datasetName);
        return File(
            bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"hammer-template-{datasetName.ToLowerInvariant()}-v1.xlsx");
    }

    [HttpPost("dry-run")]
    [RequestSizeLimit(15 * 1024 * 1024)]
    public async Task<IActionResult> DryRunFile(
        [FromForm] string countryCode,
        [FromForm] int fiscalYear,
        [FromForm] string datasetName,
        [FromForm] IngestionMode mode,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new ProblemDetails { Title = "File is required." });
        }

        IReadOnlyList<Dictionary<string, string?>> rows;
        string hash;
        try
        {
            using Stream stream = file.OpenReadStream();
            (rows, hash) = _templateService.ParseFile(stream, file.FileName, file.Length);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new ProblemDetails { Title = "Invalid import file.", Detail = ex.Message });
        }

        var result = await _pipeline.DryRunAsync(new IngestionDryRunRequest(
            countryCode,
            fiscalYear,
            datasetName,
            DataSourceChannel.EXCEL,
            mode,
            rows,
            SourceRef: file.FileName,
            FileName: file.FileName,
            FileHashSha256: hash), cancellationToken);

        return ToActionResult(result);
    }

    [HttpPost("manual-batch")]
    public async Task<IActionResult> DryRunManualBatch(
        [FromBody] IngestionDryRunRequest request,
        CancellationToken cancellationToken)
    {
        var enforced = request with { Channel = DataSourceChannel.MANUAL };
        return ToActionResult(await _pipeline.DryRunAsync(enforced, cancellationToken));
    }

    [HttpPost("{batchId:guid}/commit")]
    public async Task<IActionResult> Commit(
        Guid batchId,
        [FromBody] IngestionCommitRequest request,
        CancellationToken cancellationToken)
    {
        return ToActionResult(await _pipeline.CommitAsync(batchId, request, cancellationToken));
    }

    [HttpPost("{batchId:guid}/rollback")]
    public async Task<IActionResult> Rollback(Guid batchId, CancellationToken cancellationToken)
    {
        var res = await _pipeline.RollbackAsync(batchId, cancellationToken);
        return res.Succeeded ? NoContent() : Problem(res.ErrorMessage, statusCode: res.StatusCode);
    }

    [HttpGet("batches")]
    public async Task<IActionResult> GetBatches(
        [FromQuery] string? countryCode,
        [FromQuery] int? fiscalYear,
        CancellationToken cancellationToken)
    {
        return ToActionResult(await _pipeline.GetBatchesAsync(countryCode, fiscalYear, cancellationToken));
    }

    private IActionResult ToActionResult<T>(AuthResult<T> result) =>
        result.Succeeded ? Ok(result.Data) : Problem(result.ErrorMessage, statusCode: result.StatusCode);
}
