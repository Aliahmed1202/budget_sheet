using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HammerBudget.Infrastructure.Persistence;

public class AppDbContext : DbContext, IAppDbContext
{
    private readonly ICurrentUserService? _currentUser;

    public AppDbContext(
        DbContextOptions<AppDbContext> options,
        ICurrentUserService? currentUser = null)
        : base(options)
    {
        _currentUser = currentUser;
    }

    private bool HasGlobalScope =>
        _currentUser is null || !_currentUser.IsAuthenticated || _currentUser.IsGlobalScope;

    private string? CurrentCountryCode => _currentUser?.CountryCode;

    public DbSet<Country> Countries => Set<Country>();
    public DbSet<CountryTaxFxRate> CountryTaxFxRates => Set<CountryTaxFxRate>();
    public DbSet<QbAccount> QbAccounts => Set<QbAccount>();
    public DbSet<OthersRateCardItem> OthersRateCardItems => Set<OthersRateCardItem>();
    public DbSet<QbAccountMapping> QbAccountMappings => Set<QbAccountMapping>();

    public DbSet<User> Users => Set<User>();
    public DbSet<UserPasswordHistory> UserPasswordHistories => Set<UserPasswordHistory>();
    public DbSet<UserRecoveryCode> UserRecoveryCodes => Set<UserRecoveryCode>();
    public DbSet<UserSession> UserSessions => Set<UserSession>();
    public DbSet<UserActionToken> UserActionTokens => Set<UserActionToken>();

    public DbSet<Project> Projects => Set<Project>();
    public DbSet<AnnualForecast> AnnualForecasts => Set<AnnualForecast>();
    public DbSet<ForecastVersionSnapshot> ForecastVersionSnapshots => Set<ForecastVersionSnapshot>();
    public DbSet<ForecastProjectLine> ForecastProjectLines => Set<ForecastProjectLine>();
    public DbSet<ForecastSiteType> ForecastSiteTypes => Set<ForecastSiteType>();
    public DbSet<ForecastResourceLine> ForecastResourceLines => Set<ForecastResourceLine>();
    public DbSet<ForecastSubcoLine> ForecastSubcoLines => Set<ForecastSubcoLine>();
    public DbSet<ForecastMaterialLine> ForecastMaterialLines => Set<ForecastMaterialLine>();
    public DbSet<ForecastCogsOtherDetail> ForecastCogsOtherDetails => Set<ForecastCogsOtherDetail>();
    public DbSet<ForecastMiscLine> ForecastMiscLines => Set<ForecastMiscLine>();
    public DbSet<ForecastMilestone> ForecastMilestones => Set<ForecastMilestone>();
    public DbSet<ForecastGaLine> ForecastGaLines => Set<ForecastGaLine>();
    public DbSet<ForecastOpeningLiabilityLine> ForecastOpeningLiabilityLines => Set<ForecastOpeningLiabilityLine>();
    public DbSet<ForecastCashFlowInput> ForecastCashFlowInputs => Set<ForecastCashFlowInput>();

    public DbSet<ForecastChangeRequest> ForecastChangeRequests => Set<ForecastChangeRequest>();
    public DbSet<ProposedLineChange> ProposedLineChanges => Set<ProposedLineChange>();
    public DbSet<ProjectTaxOverrideRequest> ProjectTaxOverrideRequests => Set<ProjectTaxOverrideRequest>();

    public DbSet<Domain.Entities.MonthlyClose> MonthlyCloses => Set<Domain.Entities.MonthlyClose>();
    public DbSet<ActualsRecord> ActualsRecords => Set<ActualsRecord>();
    public DbSet<ReconciliationException> ReconciliationExceptions => Set<ReconciliationException>();
    public DbSet<PostCloseAdjustment> PostCloseAdjustments => Set<PostCloseAdjustment>();

    public DbSet<IngestionBatch> IngestionBatches => Set<IngestionBatch>();
    public DbSet<IntegrationConnector> IntegrationConnectors => Set<IntegrationConnector>();
    public DbSet<IntegrationSyncRun> IntegrationSyncRuns => Set<IntegrationSyncRun>();
    public DbSet<ApiClient> ApiClients => Set<ApiClient>();

    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(64);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // BR-01: Object-level country scope and soft-delete filters
        modelBuilder.Entity<Project>()
            .HasQueryFilter(p => !p.IsDeleted && (HasGlobalScope || p.CountryCode == CurrentCountryCode));

        modelBuilder.Entity<AnnualForecast>()
            .HasQueryFilter(f => HasGlobalScope || f.CountryCode == CurrentCountryCode);

        modelBuilder.Entity<Domain.Entities.MonthlyClose>()
            .HasQueryFilter(m => HasGlobalScope || m.CountryCode == CurrentCountryCode);

        modelBuilder.Entity<ReconciliationException>()
            .HasQueryFilter(r => HasGlobalScope || r.CountryCode == CurrentCountryCode);

        modelBuilder.Entity<IntegrationConnector>()
            .HasQueryFilter(c => HasGlobalScope || c.CountryCode == CurrentCountryCode);

        modelBuilder.Entity<ProjectTaxOverrideRequest>()
            .HasQueryFilter(x => HasGlobalScope || x.CountryCode == CurrentCountryCode);

        modelBuilder.Entity<Project>(b =>
        {
            b.Property(p => p.VatRateOverride).HasPrecision(18, 6);
            b.Property(p => p.WhtRateOverride).HasPrecision(18, 6);
        });

        modelBuilder.Entity<IngestionBatch>()
            .HasQueryFilter(b => HasGlobalScope || b.CountryCode == CurrentCountryCode);

        modelBuilder.Entity<ForecastResourceLine>()
            .HasQueryFilter(r => !r.IsDeleted);

        modelBuilder.Entity<ForecastGaLine>()
            .HasQueryFilter(g => !g.IsDeleted);
    }
}
