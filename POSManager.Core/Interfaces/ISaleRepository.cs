using POSManager.Core.Entities;

namespace POSManager.Core.Interfaces;

public interface ISaleRepository
{
    Task<Sale> CreateAsync(Sale sale);
    Task<List<Sale>> GetAllAsync(DateTime? from, DateTime? to);
    Task<Sale?> GetByIdAsync(int id);
    Task<Sale?> GetByReceiptNumberAsync(string receiptNumber);
}
