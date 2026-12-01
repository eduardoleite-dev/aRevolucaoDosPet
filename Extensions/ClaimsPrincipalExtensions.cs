using System.Security.Claims;
using aRevolucaoDosPet.Enums;

namespace aRevolucaoDosPet.Extensions;

/// <summary>
/// Leitura dos dados do usuário logado a partir do token (parte 0.4).
/// O papel vem do claim Role, preenchido com o AccessLevel do usuário no login.
/// </summary>
public static class ClaimsPrincipalExtensions
{
    public static string? GetUserId(this ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.NameIdentifier);

    public static AccessLevel? GetAccessLevel(this ClaimsPrincipal user) =>
        Enum.TryParse<AccessLevel>(user.FindFirstValue(ClaimTypes.Role), out var level) ? level : null;

    public static bool IsAdministrator(this ClaimsPrincipal user) =>
        user.GetAccessLevel() == AccessLevel.ADMINISTRADOR;

    public static bool IsVeterinarian(this ClaimsPrincipal user) =>
        user.GetAccessLevel() == AccessLevel.VETERINARIO;
}
