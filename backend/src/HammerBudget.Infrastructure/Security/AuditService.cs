using System.Security.Cryptography;
using System.Text;
using HammerBudget.Application.Auth;
using HammerBudget.Application.Common.Interfaces;
using HammerBudget.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HammerBudget.Infrastructure.Security;

public sealed class AuditService : IAuditService
{
    private static readonly SemaphoreSlim ChainLock = new(1, 1);
    private readonly IAppDbContext _dbContext;
    private readonly ICurrentUserService? _currentUser;

    public AuditService(IAppDbContext dbContext, ICurrentUserService? currentUser = null)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
    }

    public async Task WriteAsync(AuditWriteRequest request, CancellationToken cancellationToken = default)
    {
        await ChainLock.WaitAsync(cancellationToken);
        try
        {
            DateTimeOffset now = DateTimeOffset.UtcNow;
            string prevHash = await _dbContext.AuditEvents
                .AsNoTracking()
                .OrderByDescending(a => a.SequenceNumber)
                .Select(a => a.Hash)
                .FirstOrDefaultAsync(cancellationToken) ?? new string('0', 64);

            Guid? actorId = request.ActorIdOverride ?? _currentUser?.UserId;
            string actorName = request.ActorNameOverride
                ?? _currentUser?.FullName
                ?? _currentUser?.Email
                ?? "SYSTEM";
            string? actorRole = request.ActorRoleOverride ?? _currentUser?.Role?.ToString();
            string? countryCode = request.CountryCode ?? _currentUser?.CountryCode;

            string hash = ComputeHash(
                prevHash,
                now,
                actorName,
                request.EntityType,
                request.EntityId,
                request.Action,
                request.Details);

            _dbContext.AuditEvents.Add(new AuditEvent
            {
                Id = Guid.NewGuid(),
                TimestampUtc = now,
                ActorId = actorId,
                ActorName = actorName,
                ActorRole = actorRole,
                CountryCode = countryCode,
                EntityType = request.EntityType,
                EntityId = request.EntityId,
                Action = request.Action,
                Details = request.Details,
                BeforeJson = request.BeforeJson,
                AfterJson = request.AfterJson,
                IpAddress = _currentUser?.IpAddress,
                UserAgent = _currentUser?.UserAgent,
                CorrelationId = _currentUser?.CorrelationId,
                PrevHash = prevHash,
                Hash = hash
            });

            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            ChainLock.Release();
        }
    }

    public async Task<AuditIntegrityResult> VerifyIntegrityAsync(CancellationToken cancellationToken = default)
    {
        var events = await _dbContext.AuditEvents
            .AsNoTracking()
            .OrderBy(a => a.SequenceNumber)
            .ToListAsync(cancellationToken);

        string expectedPrevHash = new string('0', 64);
        foreach (var ev in events)
        {
            if (!string.Equals(ev.PrevHash, expectedPrevHash, StringComparison.Ordinal))
            {
                return new AuditIntegrityResult(
                    false,
                    events.Count,
                    ev.SequenceNumber,
                    $"PrevHash mismatch at sequence {ev.SequenceNumber}.");
            }

            string recomputed = ComputeHash(
                ev.PrevHash,
                ev.TimestampUtc,
                ev.ActorName,
                ev.EntityType,
                ev.EntityId,
                ev.Action,
                ev.Details);

            if (!string.Equals(ev.Hash, recomputed, StringComparison.Ordinal))
            {
                return new AuditIntegrityResult(
                    false,
                    events.Count,
                    ev.SequenceNumber,
                    $"Hash mismatch at sequence {ev.SequenceNumber} (record tampered).");
            }

            expectedPrevHash = ev.Hash;
        }

        return new AuditIntegrityResult(true, events.Count, null, null);
    }

    public static string ComputeHash(
        string prevHash,
        DateTimeOffset timestampUtc,
        string actorName,
        string entityType,
        string entityId,
        string action,
        string details)
    {
        string payload = $"{prevHash}|{timestampUtc.UtcDateTime:O}|{actorName}|{entityType}|{entityId}|{action}|{details}";
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
