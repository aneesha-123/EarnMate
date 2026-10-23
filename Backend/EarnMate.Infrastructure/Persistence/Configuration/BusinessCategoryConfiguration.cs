using EarnMate.Domain.Entities.Employer;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EarnMate.Infrastructure.Persistence.Configuration;

public class BusinessCategoryConfiguration : IEntityTypeConfiguration<BusinessCategories>
{
    public void Configure(EntityTypeBuilder<BusinessCategories> builder)
    {
        builder.ToTable("BusinessCategories");
        builder.HasKey(category => category.Id);

        builder.Property(category => category.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.HasIndex(category => category.Name)
            .IsUnique();

        builder.HasData(
            new BusinessCategories { Id = 1, Name = "Cafe / Restaurant" },
            new BusinessCategories { Id = 2, Name = "Retail" },
            new BusinessCategories { Id = 3, Name = "Tuition / Coaching" },
            new BusinessCategories { Id = 4, Name = "Hotel" },
            new BusinessCategories { Id = 5, Name = "Grocery" },
            new BusinessCategories { Id = 6, Name = "Delivery" }
        );
    }
}
