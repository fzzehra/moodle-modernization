using System.Text.Json;

namespace Moodle.Application.Events;

/// <summary>YZ destekli (Claude Code). Saklanan tür adı ve sürümü C# türüne eşler; olay gövdesini yazar ve okur.</summary>
public static class DomainEventTypes
{
    private static readonly Dictionary<(string Kind, int Version), Type> Known = new()
    {
        [("asg.assignment.created", 1)] = typeof(AssignmentCreated),
        [("asg.assignment.submitted", 1)] = typeof(AssignmentSubmitted),
        [("grd.assignment.graded", 1)] = typeof(AssignmentGraded),
        [("adv.enrolment_request.created", 1)] = typeof(EnrolmentRequestCreated),
        [("adv.enrolment_request.decided", 1)] = typeof(EnrolmentRequestDecided),
    };

    public static IReadOnlyCollection<Type> All => Known.Values;

    public static string Serialize(DomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        if (!Known.TryGetValue((domainEvent.Kind, domainEvent.Version), out var type) || type != domainEvent.GetType())
            throw new InvalidOperationException($"Kayıtlı olmayan olay türü: {domainEvent.Kind} v{domainEvent.Version}.");
        return JsonSerializer.Serialize(domainEvent, type);
    }

    public static DomainEvent Deserialize(string kind, int version, string payload) =>
        Known.TryGetValue((kind, version), out var type)
            ? (DomainEvent)(JsonSerializer.Deserialize(payload, type)
                ?? throw new InvalidOperationException($"Boş olay gövdesi: {kind} v{version}."))
            : throw new InvalidOperationException($"Bilinmeyen olay türü: {kind} v{version}.");
}
