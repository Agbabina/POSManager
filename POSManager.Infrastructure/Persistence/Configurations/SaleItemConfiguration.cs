using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using POSManager.Core.Entities;

namespace POSManager.Infrastructure.Persistence.Configurations;

public class SaleItemConfiguration : IEntityTypeConfiguration<SaleItem>
{
    public void Configure(EntityTypeBuilder<SaleItem> builder)
    {
        builder.HasKey(i => i.Id);
        builder.Property(i => i.ProductName).IsRequired().HasMaxLength(200);
        builder.Property(i => i.Barcode).HasMaxLength(100);
        builder.Property(i => i.UnitPrice).HasPrecision(18, 2);
        builder.Property(i => i.UnitCost).HasPrecision(18, 2);
        builder.Property(i => i.LineTotal).HasPrecision(18, 2);
        builder.HasOne(i => i.Product).WithMany()
            .HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(i => i.SaleId);
        builder.HasIndex(i => i.ProductId);
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_SaleItem_Quantity", "\"Quantity\" > 0");
            t.HasCheckConstraint("CK_SaleItem_UnitPrice", "\"UnitPrice\" >= 0");
            t.HasCheckConstraint("CK_SaleItem_UnitCost", "\"UnitCost\" >= 0");
            t.HasCheckConstraint("CK_SaleItem_LineTotal", "\"LineTotal\" >= 0");
        });
    }
}
