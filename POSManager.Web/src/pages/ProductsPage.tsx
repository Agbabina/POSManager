import { useEffect, useState } from 'react'
import { CataloguePage } from './CataloguePage'
import { ScriptEditorPage } from './ScriptEditorPage'

type View = 'catalogue' | 'editor'

const STORAGE_KEY = 'posmanager.productsView'

function initialView(): View {
  try {
    return localStorage.getItem(STORAGE_KEY) === 'editor' ? 'editor' : 'catalogue'
  } catch {
    return 'catalogue'
  }
}

/** The Products page: browse the catalogue, or create products by typing PosScript. */
export function ProductsPage() {
  const [view, setView] = useState<View>(initialView)

  useEffect(() => {
    try {
      localStorage.setItem(STORAGE_KEY, view)
    } catch {
      // Storage can be blocked; the choice then lasts until the page is closed.
    }
  }, [view])

  return (
    <>
      <div className="subtabs" role="tablist" aria-label="Products views">
        <button role="tab" aria-selected={view === 'catalogue'} className={view === 'catalogue' ? 'active' : ''} onClick={() => setView('catalogue')}>
          Catalogue
        </button>
        <button role="tab" aria-selected={view === 'editor'} className={view === 'editor' ? 'active' : ''} onClick={() => setView('editor')}>
          Script editor
        </button>
      </div>
      {view === 'catalogue' ? <CataloguePage /> : <ScriptEditorPage />}
    </>
  )
}
