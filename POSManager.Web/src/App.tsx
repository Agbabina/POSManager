import { useEffect, useState } from 'react'
import { api, getApiUrl, setApiUrl } from './api'
import { DashboardPage } from './pages/DashboardPage'
import { ImportPage } from './pages/ImportPage'
import { ProductsPage } from './pages/ProductsPage'
import './App.css'

const TABS = [
  { id: 'dashboard', label: 'Dashboard' },
  { id: 'products', label: 'Products' },
  { id: 'import', label: 'Import' },
] as const

type TabId = (typeof TABS)[number]['id']

function tabFromHash(): TabId {
  const id = window.location.hash.replace('#', '')
  return TABS.some((tab) => tab.id === id) ? (id as TabId) : 'dashboard'
}

type Connection = 'checking' | 'online' | 'offline'

function App() {
  const [tab, setTab] = useState<TabId>(tabFromHash)
  const [apiUrl, setUrl] = useState(getApiUrl)
  const [editingUrl, setEditingUrl] = useState(false)
  const [draftUrl, setDraftUrl] = useState(apiUrl)
  const [connection, setConnection] = useState<Connection>('checking')

  useEffect(() => {
    const onHash = () => setTab(tabFromHash())
    window.addEventListener('hashchange', onHash)
    return () => window.removeEventListener('hashchange', onHash)
  }, [])

  useEffect(() => {
    let cancelled = false

    const check = () =>
      api.health().then(
        () => !cancelled && setConnection('online'),
        () => !cancelled && setConnection('offline'),
      )

    void check()
    const timer = window.setInterval(check, 15000)

    return () => {
      cancelled = true
      window.clearInterval(timer)
    }
  }, [apiUrl])

  const saveUrl = () => {
    setApiUrl(draftUrl)
    setConnection('checking')
    setUrl(getApiUrl())
    setEditingUrl(false)
  }

  return (
    <div className="shell">
      <header className="topbar">
        <div className="brand">POSManager</div>

        <nav className="tabs" aria-label="Main">
          {TABS.map((item) => (
            <a key={item.id} href={`#${item.id}`} className={tab === item.id ? 'tab active' : 'tab'}>
              {item.label}
            </a>
          ))}
        </nav>

        <div className="connection">
          <span className={`dot ${connection}`} aria-hidden="true" />
          {editingUrl ? (
            <form
              onSubmit={(event) => {
                event.preventDefault()
                saveUrl()
              }}
            >
              <input
                value={draftUrl}
                onChange={(event) => setDraftUrl(event.target.value)}
                aria-label="API address"
                autoFocus
              />
              <button className="btn small primary" type="submit">
                Save
              </button>
              <button className="btn small ghost" type="button" onClick={() => setEditingUrl(false)}>
                Cancel
              </button>
            </form>
          ) : (
            <button
              className="link"
              onClick={() => {
                setDraftUrl(apiUrl)
                setEditingUrl(true)
              }}
              title="Change the API address"
            >
              {connection === 'online' ? 'Connected' : connection === 'offline' ? 'API offline' : 'Connecting…'} · {apiUrl}
            </button>
          )}
        </div>
      </header>

      <main key={`${tab}-${apiUrl}`}>
        {tab === 'dashboard' && <DashboardPage />}
        {tab === 'products' && <ProductsPage />}
        {tab === 'import' && <ImportPage />}
      </main>
    </div>
  )
}

export default App
