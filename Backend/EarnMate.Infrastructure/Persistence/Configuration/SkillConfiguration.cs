using EarnMate.Domain.Entities.Shift;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class SkillConfiguration : IEntityTypeConfiguration<Skills>
{
    public void Configure(EntityTypeBuilder<Skills> builder)
    {
        builder.ToTable("Skills");
        builder.HasKey(skill => skill.Id);
        builder.Property(skill => skill.Name).IsRequired().HasMaxLength(200);
        builder.HasIndex(skill => skill.Name).IsUnique();

        builder.HasData(
            new Skills { Id = 1, Name = "Barista Experience" },
            new Skills { Id = 2, Name = "eSewa / FonePay POS" },
            new Skills { Id = 3, Name = "Punctual" },
            new Skills { Id = 4, Name = "English Fluency" },
            new Skills { Id = 5, Name = "Food Safety Certificate" }
        );
    }
}
