using HammerBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HammerBudget.Application.Common.Interfaces;

public interface IAppDbContext
{
    DbSet<Country> Countries { get; }
    DbSet<CountryTaxFxRate> CountryTaxFxRates { get; }
    DbSet<QbAccount> QbAccounts { get; }
    DbSet<OthersRateCardItem> OthersRateCardItems { get; }
    DbSet<QbAccountMapping> QbAccountMappings { get; }

    DbSet<User> Users { get; }
    DbSet<UserPasswordHistory> UserPasswordHistories { get; }
    DbSet<UserRecoveryCode> UserRecoveryCodes { get; }
    DbSet<UserSession> UserSessions { get; }
    DbSet<UserActionToken> UserActionTokens { get; }

    DbSet<Project> Projects { get; }
    DbSet<AnnualForecast> AnnualForecasts { get; }
    DbSet<ForecastVersionSnapshot> ForecastVersionSnapshots { get; }
    DbSet<ForecastProjectLine> ForecastProjectLines { get; }
    DbSet<ForecastSiteType> ForecastSiteTypes { get; }
    DbSet<ForecastResourceLine> ForecastResourceLines { get; }
    DbSet<ForecastSubcoLine> ForecastSubcoLines { get; }
    DbSet<ForecastMaterialLine> ForecastMaterialLines { get; }
    DbSet<ForecastCogsOtherDetail> ForecastCogsOtherDetails { get; }
    DbSet<ForecastMiscLine> ForecastMiscLines { get; }
    DbSet<ForecastMilestone> ForecastMilestones { get; }
    DbSet<ForecastGaLine> ForecastGaLines { get; }
    DbSet<ForecastOpeningLiabilityLine> ForecastOpeningLiabilityLines { get; }
    DbSet<ForecastCashFlowInput> ForecastCashFlowInputs { get; }

    DbSet<ForecastChangeRequest> ForecastChangeRequests { get; }
    DbSet<ProposedLineChange> ProposedLineChanges { get; }
    DbSet<ProjectTaxOverrideRequest> ProjectTaxOverrideRequests { get; }

    DbSet<Domain.Entities.MonthlyClose> MonthlyCloses { get; }
    DbSet<ActualsRecord> ActualsRecords { get; }
    DbSet<ReconciliationException> ReconciliationExceptions { get; }
    DbSet<PostCloseAdjustment> PostCloseAdjustments { get; }

    DbSet<IngestionBatch> IngestionBatches { get; }
    DbSet<IntegrationConnector> IntegrationConnectors { get; }
    DbSet<IntegrationSyncRun> IntegrationSyncRuns { get; }
    DbSet<ApiClient> ApiClients { get; }

    DbSet<Notification> Notifications { get; }
    DbSet<AuditEvent> AuditEvents { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
