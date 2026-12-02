const money = new Intl.NumberFormat('en-NG', {
  style: 'currency',
  currency: 'NGN',
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
})

const wholeMoney = new Intl.NumberFormat('en-NG', {
  style: 'currency',
  currency: 'NGN',
  maximumFractionDigits: 0,
})

export const formatMoney = (value: number | null | undefined): string =>
  value === null || value === undefined ? '—' : money.format(value)

export const formatMoneyShort = (value: number): string => wholeMoney.format(value)

export const formatNumber = (value: number | null | undefined): string =>
  value === null || value === undefined ? '—' : value.toLocaleString('en-NG')

export function formatDateTime(value: string | null): string {
  if (!value) return 'Never'
  // The API sends UTC timestamps without a zone marker.
  const date = new Date(/[zZ]|[+-]\d\d:\d\d$/.test(value) ? value : `${value}Z`)
  return date.toLocaleString('en-NG', { dateStyle: 'medium', timeStyle: 'short' })
}

/** "2026-12-02" -> "2 Dec" */
export function formatDay(isoDay: string): string {
  const [year, month, day] = isoDay.split('-').map(Number)
  return new Date(year, month - 1, day).toLocaleDateString('en-NG', { day: 'numeric', month: 'short' })
}
