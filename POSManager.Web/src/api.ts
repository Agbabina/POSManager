// Typed client for the POSManager API. Property names match the API's camelCase JSON.

export interface Product {
  id: number
  name: string
  barcode: string | null
  plu: string | null
  purchasePrice: number
  sellingPrice: number
  quantityInStock: number
  categoryId: number
  categoryName: string
  isActive: boolean
  isQuickAccess: boolean
}

export interface Category {
  id: number
  name: string
  description: string | null
}

export interface LowStockProduct {
  productId: number
  productName: string
  barcode: string | null
  quantityInStock: number
  threshold: number
}

export interface DailySalesPoint {
  date: string
  saleCount: number
  revenue: number
  profit: number
}

export interface TopProductPoint {
  productId: number
  productName: string
  unitsSold: number
  revenue: number
  profit: number
}

export interface PaymentMixPoint {
  method: string
  amount: number
}

export interface SalesSummary {
  from: string
  to: string
  saleCount: number
  unitsSold: number
  revenue: number
  discounts: number
  costOfGoods: number
  grossProfit: number
  averageSale: number
  daily: DailySalesPoint[]
  topProducts: TopProductPoint[]
  paymentMix: PaymentMixPoint[]
}

export interface CategoryValuePoint {
  category: string
  productCount: number
  units: number
  costValue: number
  retailValue: number
}

export interface InventoryValuation {
  activeProducts: number
  outOfStock: number
  units: number
  costValue: number
  retailValue: number
  potentialProfit: number
  categories: CategoryValuePoint[]
  topProducts: { productId: number; productName: string; units: number; retailValue: number }[]
}

export type ImportStatus = 'New' | 'Update' | 'Error'

export interface ImportPreviewRow {
  rowNumber: number
  name: string
  barcode: string | null
  plu: string | null
  purchasePrice: number | null
  sellingPrice: number | null
  quantityInStock: number | null
  categoryName: string
  isQuickAccess: boolean | null
  status: ImportStatus
  matchedProduct: string | null
  errors: string[]
}

export interface ImportPreview {
  fileName: string
  format: string
  columnMap: Record<string, string>
  rows: ImportPreviewRow[]
  summary: {
    totalRows: number
    newProducts: number
    updates: number
    errors: number
    newCategories: number
  }
  warnings: string[]
}

/** 1 = add imported stock to current stock, 2 = replace current stock. */
export type StockMode = 1 | 2

export interface ImportCommitResult {
  created: number
  updated: number
  failed: number
  categoriesCreated: number
  results: { rowNumber: number; name: string; outcome: string; message: string | null }[]
}

export interface ScriptDiagnostic {
  line: number
  column: number
  length: number
  severity: 'error' | 'warning'
  message: string
}

export interface ScriptValidation {
  valid: boolean
  statementCount: number
  diagnostics: ScriptDiagnostic[]
}

export interface ScriptRunResult {
  success: boolean
  dryRun: boolean
  diagnostics: ScriptDiagnostic[]
  results: { line: number; statement: string; outcome: string; message: string | null }[]
  succeeded: number
  failed: number
  notRun: number
}

export interface Project {
  id: number
  name: string
  source: string
  createdAt: string
  updatedAt: string
  lastRunAt: string | null
}

// ------------------------------------------------------------------ plumbing

const DEFAULT_URL: string = import.meta.env.VITE_API_URL ?? 'http://localhost:5080'
const STORAGE_KEY = 'posmanager.apiUrl'

export function getApiUrl(): string {
  try {
    return localStorage.getItem(STORAGE_KEY) || DEFAULT_URL
  } catch {
    return DEFAULT_URL
  }
}

export function setApiUrl(value: string): void {
  const cleaned = value.trim().replace(/\/+$/, '')
  try {
    localStorage.setItem(STORAGE_KEY, cleaned || DEFAULT_URL)
  } catch {
    // Storage can be blocked; the address then lasts until the page is closed.
  }
}

export class ApiError extends Error {
  status: number

  constructor(message: string, status: number) {
    super(message)
    this.name = 'ApiError'
    this.status = status
  }
}

export function messageOf(error: unknown): string {
  if (error instanceof Error) return error.message
  return 'Something went wrong.'
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  let response: Response
  try {
    response = await fetch(`${getApiUrl()}${path}`, init)
  } catch {
    throw new ApiError(
      'Cannot reach the POSManager API. Check that it is running and that the address in the top bar is right.',
      0,
    )
  }

  if (!response.ok) {
    let message = `The API returned an error (${response.status}).`
    try {
      const body = (await response.json()) as { message?: string; title?: string }
      message = body.message ?? body.title ?? message
    } catch {
      // Not JSON; keep the generic message.
    }
    throw new ApiError(message, response.status)
  }

  if (response.status === 204) return undefined as T
  return (await response.json()) as T
}

function post<T>(path: string, body: unknown): Promise<T> {
  return request<T>(path, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  })
}

// ----------------------------------------------------------------- endpoints

export const api = {
  health: () => request<{ status: string }>('/health'),

  products: () => request<Product[]>('/api/Product'),
  categories: () => request<Category[]>('/api/Category'),
  lowStock: (threshold = 5) => request<LowStockProduct[]>(`/api/Inventory/low-stock?threshold=${threshold}`),

  salesSummary: (from: Date, to: Date) => {
    const offset = -new Date().getTimezoneOffset()
    const query = new URLSearchParams({
      from: from.toISOString(),
      to: to.toISOString(),
      offsetMinutes: String(offset),
    })
    return request<SalesSummary>(`/api/Report/sales-summary?${query.toString()}`)
  },
  inventoryValuation: () => request<InventoryValuation>('/api/Report/inventory-valuation'),

  previewImport: (file: File) => {
    const form = new FormData()
    form.append('file', file)
    return request<ImportPreview>('/api/Import/preview', { method: 'POST', body: form })
  },
  commitImport: (rows: ImportPreviewRow[], stockMode: StockMode) =>
    post<ImportCommitResult>('/api/Import/commit', {
      stockMode,
      rows: rows.map((row) => ({
        rowNumber: row.rowNumber,
        name: row.name,
        barcode: row.barcode,
        plu: row.plu,
        purchasePrice: row.purchasePrice,
        sellingPrice: row.sellingPrice,
        quantityInStock: row.quantityInStock,
        categoryName: row.categoryName,
        isQuickAccess: row.isQuickAccess,
      })),
    }),

  validateScript: (source: string) => post<ScriptValidation>('/api/Script/validate', { source }),
  runScript: (source: string, dryRun: boolean) => post<ScriptRunResult>('/api/Script/run', { source, dryRun }),

  projects: () => request<Project[]>('/api/Project'),
  createProject: (name: string, source: string) => post<Project>('/api/Project', { name, source }),
  updateProject: (id: number, name: string, source: string) =>
    request<Project>(`/api/Project/${id}`, {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ name, source }),
    }),
  deleteProject: (id: number) => request<void>(`/api/Project/${id}`, { method: 'DELETE' }),
  runProject: (id: number, dryRun: boolean) =>
    request<ScriptRunResult>(`/api/Project/${id}/run?dryRun=${dryRun}`, { method: 'POST' }),
}

export const downloads = {
  products: () => `${getApiUrl()}/api/Export/products`,
  sales: () => `${getApiUrl()}/api/Export/sales`,
  importTemplate: () => `${getApiUrl()}/api/Export/import-template`,
}
