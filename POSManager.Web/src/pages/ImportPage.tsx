import { useRef, useState } from 'react'
import type { DragEvent } from 'react'
import { api, downloads, messageOf } from '../api'
import type { ImportCommitResult, ImportPreview, ImportStatus, StockMode } from '../api'
import { formatMoney, formatNumber } from '../format'

const ACCEPTED = /\.(csv|tsv|txt|xlsx|xlsm|docx|pdf)$/i
const MAX_ROWS_SHOWN = 300

type Filter = 'All' | ImportStatus

export function ImportPage() {
  const inputRef = useRef<HTMLInputElement>(null)

  const [preview, setPreview] = useState<ImportPreview | null>(null)
  const [result, setResult] = useState<ImportCommitResult | null>(null)
  const [stockMode, setStockMode] = useState<StockMode>(1)
  const [filter, setFilter] = useState<Filter>('All')
  const [busy, setBusy] = useState<'preview' | 'commit' | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [dragging, setDragging] = useState(false)

  const importable = preview?.rows.filter((row) => row.status !== 'Error') ?? []
  const visibleRows = preview?.rows.filter((row) => filter === 'All' || row.status === filter) ?? []

  const reset = () => {
    setPreview(null)
    setResult(null)
    setError(null)
    setFilter('All')
    if (inputRef.current) inputRef.current.value = ''
  }

  const choose = async (file: File | undefined) => {
    if (!file) return
    setResult(null)
    setError(null)

    if (!ACCEPTED.test(file.name)) {
      setPreview(null)
      setError('Choose a .csv, .xlsx, .docx or .pdf file. Older .xls and .doc files must be re-saved in the newer format.')
      return
    }

    setBusy('preview')
    try {
      setPreview(await api.previewImport(file))
      setFilter('All')
    } catch (problem) {
      setPreview(null)
      setError(messageOf(problem))
    } finally {
      setBusy(null)
    }
  }

  const commit = async () => {
    if (!preview || importable.length === 0) return
    setBusy('commit')
    setError(null)
    try {
      setResult(await api.commitImport(importable, stockMode))
    } catch (problem) {
      setError(messageOf(problem))
    } finally {
      setBusy(null)
    }
  }

  const onDrop = (event: DragEvent<HTMLDivElement>) => {
    event.preventDefault()
    setDragging(false)
    void choose(event.dataTransfer.files[0])
  }

  // ------------------------------------------------------------ after import

  if (result) {
    const problems = result.results.filter((row) => row.outcome !== 'Created' && row.outcome !== 'Updated')
    return (
      <div className="page">
        <header className="page-head">
          <div>
            <h1>Import finished</h1>
            <p className="muted">Your product list has been updated.</p>
          </div>
          <button className="btn primary" onClick={reset}>
            Import another file
          </button>
        </header>

        <div className="grid-kpi">
          <Kpi label="Products created" value={formatNumber(result.created)} />
          <Kpi label="Products updated" value={formatNumber(result.updated)} />
          <Kpi label="Categories created" value={formatNumber(result.categoriesCreated)} />
          <Kpi label="Not imported" value={formatNumber(result.failed)} tone={result.failed > 0 ? 'warn' : undefined} />
        </div>

        {problems.length > 0 && (
          <div className="card">
            <h2>Rows that were not imported</h2>
            <div className="table-wrap">
              <table className="data">
                <thead>
                  <tr>
                    <th>Row</th>
                    <th>Product</th>
                    <th>Result</th>
                    <th>Reason</th>
                  </tr>
                </thead>
                <tbody>
                  {problems.map((row) => (
                    <tr key={`${row.rowNumber}-${row.outcome}`}>
                      <td>{row.rowNumber}</td>
                      <td>{row.name || '—'}</td>
                      <td>
                        <span className="pill err">{row.outcome}</span>
                      </td>
                      <td>{row.message}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        )}
      </div>
    )
  }

  // ---------------------------------------------------------------- the page

  return (
    <div className="page">
      <header className="page-head">
        <div>
          <h1>Import products</h1>
          <p className="muted">
            Upload a CSV, Excel, Word or PDF file. You will see exactly what will change before anything is saved.
          </p>
        </div>
        <a className="btn" href={downloads.importTemplate()}>
          Download template
        </a>
      </header>

      {error && <p className="alert err">{error}</p>}

      {!preview && (
        <div
          className={dragging ? 'dropzone dragging' : 'dropzone'}
          onDragOver={(event) => {
            event.preventDefault()
            setDragging(true)
          }}
          onDragLeave={() => setDragging(false)}
          onDrop={onDrop}
        >
          <p className="dropzone-title">{busy === 'preview' ? 'Reading your file…' : 'Drop a file here'}</p>
          <p className="muted">
            .csv · .xlsx · .docx (table) · .pdf (text-based table)
            <br />
            The first row must name the columns, for example Name, Barcode, Cost, Price, Stock, Category.
          </p>
          <button className="btn primary" onClick={() => inputRef.current?.click()} disabled={busy !== null}>
            Choose file
          </button>
          <input
            ref={inputRef}
            type="file"
            hidden
            accept=".csv,.tsv,.txt,.xlsx,.xlsm,.docx,.pdf"
            onChange={(event) => void choose(event.target.files?.[0])}
          />
        </div>
      )}

      {preview && (
        <>
          <div className="card">
            <div className="row between">
              <div>
                <h2>{preview.fileName}</h2>
                <p className="muted small">
                  {preview.format} file · {preview.summary.totalRows} rows read
                </p>
              </div>
              <button className="btn ghost" onClick={reset} disabled={busy !== null}>
                Choose a different file
              </button>
            </div>

            <div className="chips">
              {Object.entries(preview.columnMap).map(([field, header]) => (
                <span className="chip static" key={field}>
                  {field} ← “{header}”
                </span>
              ))}
            </div>

            {preview.warnings.map((warning) => (
              <p className="alert warn" key={warning}>
                {warning}
              </p>
            ))}
          </div>

          <div className="grid-kpi">
            <Kpi label="New products" value={formatNumber(preview.summary.newProducts)} tone="ok" />
            <Kpi label="Updates to existing" value={formatNumber(preview.summary.updates)} tone="info" />
            <Kpi label="New categories" value={formatNumber(preview.summary.newCategories)} />
            <Kpi label="Rows with problems" value={formatNumber(preview.summary.errors)} tone={preview.summary.errors > 0 ? 'err' : undefined} />
          </div>

          <div className="card">
            <div className="row between wrap">
              <div className="segmented" role="group" aria-label="Filter rows">
                {(['All', 'New', 'Update', 'Error'] as const).map((option) => (
                  <button key={option} className={filter === option ? 'active' : ''} onClick={() => setFilter(option)}>
                    {option === 'Error' ? 'Problems' : option}
                  </button>
                ))}
              </div>

              {preview.summary.updates > 0 && (
                <fieldset className="radio-group">
                  <legend>Stock for existing products</legend>
                  <label>
                    <input type="radio" checked={stockMode === 1} onChange={() => setStockMode(1)} />
                    Add to current stock
                  </label>
                  <label>
                    <input type="radio" checked={stockMode === 2} onChange={() => setStockMode(2)} />
                    Replace current stock
                  </label>
                </fieldset>
              )}
            </div>

            <div className="table-wrap">
              <table className="data">
                <thead>
                  <tr>
                    <th>Row</th>
                    <th>Status</th>
                    <th>Name</th>
                    <th>Barcode</th>
                    <th className="num">Cost</th>
                    <th className="num">Price</th>
                    <th className="num">Stock</th>
                    <th>Category</th>
                    <th>Notes</th>
                  </tr>
                </thead>
                <tbody>
                  {visibleRows.slice(0, MAX_ROWS_SHOWN).map((row) => (
                    <tr key={row.rowNumber} className={row.status === 'Error' ? 'row-error' : undefined}>
                      <td>{row.rowNumber}</td>
                      <td>
                        <span className={`pill ${statusClass(row.status)}`}>{row.status}</span>
                      </td>
                      <td>{row.name || '—'}</td>
                      <td>{row.barcode ?? '—'}</td>
                      <td className="num">{formatMoney(row.purchasePrice)}</td>
                      <td className="num">{formatMoney(row.sellingPrice)}</td>
                      <td className="num">{formatNumber(row.quantityInStock)}</td>
                      <td>{row.categoryName}</td>
                      <td>
                        {row.errors.length > 0 ? (
                          <ul className="inline-errors">
                            {row.errors.map((message) => (
                              <li key={message}>{message}</li>
                            ))}
                          </ul>
                        ) : row.status === 'Update' ? (
                          <span className="muted small">Updates “{row.matchedProduct}”</span>
                        ) : null}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>

            {visibleRows.length > MAX_ROWS_SHOWN && (
              <p className="muted small">
                Showing the first {MAX_ROWS_SHOWN} of {visibleRows.length} rows. All valid rows are still imported.
              </p>
            )}
            {visibleRows.length === 0 && <p className="muted">No rows match this filter.</p>}
          </div>

          <div className="sticky-actions">
            <span className="muted">
              {importable.length} row{importable.length === 1 ? '' : 's'} ready to import
              {preview.summary.errors > 0 && ` · ${preview.summary.errors} with problems will be skipped`}
            </span>
            <button className="btn primary" onClick={() => void commit()} disabled={busy !== null || importable.length === 0}>
              {busy === 'commit' ? 'Importing…' : `Import ${importable.length} row${importable.length === 1 ? '' : 's'}`}
            </button>
          </div>
        </>
      )}
    </div>
  )
}

function statusClass(status: ImportStatus): string {
  if (status === 'New') return 'ok'
  if (status === 'Update') return 'info'
  return 'err'
}

function Kpi({ label, value, tone }: { label: string; value: string; tone?: 'ok' | 'info' | 'warn' | 'err' }) {
  return (
    <div className={tone ? `kpi ${tone}` : 'kpi'}>
      <span className="kpi-label">{label}</span>
      <strong className="kpi-value">{value}</strong>
    </div>
  )
}
