import { useState } from 'react'
import { api, downloads } from '../api'
import type { DailySalesPoint } from '../api'
import { formatDay, formatMoney, formatMoneyShort, formatNumber } from '../format'
import { useApi } from '../useApi'

const RANGES = [
  { label: 'Today', days: 1 },
  { label: '7 days', days: 7 },
  { label: '30 days', days: 30 },
] as const

function rangeFor(days: number): { from: Date; to: Date } {
  const start = new Date()
  start.setHours(0, 0, 0, 0)
  start.setDate(start.getDate() - (days - 1))
  const end = new Date()
  end.setHours(0, 0, 0, 0)
  end.setDate(end.getDate() + 1)
  return { from: start, to: end }
}

export function DashboardPage() {
  const [days, setDays] = useState<number>(7)

  const summary = useApi(() => {
    const { from, to } = rangeFor(days)
    return api.salesSummary(from, to)
  }, [days])
  const valuation = useApi(() => api.inventoryValuation())

  const data = summary.data

  return (
    <div className="page">
      <header className="page-head">
        <div>
          <h1>Dashboard</h1>
          <p className="muted">How the shop is doing, from your own sales and stock records.</p>
        </div>
        <div className="row">
          <div className="segmented" role="group" aria-label="Date range">
            {RANGES.map((range) => (
              <button key={range.days} className={days === range.days ? 'active' : ''} onClick={() => setDays(range.days)}>
                {range.label}
              </button>
            ))}
          </div>
          <a className="btn" href={downloads.sales()}>
            Export sales
          </a>
        </div>
      </header>

      {summary.error && (
        <p className="alert err">
          {summary.error}{' '}
          <button className="link" onClick={summary.reload}>
            Try again
          </button>
        </p>
      )}

      {data && (
        <>
          <div className="grid-kpi">
            <Kpi label="Revenue" value={formatMoney(data.revenue)} />
            <Kpi label="Gross profit" value={formatMoney(data.grossProfit)} tone="ok" />
            <Kpi label="Sales" value={formatNumber(data.saleCount)} sub={`${formatNumber(data.unitsSold)} items sold`} />
            <Kpi label="Average sale" value={formatMoney(data.averageSale)} sub={`Discounts given: ${formatMoney(data.discounts)}`} />
          </div>

          <div className="card">
            <h2>Revenue by day</h2>
            <DailyChart points={data.daily} />
          </div>

          <div className="two-col">
            <div className="card">
              <h2>Best sellers</h2>
              {data.topProducts.length === 0 ? (
                <p className="muted">No sales in this period.</p>
              ) : (
                <div className="table-wrap">
                  <table className="data">
                    <thead>
                      <tr>
                        <th>Product</th>
                        <th className="num">Sold</th>
                        <th className="num">Revenue</th>
                        <th className="num">Profit</th>
                      </tr>
                    </thead>
                    <tbody>
                      {data.topProducts.map((product) => (
                        <tr key={product.productId}>
                          <td>{product.productName}</td>
                          <td className="num">{formatNumber(product.unitsSold)}</td>
                          <td className="num">{formatMoney(product.revenue)}</td>
                          <td className="num">{formatMoney(product.profit)}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </div>

            <div className="card">
              <h2>How customers paid</h2>
              {data.paymentMix.length === 0 ? (
                <p className="muted">No payments in this period.</p>
              ) : (
                <ul className="bars">
                  {data.paymentMix.map((payment) => {
                    const total = data.paymentMix.reduce((sum, p) => sum + p.amount, 0)
                    const share = total === 0 ? 0 : (payment.amount / total) * 100
                    return (
                      <li key={payment.method}>
                        <div className="row between">
                          <span>{payment.method}</span>
                          <span className="muted">
                            {formatMoney(payment.amount)} · {share.toFixed(0)}%
                          </span>
                        </div>
                        <div className="bar">
                          <div className="bar-fill" style={{ width: `${share}%` }} />
                        </div>
                      </li>
                    )
                  })}
                </ul>
              )}
            </div>
          </div>
        </>
      )}

      {!data && !summary.error && <p className="muted">Loading…</p>}

      <div className="card">
        <div className="row between">
          <h2>Stock on hand</h2>
          <a className="btn" href={downloads.products()}>
            Export products
          </a>
        </div>
        {valuation.error && <p className="alert err">{valuation.error}</p>}
        {valuation.data && (
          <>
            <div className="grid-kpi">
              <Kpi label="Active products" value={formatNumber(valuation.data.activeProducts)} sub={`${formatNumber(valuation.data.outOfStock)} out of stock`} />
              <Kpi label="Units in stock" value={formatNumber(valuation.data.units)} />
              <Kpi label="Value at cost" value={formatMoney(valuation.data.costValue)} />
              <Kpi label="Value at selling price" value={formatMoney(valuation.data.retailValue)} sub={`Potential profit ${formatMoney(valuation.data.potentialProfit)}`} />
            </div>
            <div className="table-wrap">
              <table className="data">
                <thead>
                  <tr>
                    <th>Category</th>
                    <th className="num">Products</th>
                    <th className="num">Units</th>
                    <th className="num">At cost</th>
                    <th className="num">At selling price</th>
                  </tr>
                </thead>
                <tbody>
                  {valuation.data.categories.map((category) => (
                    <tr key={category.category}>
                      <td>{category.category}</td>
                      <td className="num">{formatNumber(category.productCount)}</td>
                      <td className="num">{formatNumber(category.units)}</td>
                      <td className="num">{formatMoney(category.costValue)}</td>
                      <td className="num">{formatMoney(category.retailValue)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </>
        )}
      </div>
    </div>
  )
}

function Kpi({ label, value, sub, tone }: { label: string; value: string; sub?: string; tone?: 'ok' }) {
  return (
    <div className={tone ? `kpi ${tone}` : 'kpi'}>
      <span className="kpi-label">{label}</span>
      <strong className="kpi-value">{value}</strong>
      {sub && <span className="kpi-sub">{sub}</span>}
    </div>
  )
}

function DailyChart({ points }: { points: DailySalesPoint[] }) {
  if (points.length === 0 || points.every((p) => p.revenue === 0)) {
    return <p className="muted">No sales in this period yet.</p>
  }

  const max = Math.max(...points.map((p) => p.revenue))
  const labelEvery = Math.ceil(points.length / 10)

  return (
    <div className="chart" role="img" aria-label="Daily revenue bar chart">
      <div className="chart-max muted small">{formatMoneyShort(max)}</div>
      <div className="chart-bars">
        {points.map((point, index) => (
          <div className="chart-col" key={point.date} title={`${formatDay(point.date)}: ${formatMoney(point.revenue)} from ${point.saleCount} sale(s)`}>
            <div className="chart-bar" style={{ height: `${Math.max(2, (point.revenue / max) * 100)}%` }} />
            <span className="chart-label small muted">{index % labelEvery === 0 ? formatDay(point.date) : ''}</span>
          </div>
        ))}
      </div>
    </div>
  )
}
