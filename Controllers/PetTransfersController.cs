using aRevolucaoDosPet.DTOs;
using aRevolucaoDosPet.Extensions;
using aRevolucaoDosPet.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace aRevolucaoDosPet.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class PetTransfersController : ControllerBase
{
    private readonly IPetTransferService _service;

    public PetTransfersController(IPetTransferService service) => _service = service;

    [HttpPost]
    [ProducesResponseType<PetTransferResponseDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Create([FromBody] CreatePetTransferRequest request, CancellationToken cancellationToken) =>
        ExecuteAsync(async () =>
            StatusCode(StatusCodes.Status201Created, await _service.CreateAsync(request, User.GetUserId(), cancellationToken)));

    [HttpGet]
    [ProducesResponseType<PagedResult<PetTransferResponseDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public Task<IActionResult> Search([FromQuery] PetTransferSearchFilter filter, CancellationToken cancellationToken) =>
        ExecuteAsync(async () => Ok(await _service.SearchAsync(filter, User.GetUserId(), cancellationToken)));

    [HttpGet("pet/{petId}")]
    [ProducesResponseType<IReadOnlyList<PetTransferResponseDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> GetPetHistory(string petId, CancellationToken cancellationToken) =>
        ExecuteAsync(async () => Ok(await _service.GetPetHistoryAsync(petId, User.GetUserId(), cancellationToken)));

    [HttpPost("{id}/accept")]
    [ProducesResponseType<PetTransferResponseDto>(StatusCodes.Status200OK)]
    public Task<IActionResult> Accept(string id, CancellationToken cancellationToken) =>
        ExecuteAsync(async () => OkOrNotFound(await _service.AcceptAsync(id, User.GetUserId(), cancellationToken)));

    [HttpPost("{id}/decline")]
    [ProducesResponseType<PetTransferResponseDto>(StatusCodes.Status200OK)]
    public Task<IActionResult> Decline(string id, CancellationToken cancellationToken) =>
        ExecuteAsync(async () => OkOrNotFound(await _service.DeclineAsync(id, User.GetUserId(), cancellationToken)));

    [HttpPost("{id}/cancel")]
    [ProducesResponseType<PetTransferResponseDto>(StatusCodes.Status200OK)]
    public Task<IActionResult> Cancel(string id, CancellationToken cancellationToken) =>
        ExecuteAsync(async () => OkOrNotFound(await _service.CancelAsync(id, User.GetUserId(), cancellationToken)));

    private IActionResult OkOrNotFound(PetTransferResponseDto? transfer) =>
        transfer is null ? NotFound() : Ok(transfer);

    // Traduz as exceções de regra de negócio em respostas HTTP.
    private static async Task<IActionResult> ExecuteAsync(Func<Task<IActionResult>> action)
    {
        try
        {
            return await action();
        }
        catch (ArgumentException exception)
        {
            return new BadRequestObjectResult(new { message = exception.Message });
        }
        catch (PetTransferPermissionException)
        {
            return new ForbidResult();
        }
        catch (PetNotFoundException)
        {
            return new NotFoundObjectResult(new { message = "Pet não encontrado." });
        }
        catch (PetTransferTargetNotFoundException)
        {
            return new NotFoundObjectResult(new { message = "O usuário de destino não existe ou está inativo." });
        }
        catch (PetTransferPendingExistsException)
        {
            return new ConflictObjectResult(new { message = "Já existe uma transferência pendente para este pet." });
        }
        catch (PetTransferNotPendingException)
        {
            return new ConflictObjectResult(new { message = "Esta transferência não está mais pendente ou o pet mudou de tutor." });
        }
    }
}
