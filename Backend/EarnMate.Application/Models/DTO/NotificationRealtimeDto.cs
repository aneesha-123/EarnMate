namespace EarnMate.Application.Models.DTO;

/// <summary>
/// Safe payload pushed over SignalR — no navigation properties or secrets.
/// </summary>
public class NotificationRealtimeDto
{
    public int Id { get; init; }

    public string Title { get; init; } = string.Empty;

    public string Message { get; init; } = string.Empty;

    public string Type { get; init; } = string.Empty;

    public int? ReferenceId { get; init; }

    public string? ReferenceType { get; init; }

    public bool IsRead { get; init; }

    public DateTime CreatedAt { get; init; }
}
