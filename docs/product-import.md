# POSManager Product Import

The Product Import Centre is available from the desktop sidebar under **Import products**.

## Supported formats
- CSV (.csv)
- Excel (.xls, .xlsx)
- Word (.docx) — the first table is treated as the product table
- PDF (.pdf) — extracted text must contain a delimited header and rows
- Plain text (.txt) — pipe, tab, or semicolon-delimited rows
- POSManager custom format (.posm) — JSON using the sample below

Imports always run through preview first. Preview does not create products. Confirm creates valid rows, creates missing categories, records opening stock movements through the existing ProductService, and skips invalid or duplicate rows.

## POSM format
The root can be an array or an object containing a products array.

```json
{
  "products": [
    {
      "name": "Coca-Cola 50cl",
      "barcode": "1234567890123",
      "plu": "DRK-001",
      "purchasePrice": 600,
      "sellingPrice": 800,
      "quantityInStock": 50,
      "category": "Drinks",
      "isQuickAccess": true
    }
  ]
}
```

Required: name and sellingPrice. Purchase price and quantity default to zero. Category defaults to General.

## Column aliases
- Name: name, product, product name, item, description
- Barcode: barcode, bar code, ean
- PLU: plu, code
- Selling price: sellingPrice, selling price, price, retail price, unit price
- Purchase price: purchasePrice, purchase price, costPrice, cost price, cost
- Quantity: quantityInStock, quantity, stock, qty, opening stock
- Category: category, categoryName, group

## Safety
- Maximum upload size: 15 MB.
- Invalid rows are excluded from confirmation.
- Existing barcodes and PLUs are checked again at confirmation.
- Import history is stored in POSManager.Api/ImportData/import-history.json.
- Rollback deactivates products created by that batch. It does not delete sales history or reverse any sales.
- Checkout, cart, payment and receipt code paths are not modified by the import feature.
