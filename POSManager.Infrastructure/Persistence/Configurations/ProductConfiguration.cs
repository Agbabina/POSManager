
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using POSManager.Core.Entities;

namespace POSManager.Infrastructure.Persistence.Configurations;

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(p => p.Barcode)
            .HasMaxLength(100);

        builder.Property(p => p.PLU)
            .HasMaxLength(50);

        builder.Property(p => p.PurchasePrice)
            .HasPrecision(18, 2);

        builder.Property(p => p.SellingPrice)
            .HasPrecision(18, 2);

        builder.Property(p => p.QuantityInStock)
            .IsRequired();

        builder.Property(p => p.IsActive)
            .HasDefaultValue(true);

        builder.Property(p => p.IsQuickAccess)
            .HasDefaultValue(false);

        builder.HasIndex(p => p.Barcode)
            .IsUnique()
            .HasFilter("\"Barcode\" IS NOT NULL");

        builder.HasIndex(p => p.PLU)
            .IsUnique()
            .HasFilter("\"PLU\" IS NOT NULL");

        builder.HasIndex(p => p.Name);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint(
                "CK_Product_PurchasePrice",
                "\"PurchasePrice\" >= 0");

            t.HasCheckConstraint(
                "CK_Product_SellingPrice",
                "\"SellingPrice\" >= 0");

            t.HasCheckConstraint(
                "CK_Product_QuantityInStock",
                "\"QuantityInStock\" >= 0");
        });
    }
}
