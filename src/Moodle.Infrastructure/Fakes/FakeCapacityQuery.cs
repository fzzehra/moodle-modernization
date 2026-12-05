using Moodle.Application.Abstractions;

namespace Moodle.Infrastructure.Fakes;

/// <summary>Sahte gerçekleme: örnek veride hiçbir ders dolu değildir. ADV/CRS gerçek kontenjan verisini sunana kadar.</summary>
public sealed class FakeCapacityQuery : ICapacityQuery
{
    public Task<bool> IsFullAsync(int courseId, CancellationToken ct = default) => Task.FromResult(false);
}
