using System.Net;
using Microsoft.AspNetCore.Components;
using Moodle.Web.Crs;

namespace Moodle.Web.Adv;

/// <summary>
/// YZ destekli (Claude Code). ADV 1 öğrenci sayfalarının ortak yükleme ve hata akışı (CrsPageBase deseni). Tarayıcı HTTP'si
/// yalnız etkileşimli render'dan sonra kullanılabildiği için yükleme <see cref="OnAfterRenderAsync"/> içinde başlar.
/// Ders adları ADV verisi gösterildikten sonra CRS'den ayrıca alınır; alınamazsa "Ders #id" kalır.
/// </summary>
public abstract class AdvStudentPageBase : ComponentBase, IDisposable
{
    [Inject] protected AdvStudentApiClient Api { get; set; } = default!;
    [Inject] protected CrsApiClient Courses { get; set; } = default!;

    private readonly CancellationTokenSource _lifetime = new();
    private readonly Dictionary<int, CrsCourse> _names = new();
    private bool _needsLoad = true;
    private bool _hasData;
    private bool _disposed;

    protected AdvStudentPageBase() => Token = _lifetime.Token;

    protected CancellationToken Token { get; }
    protected bool Busy { get; private set; }
    protected bool HasData => _hasData && !_needsLoad;
    protected bool Loading => !HasData && (_needsLoad || Busy);
    protected bool CanAct => HasData && !Busy;
    protected AdvApiException? Error { get; private set; }
    protected string? Success { get; set; }

    /// <summary>ADV verisini yükler; hata <see cref="AdvApiException"/> olarak gösterilir.</summary>
    protected abstract Task LoadAsync();

    /// <summary>Yüklenen veride adı gösterilecek dersler.</summary>
    protected abstract IEnumerable<int> CourseIds();

    protected string CourseLabel(int courseId) => AdvCourseNames.Label(_names, courseId);

    /// <summary>Rota parametresi değiştiğinde (ör. başka bir derse geçiş) sayfayı yeniden yüklemek için.</summary>
    protected void RequestLoad()
    {
        _needsLoad = true;
        _hasData = false;
        Error = null;
        Success = null;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_needsLoad && !Busy && !_disposed)
        {
            _needsLoad = false;
            await RefreshAsync();
        }
    }

    protected async Task RefreshAsync()
    {
        if (await ExecuteAsync(async () => { await LoadAsync(); _hasData = true; }))
            await ResolveNamesAsync();
    }

    /// <summary>İşlemi çalıştırır; başarılıysa true döner. Hata mesajı <see cref="Error"/>'a yazılır.</summary>
    protected async Task<bool> ExecuteAsync(Func<Task> action, bool keepSuccess = false)
    {
        if (Busy || _disposed) return false;
        Busy = true;
        Error = null;
        if (!keepSuccess) Success = null;
        try
        {
            await action();
            return true;
        }
        catch (AdvApiException ex)
        {
            Error = ex;
            if (ex.Code == "auth_not_ready" || ex.Status is HttpStatusCode.Unauthorized or HttpStatusCode.NotFound)
                _hasData = false;
            return false;
        }
        catch (OperationCanceledException) when (Token.IsCancellationRequested) { return false; }
        finally
        {
            Busy = false;
            if (!_disposed) StateHasChanged();
        }
    }

    /// <summary>Henüz adı alınmamış derslerin adlarını CRS'den alır ve sayfayı yeniler.</summary>
    protected async Task ResolveNamesAsync()
    {
        if (_disposed) return;
        var missing = CourseIds().Where(id => !_names.ContainsKey(id)).ToList();
        if (missing.Count == 0) { StateHasChanged(); return; }
        try
        {
            foreach (var (id, course) in await AdvCourseNames.ResolveAsync(Courses, missing, Token))
                _names[id] = course;
        }
        catch (OperationCanceledException) { return; }
        if (!_disposed) StateHasChanged();
    }

    public void Dispose()
    {
        _disposed = true;
        _lifetime.Cancel();
        _lifetime.Dispose();
        GC.SuppressFinalize(this);
    }
}
