using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using POSManager.Core.Entities;

namespace POSManager.Infrastructure.Persistence.Configurations;

public class SaleConfiguration : IEntityTypeConfiguration<Sale>
{
    public void Configure(EntityTypeBuilder<Sale> builder)
    {
        builder.HasKey(s => s.Id);
        builder.Property(s => s.ReceiptNumber).IsRequired().HasMaxLength(40);
        builder.Property(s => s.Subtotal).HasPrecision(18, 2);
        builder.Property(s => s.DiscountAmount).HasPrecision(18, 2);
        builder.Property(s => s.TotalAmount).HasPrecision(18, 2);
        builder.Property(s => s.AmountPaid).HasPrecision(18, 2);
        builder.Property(s => s.Change).HasPrecision(18, 2);
        builder.HasIndex(s => s.ReceiptNumber).IsUnique();
        builder.HasIndex(s => s.SoldAt);
        builder.HasMany(s => s.Items).WithOne(i => i.Sale)
            .HasForeignKey(i => i.SaleId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(s => s.Payments).WithOne(p => p.Sale)
            .HasForeignKey(p => p.SaleId).OnDelete(DeleteBehavior.Cascade);
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Sale_Subtotal", "\"Subtotal\" >= 0");
            t.HasCheckConstraint("CK_Sale_Discount", "\"DiscountAmount\" >= 0");
            t.HasCheckConstraint("CK_Sale_Total", "\"TotalAmount\" >= 0");
            t.HasCheckConstraint("CK_Sale_AmountPaid", "\"AmountPaid\" >= 0");
            t.HasCheckConstraint("CK_Sale_Change", "\"Change\" >= 0");
        });
    }
}
