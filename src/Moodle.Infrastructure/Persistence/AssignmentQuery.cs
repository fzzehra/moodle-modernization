using Moodle.Application.Abstractions;
using Moodle.Application.Assignments;
using Moodle.Domain.Assignments;
namespace Moodle.Infrastructure.Persistence;
/// <summary>ASG-owned read contract for GRD; uses the same persisted ASG data.</summary>
public sealed class AssignmentQuery(IAssignmentStore store) : IAssignmentQuery
{
    public async Task<AssignmentInfo?> FindAsync(int assignmentId, CancellationToken ct = default)
    {
        var a = await store.FindAsync(assignmentId, ct);
        return a is null ? null : ToInfo(a);
    }
    public async Task<bool> HasSubmittedAsync(int assignmentId, int learnerId, CancellationToken ct = default)
        => (await store.FindSubmissionAsync(assignmentId, learnerId, ct))?.Status == "submitted";
    public async Task<IReadOnlyList<AssignmentInfo>> ListAsync(int afterId, int limit, CancellationToken ct = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(afterId);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, IAssignmentQuery.MaxListLimit);
        return (await store.ListPageAsync(afterId, limit, ct)).Select(ToInfo).ToArray();
    }
    private static AssignmentInfo ToInfo(Assignment a)
        => new(a.Id, a.CourseId, a.Title, a.OpensAt, a.DueAt, a.CutoffAt, a.RequiresConfirmation);
}
