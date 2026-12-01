using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using POSManager.Core.Entities;

namespace POSManager.Infrastructure.Persistence.Configurations;

public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Method).HasConversion<int>().IsRequired();
        builder.Property(p => p.Amount).HasPrecision(18, 2);
        builder.Property(p => p.Reference).HasMaxLength(150);
        builder.HasIndex(p => p.SaleId);
        builder.ToTable(t => t.HasCheckConstraint(
            "CK_Payment_Amount", "\"Amount\" > 0"));
    }
}
