using CED.Domain.Common;

namespace CED.Domain.Entities;

public class AuditEvent : Entity
{
    private AuditEvent() { }

    public AuditEvent(
        string actorUserId,
        string eventType,
        string entityType,
        Guid entityId,
        DateTimeOffset occurredAtUtc,
        string? organisationCode = null,
        int? reportingYear = null,
        string? correlationId = null,
        string? beforeState = null,
        string? afterState = null)
    {
        if (string.IsNullOrWhiteSpace(actorUserId))
            throw new ArgumentException("Actor is required.", nameof(actorUserId));

        if (string.IsNullOrWhiteSpace(eventType))
            throw new ArgumentException("Event type is required.", nameof(eventType));

        if (string.IsNullOrWhiteSpace(entityType))
            throw new ArgumentException("Entity type is required.", nameof(entityType));

        if (entityId == Guid.Empty)
            throw new ArgumentException("Affected entity is required.", nameof(entityId));

        if (occurredAtUtc == default)
            throw new ArgumentException("Audit timestamp is required.", nameof(occurredAtUtc));

        if (reportingYear.HasValue &&
            (reportingYear.Value < 2000 || reportingYear.Value > 2100))
            throw new ArgumentOutOfRangeException(nameof(reportingYear));

        ActorUserId = actorUserId.Trim();
        EventType = eventType.Trim();
        EntityType = entityType.Trim();
        EntityId = entityId;
        OccurredAtUtc = occurredAtUtc;
        OrganisationCode = organisationCode?.Trim();
        ReportingYear = reportingYear;
        CorrelationId = correlationId?.Trim();
        BeforeState = beforeState;
        AfterState = afterState;
    }

    public string ActorUserId { get; private set; } = string.Empty;

    public string EventType { get; private set; } = string.Empty;

    public string EntityType { get; private set; } = string.Empty;

    public Guid EntityId { get; private set; }

    public DateTimeOffset OccurredAtUtc { get; private set; }

    public string? OrganisationCode { get; private set; }

    public int? ReportingYear { get; private set; }

    public string? CorrelationId { get; private set; }

    public string? BeforeState { get; private set; }

    public string? AfterState { get; private set; }
}
