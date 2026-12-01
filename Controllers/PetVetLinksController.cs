using aRevolucaoDosPet.DTOs;
using aRevolucaoDosPet.Extensions;
using aRevolucaoDosPet.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace aRevolucaoDosPet.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class PetVetLinksController : ControllerBase
{
    private readonly IPetVetLinkService _linkService;

    public PetVetLinksController(IPetVetLinkService linkService)
    {
        _linkService = linkService;
    }

    [HttpGet]
    [ProducesResponseType<PagedResult<PetVetLinkResponseDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> Search([FromQuery] PetVetLinkSearchFilter filter, CancellationToken cancellationToken) =>
        Execute(() => _linkService.SearchAsync(filter, User.GetUserId(), User.IsAdministrator(), User.IsVeterinarian(), cancellationToken));

    [HttpPost]
    [ProducesResponseType<PetVetLinkResponseDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Create([FromBody] CreatePetVetLinkRequest request, CancellationToken cancellationToken) =>
        Execute(() => _linkService.CreateAsync(request, User.GetUserId(), User.IsVeterinarian(), cancellationToken), created: true);

    [HttpPost("{id}/approve")]
    [ProducesResponseType<PetVetLinkResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Approve(string id, [FromBody] ApprovePetVetLinkRequest? request, CancellationToken cancellationToken) =>
        Execute(() => _linkService.ApproveAsync(id, request ?? new ApprovePetVetLinkRequest(), User.GetUserId(), cancellationToken));

    [HttpPost("{id}/decline")]
    [ProducesResponseType<PetVetLinkResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Decline(string id, CancellationToken cancellationToken) =>
        Execute(() => _linkService.DeclineAsync(id, User.GetUserId(), cancellationToken));

    [HttpPut("{id}/permissions")]
    [ProducesResponseType<PetVetLinkResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> UpdatePermissions(string id, [FromBody] UpdatePetVetLinkPermissionsRequest request, CancellationToken cancellationToken) =>
        Execute(() => _linkService.UpdatePermissionsAsync(id, request, User.GetUserId(), cancellationToken));

    [HttpPost("{id}/revoke")]
    [ProducesResponseType<PetVetLinkResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Revoke(string id, CancellationToken cancellationToken) =>
        Execute(() => _linkService.RevokeAsync(id, User.GetUserId(), cancellationToken));

    // Traduz as exceções do serviço em respostas HTTP.
    private async Task<IActionResult> Execute<T>(Func<Task<T>> action, bool created = false)
    {
        try
        {
            var result = await action();
            return created ? StatusCode(StatusCodes.Status201Created, result) : Ok(result);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { message = exception.Message });
        }
        catch (PetVetLinkNotFoundException)
        {
            return NotFound(new { message = "Vínculo não encontrado." });
        }
        catch (PetVetLinkPetNotFoundException)
        {
            return NotFound(new { message = "Pet não encontrado." });
        }
        catch (PetVetLinkPermissionException)
        {
            return Forbid();
        }
        catch (PetVetLinkConflictException exception)
        {
            return Conflict(new { message = exception.Message });
        }
    }
}
