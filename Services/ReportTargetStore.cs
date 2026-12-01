using aRevolucaoDosPet.Enums;
using aRevolucaoDosPet.Models;
using MongoDB.Driver;

namespace aRevolucaoDosPet.Services;

// Acesso aos alvos de denúncia: existência, dono e ocultação (hidden_at).
internal class ReportTargetStore
{
    private readonly IMongoCollection<Post> _posts;
    private readonly IMongoCollection<Comment> _comments;
    private readonly IMongoCollection<Pet> _pets;
    private readonly IMongoCollection<User> _users;
    private readonly IMongoCollection<Place> _places;

    public ReportTargetStore(IMongoDatabase database)
    {
        _posts = database.GetCollection<Post>("Posts");
        _comments = database.GetCollection<Comment>("Comments");
        _pets = database.GetCollection<Pet>("Pets");
        _users = database.GetCollection<User>("Users");
        _places = database.GetCollection<Place>("Places");
    }

    public static bool CanHide(ReportTargetType type) =>
        type is ReportTargetType.POST or ReportTargetType.COMMENT or ReportTargetType.PET;

    // Retorna o dono do alvo ("" quando não há dono conhecido) ou null quando o alvo não existe.
    public async Task<string?> FindOwnerIdAsync(ReportTargetType type, string id, CancellationToken cancellationToken)
    {
        switch (type)
        {
            case ReportTargetType.POST:
                return (await _posts.Find(item => item.Id == id && item.DeletedAt == null)
                    .Project(item => item.AuthorUserId).FirstOrDefaultAsync(cancellationToken));
            case ReportTargetType.COMMENT:
                return (await _comments.Find(item => item.Id == id && item.DeletedAt == null)
                    .Project(item => item.AuthorUserId).FirstOrDefaultAsync(cancellationToken));
            case ReportTargetType.PET:
                return (await _pets.Find(item => item.Id == id && item.DeletedAt == null)
                    .Project(item => item.OwnerId).FirstOrDefaultAsync(cancellationToken));
            case ReportTargetType.USER:
                return await _users.Find(item => item.Id == id).AnyAsync(cancellationToken) ? id : null;
            default:
                var place = await _places.Find(item => item.Id == id)
                    .Project(item => new { item.CreatedByUserId }).FirstOrDefaultAsync(cancellationToken);
                return place is null ? null : place.CreatedByUserId ?? string.Empty;
        }
    }

    public async Task<bool> IsHiddenAsync(ReportTargetType type, string id, CancellationToken cancellationToken) => type switch
    {
        ReportTargetType.POST => await _posts.Find(item => item.Id == id && item.HiddenAt != null).AnyAsync(cancellationToken),
        ReportTargetType.COMMENT => await _comments.Find(item => item.Id == id && item.HiddenAt != null).AnyAsync(cancellationToken),
        ReportTargetType.PET => await _pets.Find(item => item.Id == id && item.HiddenAt != null).AnyAsync(cancellationToken),
        _ => false
    };

    // Define ou limpa hidden_at; retorna false quando o alvo não existe ou não pode ser ocultado.
    public async Task<bool> SetHiddenAsync(ReportTargetType type, string id, DateTime? hiddenAt, CancellationToken cancellationToken)
    {
        UpdateResult result;
        switch (type)
        {
            case ReportTargetType.POST:
                result = await _posts.UpdateOneAsync(item => item.Id == id,
                    Builders<Post>.Update.Set(item => item.HiddenAt, hiddenAt), cancellationToken: cancellationToken);
                break;
            case ReportTargetType.COMMENT:
                result = await _comments.UpdateOneAsync(item => item.Id == id,
                    Builders<Comment>.Update.Set(item => item.HiddenAt, hiddenAt), cancellationToken: cancellationToken);
                break;
            case ReportTargetType.PET:
                result = await _pets.UpdateOneAsync(item => item.Id == id,
                    Builders<Pet>.Update.Set(item => item.HiddenAt, hiddenAt), cancellationToken: cancellationToken);
                break;
            default:
                return false;
        }

        return result.MatchedCount == 1;
    }
}
