using Microsoft.Extensions.DependencyInjection;
using Moodle.Application.Abstractions;
using Moodle.Application.Assignments;
using Moodle.Application.DataMigration;
using Moodle.Domain.Assignments;
using Moodle.Infrastructure;
using Moodle.Infrastructure.DataMigration;
using Moodle.Infrastructure.DataMigration.Grd;
using Moodle.Infrastructure.Grading;
using Moodle.Infrastructure.Persistence;

namespace Moodle.UnitTests;

/// <summary>
/// YZ destekli (Claude Code). T-GRD-03 backfill: <see cref="IAssignmentQuery.ListAsync"/> sözleşmesi,
/// <see cref="GrdItemBackfillStep"/> planı ve kayıtları. Veritabanı davranışı entegrasyon testlerindedir.
/// </summary>
public sealed class GrdItemBackfillUnitTests
{
    /// <summary>Yalnız <see cref="IAssignmentStore.ListPageAsync"/> çağrılarını kaydeden depo.</summary>
    private sealed class PageStore(params Assignment[] page) : IAssignmentStore
    {
        public List<(int AfterId, int Limit)> Calls { get; } = [];
        public Task<IReadOnlyList<Assignment>> ListPageAsync(int afterId, int limit, CancellationToken ct)
        {
            Calls.Add((afterId, limit));
            return Task.FromResult<IReadOnlyList<Assignment>>(page);
        }
        public Task<Assignment?> FindAsync(int id, CancellationToken ct) => throw new NotSupportedException();
        public Task AddAsync(Assignment assignment, CancellationToken ct, int? notifyActorId = null) => throw new NotSupportedException();
        public Task PublishSubmittedAsync(int courseId, Submission submission, int actorId, CancellationToken ct) => throw new NotSupportedException();
        public Task<Submission?> FindSubmissionAsync(int assignmentId, int learnerId, CancellationToken ct) => throw new NotSupportedException();
        public Task<Submission?> FindSubmissionByIdAsync(int assignmentId, int submissionId, CancellationToken ct) => throw new NotSupportedException();
        public Task<SubmissionRule?> FindRuleAsync(int assignmentId, int learnerId, CancellationToken ct) => throw new NotSupportedException();
        public Task<SubmissionPage> ListRowsAsync(int assignmentId, IReadOnlyList<int> learners, string? status, int? cursor, int limit, DateTimeOffset? dueAt, CancellationToken ct) => throw new NotSupportedException();
        public void AddSubmission(Submission submission) => throw new NotSupportedException();
        public Task<T> WriteAsync<T>(int assignmentId, Func<Task<T>> action, CancellationToken ct) => throw new NotSupportedException();
    }

