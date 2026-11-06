namespace EarnMate.Application.Models.DTO;

public class CandidateQrContextRow
{
    public int ApplicationId { get; set; }
    public int ShiftId { get; set; }
    public int StudentUserId { get; set; }
    public byte Status { get; set; }
    public DateTime? HiredAt { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? RoleName { get; set; }
}
