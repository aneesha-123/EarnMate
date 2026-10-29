using EarnMate.Domain.Entities.Shift;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class ShiftSkillConfiguration : IEntityTypeConfiguration<ShiftSkill>
{
    public void Configure(EntityTypeBuilder<ShiftSkill> builder)
    {
        builder.ToTable("ShiftSkill");
        builder.HasKey(link => new { link.ShiftId, link.SkillId });

        builder
            .HasOne<Shift>()
            .WithMany(shift => shift.Skills)
            .HasForeignKey(link => link.ShiftId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne<Skills>()
            .WithMany()
            .HasForeignKey(link => link.SkillId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
