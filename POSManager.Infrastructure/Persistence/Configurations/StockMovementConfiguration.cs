using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using POSManager.Core.Entities;

namespace POSManager.Infrastructure.Persistence.Configurations;

public class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Type).HasConversion<int>().IsRequired();
        builder.Property(m => m.Note).HasMaxLength(500);
        builder.HasOne(m => m.Product).WithMany()
            .HasForeignKey(m => m.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(m => m.ProductId);
        builder.HasIndex(m => m.CreatedAt);
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_StockMovement_QuantityChange", "\"QuantityChange\" <> 0");
            t.HasCheckConstraint("CK_StockMovement_PreviousQuantity", "\"PreviousQuantity\" >= 0");
            t.HasCheckConstraint("CK_StockMovement_NewQuantity", "\"NewQuantity\" >= 0");
        });
    }
}
