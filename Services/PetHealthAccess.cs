using aRevolucaoDosPet.Enums;
using aRevolucaoDosPet.Models;
using MongoDB.Driver;

namespace aRevolucaoDosPet.Services;

// Nível de acesso exigido a um registro de saúde do pet.
internal enum PetAccess
{
    View,
    Write,
    TutorOnly
}

// Decide se um usuário acessa os dados de saúde: tutores sempre, veterinários só com vínculo aprovado.
internal static class PetHealthAccess
{
    public static async Task<bool> IsAllowedAsync(
        IMongoCollection<Pet> pets,
        Pet pet,
        string? userId,
        PetAccess access,
        CancellationToken cancellationToken)
    {
        if (PetRecordHelper.CanEdit(pet, userId)) return true;
        return access != PetAccess.TutorOnly && await HasVetAccessAsync(pets, pet.Id, userId, access, cancellationToken);
    }

    public static async Task<bool> HasVetAccessAsync(
        IMongoCollection<Pet> pets,
        string petId,
        string? userId,
        PetAccess access,
        CancellationToken cancellationToken)
    {
        if (userId is null || access == PetAccess.TutorOnly) return false;

        var links = pets.Database.GetCollection<PetVetLink>("PetVetLinks");
        var builder = Builders<PetVetLink>.Filter;
        var permission = access == PetAccess.Write
            ? builder.Eq(link => link.CanWrite, true)
            : builder.Eq(link => link.CanView, true);

        return await links
            .Find(builder.And(
                builder.Eq(link => link.PetId, petId),
                builder.Eq(link => link.VetUserId, userId),
                builder.Eq(link => link.Status, PetVetLinkStatus.APPROVED),
                permission))
            .AnyAsync(cancellationToken);
    }
}