    [Theory]
    [InlineData(-1, 10)]
    [InlineData(0, 0)]
    [InlineData(0, IAssignmentQuery.MaxListLimit + 1)]
    public async Task List_rejects_invalid_paging_without_reading(int afterId, int limit)
    {
        var store = new PageStore();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => new AssignmentQuery(store).ListAsync(afterId, limit));
        Assert.Empty(store.Calls);
    }

    [Fact]
    public async Task List_maps_the_store_page_and_passes_paging_through()
    {
        var opens = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var store = new PageStore(new Assignment
        {
            Id = 8, CourseId = 3, SectionId = 1, Title = "Ödev", OpensAt = opens, DueAt = opens.AddDays(1),
            CutoffAt = opens.AddDays(2), RequiresConfirmation = true
        });

        var page = await new AssignmentQuery(store).ListAsync(5, IAssignmentQuery.MaxListLimit);

        Assert.Equal([(5, IAssignmentQuery.MaxListLimit)], store.Calls);
        Assert.Equal(new AssignmentInfo(8, 3, "Ödev", opens, opens.AddDays(1), opens.AddDays(2), true), Assert.Single(page));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(IAssignmentQuery.MaxListLimit + 1)]
    public async Task Backfill_rejects_invalid_batch_size(int batchSize)
    {
        var backfill = new GrdItemBackfill(null!, new AssignmentQuery(new PageStore()), null!);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => backfill.RunAsync(batchSize: batchSize));
    }

    private sealed class NamedStep(string name, params string[] dependsOn) : IMigrationStep
    {
        public string Name => name;
        public IReadOnlyList<string> DependsOn { get; } = dependsOn;
        public Task<MigrationStepResult> RunAsync(MigrationContext ctx, CancellationToken ct) => throw new NotSupportedException();
    }

    [Fact]
    public void Step_with_import_dependency_is_planned_after_the_import()
    {
        var step = new GrdItemBackfillStep(["asg.grd_file"]);
        // Ad sırası tek başına "asg" < "grd" olduğundan, bağımlılığı olan ve ada göre önce gelen bir adım da eklenir.
        var plan = new MigrationRunner([step, new NamedStep("asg.grd_file", "a.first"), new NamedStep("a.first")]).Plan();

        Assert.Equal("grd.item_backfill", step.Name);
        Assert.Equal(["asg.grd_file"], step.DependsOn);
        Assert.Equal(["a.first", "asg.grd_file", "grd.item_backfill"], plan.Select(s => s.Name));
    }

    [Fact]
    public void Step_with_an_unregistered_dependency_is_rejected_by_the_plan()
    {
        var error = Assert.Throws<MigrationPlanException>(() =>
            new MigrationRunner([new GrdItemBackfillStep(["asg.grd_file"])]).Plan());
        Assert.Contains("asg.grd_file", error.Message);
    }

    [Fact]
    public void Migration_registration_adds_the_step_and_keeps_existing_contexts()
    {
        var services = new ServiceCollection();
        services.AddDbContext<GrdDbContext>(_ => { });
        int GrdDescriptors() => services.Count(d =>
            d.ServiceType == typeof(GrdDbContext) || d.ServiceType.GenericTypeArguments.Contains(typeof(GrdDbContext)));
        var before = GrdDescriptors();

        services.AddGrdItemBackfillMigration("Host=unused", "asg.grd_file");

        // Var olan GRD bağlamı ikinci bir seçenek yapılandırması almaz.
        Assert.Equal(before, GrdDescriptors());
        Assert.Single(services, d => d.ServiceType == typeof(MoodleDbContext));
        Assert.Single(services, d => d.ServiceType == typeof(GrdItemBackfill));
        var step = Assert.IsType<GrdItemBackfillStep>(Assert.Single(services, d => d.ServiceType == typeof(IMigrationStep)).ImplementationInstance);
        Assert.Equal(["asg.grd_file"], step.DependsOn);
    }

    [Fact]
    public void Application_registers_the_backfill_and_the_provisioner()
    {
        var services = new ServiceCollection().AddInfrastructure();

        Assert.Single(services, d => d.ServiceType == typeof(GrdItemBackfill) && d.Lifetime == ServiceLifetime.Scoped);
        Assert.Single(services, d => d.ServiceType == typeof(GrdItemProvisioner) && d.Lifetime == ServiceLifetime.Scoped);
        // Ortak arayüz aynı kapsam örneğine yönlenir (backfill somut sınıfı, ASG arayüzü kullanır).
        Assert.Single(services, d => d.ServiceType == typeof(IGradeItemProvisioner) && d.Lifetime == ServiceLifetime.Scoped
            && d.ImplementationFactory is not null);
    }

    /// <summary><see cref="IAssignmentStore.ListPageAsync"/>'i gerçeklemeyen (varsayılan gövdeye düşen) depo.</summary>
    private sealed class StoreWithoutPaging : IAssignmentStore
    {
        public Task<Assignment?> FindAsync(int id, CancellationToken ct) => throw new NotSupportedException();
        public Task AddAsync(Assignment assignment, CancellationToken ct, int? notifyActorId = null) => throw new NotSupportedException();
        public Task PublishSubmittedAsync(int courseId, Submission submission, int actorId, CancellationToken ct) => throw new NotSupportedException();
        public Task<Submission?> FindSubmissionAsync(int assignmentId, int learnerId, CancellationToken ct) => throw new NotSupportedException();
        public Task<Submission?> FindSubmissionByIdAsync(int assignmentId, int submissionId, CancellationToken ct) => throw new NotSupportedException();
        public Task<SubmissionRule?> FindRuleAsync(int assignmentId, int learnerId, CancellationToken ct) => throw new NotSupportedException();
        public Task<SubmissionPage> ListRowsAsync(int assignmentId, IReadOnlyList<int> learners, string? status, int? cursor, int limit, DateTimeOffset? dueAt, CancellationToken ct) => throw new NotSupportedException();
        public void AddSubmission(Submission submission) => throw new NotSupportedException();
        public Task<T> WriteAsync<T>(int assignmentId, Func<Task<T>> action, CancellationToken ct) => throw new NotSupportedException();
    }

    [Fact]
    public void Relational_assignment_store_implements_list_page_instead_of_the_default_body()
    {
        var map = typeof(AssignmentStore).GetInterfaceMap(typeof(IAssignmentStore));
        var slot = Array.FindIndex(map.InterfaceMethods, m => m.Name == nameof(IAssignmentStore.ListPageAsync));

        Assert.True(slot >= 0);
        Assert.Equal(typeof(AssignmentStore), map.TargetMethods[slot].DeclaringType);
    }

    [Fact]
    public async Task Store_without_list_page_fails_loudly_instead_of_returning_an_empty_page()
    {
        // Sessiz boş sayfa backfill'i "taranacak ödev yok" diye başarılı bitirirdi; NotSupportedException adımı Failed yapar.
        await Assert.ThrowsAsync<NotSupportedException>(() => new AssignmentQuery(new StoreWithoutPaging()).ListAsync(0, 10));
    }
}
