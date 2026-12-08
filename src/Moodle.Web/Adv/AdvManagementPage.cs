using Microsoft.AspNetCore.Components;
using System.Net;

namespace Moodle.Web.Adv;

public abstract class AdvManagementPage : ComponentBase, IDisposable
{
    [Inject] protected AdvApiClient Api { get; set; } = default!;
    [Parameter] public int CourseId { get; set; }
    private readonly CancellationTokenSource _lifetime = new();
    private int? _requestedCourse;
    private bool _loadPending;
    private bool _disposed;
    protected bool Busy { get; private set; }
    protected AdvApiException? Error { get; private set; }
    protected string? Success { get; set; }

    protected override void OnParametersSet()
    {
        if (_requestedCourse == CourseId) return;
        _requestedCourse = CourseId;
        _loadPending = true;
        Error = null;
        Success = null;
        Clear();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!_loadPending || Busy) return;
        _loadPending = false;
        await ReloadAsync();
    }

    protected abstract Task LoadAsync(int courseId, CancellationToken token);
    protected abstract void Clear();
    protected Task ReloadAsync() => RunAsync(LoadAsync);

    protected async Task RunAsync(Func<int, CancellationToken, Task> action)
    {
        if (Busy || _disposed) return;
        var course = CourseId;
        var token = _lifetime.Token;
        Busy = true;
        Error = null;
        Success = null;
        StateHasChanged();
        try { await action(course, token); }
        catch (AdvApiException ex) when (!_disposed && CourseId == course)
        {
            Error = ex;
            if (ex.Status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden ||
                ex.Code == "auth_not_ready")
                Clear();
        }
        catch (AdvApiException) when (_disposed || CourseId != course) { }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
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
