using aRevolucaoDosPet.DTOs;
using aRevolucaoDosPet.Extensions;
using aRevolucaoDosPet.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace aRevolucaoDosPet.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class ReportsController : ControllerBase
{
    private readonly IReportService _service;

    public ReportsController(IReportService service) => _service = service;

    [HttpPost]
    [ProducesResponseType<ReportResponseDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create([FromBody] CreateReportRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var created = await _service.CreateAsync(request, User.GetUserId(), cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        }
        catch (ArgumentException exception) { return BadRequest(new { message = exception.Message }); }
        catch (ReportTargetNotFoundException) { return NotFound(new { message = "O conteúdo denunciado não foi encontrado." }); }
        catch (ReportOwnTargetException) { return BadRequest(new { message = "Você não pode denunciar o seu próprio conteúdo." }); }
        catch (ReportDuplicateException) { return Conflict(new { message = "Você já possui uma denúncia em aberto para este conteúdo." }); }
    }

    [HttpGet]
    [ProducesResponseType<PagedResult<ReportResponseDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Search([FromQuery] ReportSearchFilter filter, CancellationToken cancellationToken)
    {
        if (!User.IsAdministrator()) return Forbid();
        return Ok(await _service.SearchAsync(filter, null, cancellationToken));
    }

    [HttpGet("mine")]
    [ProducesResponseType<PagedResult<ReportResponseDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Mine([FromQuery] ReportSearchFilter filter, CancellationToken cancellationToken) =>
        Ok(await _service.SearchAsync(filter, User.GetUserId(), cancellationToken));

    [HttpGet("{id}")]
    [ProducesResponseType<ReportResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(string id, CancellationToken cancellationToken)
    {
        if (!User.IsAdministrator()) return Forbid();
        var report = await _service.GetByIdAsync(id, cancellationToken);
        return report is null ? NotFound() : Ok(report);
    }

    [HttpPut("{id}")]
    [ProducesResponseType<ReportResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Resolve(string id, [FromBody] ResolveReportRequest request, CancellationToken cancellationToken)
    {
        if (!User.IsAdministrator()) return Forbid();
        try
        {
            var report = await _service.ResolveAsync(id, request, User.GetUserId(), cancellationToken);
            return report is null ? NotFound() : Ok(report);
        }
        catch (ArgumentException exception) { return BadRequest(new { message = exception.Message }); }
        catch (ReportAlreadyResolvedException) { return Conflict(new { message = "Esta denúncia já foi analisada." }); }
    }

    [HttpPost("unhide")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Unhide([FromBody] UnhideContentRequest request, CancellationToken cancellationToken)
    {
        if (!User.IsAdministrator()) return Forbid();
        try { return await _service.UnhideAsync(request, cancellationToken) ? NoContent() : NotFound(); }
        catch (ArgumentException exception) { return BadRequest(new { message = exception.Message }); }
    }
}
