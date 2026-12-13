using Moodle.Application.Abstractions;

namespace Moodle.Infrastructure.Fakes;

/// <summary>Geliştirme sahtesi: sahte kimliklerin adı yoktur; arayüz kullanıcı kimliğini gösterir.</summary>
public sealed class FakeUserNameQuery : IUserNameQuery
{
    public Task<IReadOnlyDictionary<int, string>> GetDisplayNamesAsync(
        IReadOnlyCollection<int> userIds, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyDictionary<int, string>>(new Dictionary<int, string>());
}
