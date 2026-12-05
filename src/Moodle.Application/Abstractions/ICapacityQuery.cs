namespace Moodle.Application.Abstractions;

/// <summary>
/// Bir dersin kontenjanının dolu olup olmadığını sorar (ADV-FR-06/BUG-04, WBS-1 §5.2 ve §4.3.5). Gerçek
/// gerçekleme CRS'nin toplam etkin kayıt verisine dayanmalıdır: Moodle'ın kontenjan sayacı yalnızca tek bir
/// kayıt yöntemine (self-enrolment örneği) kayıtlı kullanıcıları sayıyordu (ADV-BUG-04, T-ADV-E01'de
/// doğrulandı) — bu hata yeni sistemde tekrarlanmamalıdır. ADV/CRS tarafı henüz bu sorguyu sunmadığından
/// <c>Moodle.Infrastructure.Fakes.FakeCapacityQuery</c> kullanılır.
/// </summary>
public interface ICapacityQuery
{
    Task<bool> IsFullAsync(int courseId, CancellationToken ct = default);
}
