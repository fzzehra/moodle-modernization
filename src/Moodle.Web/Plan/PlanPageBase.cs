using Microsoft.AspNetCore.Components;

namespace Moodle.Web.Plan;

/// <summary>PLAN sayfalarının ortak yükleme/hata davranışı (GrdPageBase deseni).</summary>
public abstract class PlanPageBase : ComponentBase, IDisposable
{
    [Inject] protected PlanApiClient Api { get; set; } = default!;
    private readonly CancellationTokenSource _lifetime = new();
    protected PlanPageBase() => Token = _lifetime.Token;
    private bool _needsLoad = true;
    private bool _hasData;
    private bool _disposed;
    protected CancellationToken Token { get; }
    protected bool Busy { get; private set; }
    protected bool HasData => _hasData && !_needsLoad;
    protected bool Loading => !HasData && (_needsLoad || Busy);
    protected PlanApiException? Error { get; private set; }

    protected abstract Task LoadAsync();

    protected void RequestLoad()
    {
        _needsLoad = true;
        _hasData = false;
        Error = null;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_needsLoad && !Busy)
        {
            _needsLoad = false;
            await RefreshAsync();
        }
    }

    protected Task RefreshAsync() => ExecuteAsync(async () =>
    {
        await LoadAsync();
        _hasData = true;
    });

    private async Task ExecuteAsync(Func<Task> action)
    {
        if (Busy || _disposed) return;
        Busy = true;
        Error = null;
        try { await action(); }
        catch (PlanApiException ex)
        {
            Error = ex;
            if (ex.Code == "auth_not_ready" || ex.Status == System.Net.HttpStatusCode.Unauthorized)
                _hasData = false;
        }
        catch (OperationCanceledException) when (Token.IsCancellationRequested) { }
        finally
        {
            Busy = false;
            if (!_disposed) StateHasChanged();
        }
    }

    public void Dispose()
    {
        _disposed = true;
        _lifetime.Cancel();
        _lifetime.Dispose();
        GC.SuppressFinalize(this);
    }
}
