using System.Text.Json.Serialization;

namespace Moodle.Web.Plan;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PlanStatus { Recommended, SoftWarning, Blocked, Full }

public sealed record PlannedCourse(int CourseId, string ShortName, string FullName, PlanStatus Status, List<string> Reasons);

public sealed record PlanResult(List<PlannedCourse> Recommended, List<PlannedCourse> SoftWarnings, List<PlannedCourse> Blocked);
