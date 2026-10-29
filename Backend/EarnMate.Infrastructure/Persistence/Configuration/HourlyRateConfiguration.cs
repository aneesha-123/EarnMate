using EarnMate.Domain.Entities.Shift;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class HourlyRateConfiguration : IEntityTypeConfiguration<HourlyRates>
{
    public void Configure(EntityTypeBuilder<HourlyRates> builder)
    {
        builder.ToTable("HourlyRates");
        builder.HasKey(rate => rate.Id);
        builder.Property(rate => rate.Amount).IsRequired();
        builder.HasIndex(rate => rate.Amount).IsUnique();

        builder.HasData(
            new HourlyRates
            {
                Id = 1,
                Amount = 300,
                IsRecommended = false,
            },
            new HourlyRates
            {
                Id = 2,
                Amount = 350,
                IsRecommended = true,
            },
            new HourlyRates
            {
                Id = 3,
                Amount = 400,
                IsRecommended = false,
            },
            new HourlyRates
            {
                Id = 4,
                Amount = 450,
                IsRecommended = false,
            }
        );
    }
}
