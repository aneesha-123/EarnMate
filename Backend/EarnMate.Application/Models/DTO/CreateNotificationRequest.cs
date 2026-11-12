namespace EarnMate.Application.Models.DTO;

public class CreateNotificationRequest
{
    public string Title { get; init; } = string.Empty;

    public string Message { get; init; } = string.Empty;

    public string Type { get; init; } = string.Empty;

    public int? ReferenceId { get; init; }

    public string? ReferenceType { get; init; }
}
