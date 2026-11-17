namespace EarnMate.Application.Models.DTO;

/// <summary>
/// Conflict payload when publish is blocked because required slots are not funded.
/// </summary>
public class PublishShiftConflictData
{
    public IReadOnlyList<int> UnfundedSlots { get; init; } = Array.Empty<int>();
}
