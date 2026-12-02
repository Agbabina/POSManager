import { useMemo, useState } from 'react'
import { api } from '../api'
import { formatMoney, formatNumber } from '../format'
import { useApi } from '../useApi'

type Sort = 'name' | 'stock' | 'price'

export function CataloguePage() {
  const products = useApi(() => api.products())
  const [search, setSearch] = useState('')
  const [category, setCategory] = useState('All')
  const [lowOnly, setLowOnly] = useState(false)
  const [threshold, setThreshold] = useState(5)
  const [sort, setSort] = useState<Sort>('name')

  const categories = useMemo(() => {
    const names = new Set((products.data ?? []).map((product) => product.categoryName))
    return ['All', ...[...names].sort((a, b) => a.localeCompare(b))]
  }, [products.data])

  const rows = useMemo(() => {
    const term = search.trim().toLowerCase()

    return (products.data ?? [])
      .filter((product) => product.isActive)
      .filter((product) => category === 'All' || product.categoryName === category)
      .filter((product) => !lowOnly || product.quantityInStock <= threshold)
      .filter(
        (product) =>
          term === '' ||
          product.name.toLowerCase().includes(term) ||
          (product.barcode ?? '').toLowerCase().includes(term) ||
          (product.plu ?? '').toLowerCase().includes(term),
      )
      .sort((a, b) => {
        if (sort === 'stock') return a.quantityInStock - b.quantityInStock
        if (sort === 'price') return b.sellingPrice - a.sellingPrice
        return a.name.localeCompare(b.name)
      })
  }, [products.data, search, category, lowOnly, threshold, sort])

  const lowCount = (products.data ?? []).filter((p) => p.isActive && p.quantityInStock <= threshold).length

  return (
    <div className="page">
      <header className="page-head">
        <div>
          <h1>Products</h1>
          <p className="muted">Search your catalogue and spot what needs restocking. To create products by typing, open the Script editor tab.</p>
        </div>
        <button className="btn" onClick={products.reload}>
          Refresh
        </button>
      </header>

      {products.error && <p className="alert err">{products.error}</p>}

      <div className="card">
        <div className="filters">
          <label className="field grow">
            <span>Search</span>
            <input value={search} onChange={(event) => setSearch(event.target.value)} placeholder="Name, barcode or PLU" />
          </label>
          <label className="field">
            <span>Category</span>
            <select value={category} onChange={(event) => setCategory(event.target.value)}>
              {categories.map((name) => (
                <option key={name}>{name}</option>
              ))}
            </select>
          </label>
          <label className="field">
            <span>Sort by</span>
            <select value={sort} onChange={(event) => setSort(event.target.value as Sort)}>
              <option value="name">Name</option>
              <option value="stock">Lowest stock first</option>
              <option value="price">Highest price first</option>
            </select>
          </label>
          <label className="field narrow">
            <span>Low stock at</span>
            <input
              type="number"
              min={0}
              value={threshold}
              onChange={(event) => setThreshold(Math.max(0, Number(event.target.value) || 0))}
            />
          </label>
          <label className="check">
            <input type="checkbox" checked={lowOnly} onChange={(event) => setLowOnly(event.target.checked)} />
            Low stock only ({lowCount})
          </label>
        </div>

        {products.data === null && !products.error && <p className="muted">Loading…</p>}

        {products.data && (
          <div className="table-wrap">
            <table className="data">
              <thead>
                <tr>
                  <th>Name</th>
                  <th>Barcode</th>
                  <th>Category</th>
                  <th className="num">Cost</th>
                  <th className="num">Price</th>
                  <th className="num">Stock</th>
                </tr>
              </thead>
              <tbody>
                {rows.map((product) => (
                  <tr key={product.id}>
                    <td>
                      {product.name}
                      {product.isQuickAccess && <span className="pill info tight">Quick</span>}
                    </td>
                    <td>{product.barcode ?? '—'}</td>
                    <td>{product.categoryName}</td>
                    <td className="num">{formatMoney(product.purchasePrice)}</td>
                    <td className="num">{formatMoney(product.sellingPrice)}</td>
                    <td className="num">
                      <span className={product.quantityInStock === 0 ? 'pill err' : product.quantityInStock <= threshold ? 'pill warn' : ''}>
                        {formatNumber(product.quantityInStock)}
                      </span>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
            {rows.length === 0 && <p className="muted">No products match.</p>}
          </div>
        )}
      </div>
    </div>
  )
}
