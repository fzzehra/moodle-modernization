namespace Moodle.Application.Abstractions;

/// <summary>
/// Kullanıcıların görünen adlarını toplu okur (yalnız gösterim; yetkiyi çağıran denetler).
/// </summary>
public interface IUserNameQuery
{
    /// <returns>
    /// Kimlik → "Ad Soyad" (ikisi de boşsa kullanıcı adı). Bilinmeyen veya silinmiş kullanıcılar sözlükte yer almaz.
    /// Ad kaynağı okunamazsa hata yayılmaz, boş sözlük döner: çağıran kimliği gösterir. İptal yayılır.
    /// </returns>
    Task<IReadOnlyDictionary<int, string>> GetDisplayNamesAsync(IReadOnlyCollection<int> userIds, CancellationToken ct = default);
}
