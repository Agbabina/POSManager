import { useEffect, useState } from 'react'
import { api, messageOf } from '../api'
import type { ScriptRunResult, ScriptValidation } from '../api'
import { CodeEditor } from '../components/CodeEditor'
import type { JumpTarget } from '../components/CodeEditor'
import { formatDateTime } from '../format'
import { REFERENCE, SAMPLE_SCRIPT, SNIPPETS } from '../posscript'
import { useApi } from '../useApi'

const DEFAULT_NAME = 'New product script'

type Busy = 'save' | 'dry' | 'run' | 'delete' | null

export function ScriptEditorPage() {
  const projects = useApi(() => api.projects())

  const [selectedId, setSelectedId] = useState<number | null>(null)
  const [name, setName] = useState(DEFAULT_NAME)
  const [source, setSource] = useState(SAMPLE_SCRIPT)
  const [savedName, setSavedName] = useState('')
  const [savedSource, setSavedSource] = useState('')

  const [validation, setValidation] = useState<ScriptValidation | null>(null)
  const [runResult, setRunResult] = useState<ScriptRunResult | null>(null)
  const [busy, setBusy] = useState<Busy>(null)
  const [notice, setNotice] = useState<{ kind: 'ok' | 'err'; text: string } | null>(null)
  const [jumpTo, setJumpTo] = useState<JumpTarget | null>(null)
  const [showHelp, setShowHelp] = useState(false)

  const hasUnsaved =
    selectedId === null
      ? source !== SAMPLE_SCRIPT || name !== DEFAULT_NAME
      : name !== savedName || source !== savedSource

  // Check the script with the API shortly after typing stops.
  useEffect(() => {
    let cancelled = false
    const timer = window.setTimeout(() => {
      api.validateScript(source).then(
        (result) => {
          if (!cancelled) setValidation(result)
        },
        () => {
          if (!cancelled) setValidation(null)
        },
      )
    }, 350)

    return () => {
      cancelled = true
      window.clearTimeout(timer)
    }
  }, [source])

  const diagnostics = validation?.diagnostics ?? []
  const errorCount = diagnostics.filter((d) => d.severity === 'error').length
  const warningCount = diagnostics.length - errorCount

  const confirmDiscard = () =>
    !hasUnsaved || window.confirm('You have unsaved changes in this script. Discard them?')

  const newProject = () => {
    if (!confirmDiscard()) return
    setSelectedId(null)
    setName(DEFAULT_NAME)
    setSource(SAMPLE_SCRIPT)
    setSavedName('')
    setSavedSource('')
    setRunResult(null)
    setNotice(null)
  }

  const openProject = (id: number) => {
    const project = projects.data?.find((p) => p.id === id)
    if (!project || id === selectedId || !confirmDiscard()) return
    setSelectedId(project.id)
    setName(project.name)
    setSource(project.source)
    setSavedName(project.name)
    setSavedSource(project.source)
    setRunResult(null)
    setNotice(null)
  }

  const save = async () => {
    setBusy('save')
    setNotice(null)
    try {
      const saved =
        selectedId === null ? await api.createProject(name, source) : await api.updateProject(selectedId, name, source)
      setSelectedId(saved.id)
      setName(saved.name)
      setSavedName(saved.name)
      setSavedSource(saved.source)
      projects.reload()
      setNotice({ kind: 'ok', text: 'Script saved.' })
    } catch (error) {
      setNotice({ kind: 'err', text: messageOf(error) })
    } finally {
      setBusy(null)
    }
  }

  const run = async (dryRun: boolean) => {
    if (errorCount > 0) {
      setNotice({ kind: 'err', text: 'Fix the errors marked in the editor before running.' })
      return
    }
    if (
      !dryRun &&
      !window.confirm('Apply this script to your real products and stock? Do a dry run first if you are unsure.')
    )
      return

    setBusy(dryRun ? 'dry' : 'run')
    setNotice(null)
    try {
      // A saved, unchanged project is run by id so its "last run" time is recorded.
      const result =
        selectedId !== null && !hasUnsaved
          ? await api.runProject(selectedId, dryRun)
          : await api.runScript(source, dryRun)
      setRunResult(result)
    } catch (error) {
      setNotice({ kind: 'err', text: messageOf(error) })
    } finally {
      setBusy(null)
    }
  }

  const remove = async () => {
    if (selectedId === null) return
    if (!window.confirm(`Delete the script "${savedName}"? Products it created are not removed.`)) return
    setBusy('delete')
    try {
      await api.deleteProject(selectedId)
      projects.reload()
      setSelectedId(null)
      setName(DEFAULT_NAME)
      setSource(SAMPLE_SCRIPT)
      setSavedName('')
      setSavedSource('')
      setRunResult(null)
    } catch (error) {
      setNotice({ kind: 'err', text: messageOf(error) })
    } finally {
      setBusy(null)
    }
  }

  const insertSnippet = (text: string) => {
    setSource((current) => `${current.replace(/\s+$/, '')}\n${text}\n`)
  }

  const shortcut = (action: 'save' | 'run') => {
    if (busy) return
    if (action === 'save') void save()
    else void run(true)
  }

  return (
    <div className="page">
      <header className="page-head">
        <div>
          <h1>Product scripts</h1>
          <p className="muted">
            Write products in PosScript, POSManager's own language: create products and categories, adjust stock and change prices in one go.
          </p>
        </div>
        <button className="btn" onClick={newProject}>
          New script
        </button>
      </header>

      <div className="split">
        <aside className="card side">
          <h2>Saved scripts</h2>
          {projects.error && <p className="alert err">{projects.error}</p>}
          {!projects.error && projects.data === null && <p className="muted">Loading…</p>}
          {projects.data?.length === 0 && <p className="muted">Nothing saved yet. Write a script and press Save.</p>}
          <ul className="list">
            {projects.data?.map((project) => (
              <li key={project.id}>
                <button
                  className={project.id === selectedId ? 'list-item active' : 'list-item'}
                  onClick={() => openProject(project.id)}
                >
                  <strong>{project.name}</strong>
                  <span className="muted small">
                    Edited {formatDateTime(project.updatedAt)}
                    <br />
                    Last run: {formatDateTime(project.lastRunAt)}
                  </span>
                </button>
              </li>
            ))}
          </ul>
        </aside>

        <section className="card editor-card">
          <div className="editor-top">
            <label className="field grow">
              <span>Script name</span>
              <input value={name} onChange={(event) => setName(event.target.value)} maxLength={120} />
            </label>
            <div className="btn-row">
              <button className="btn primary" onClick={() => void save()} disabled={busy !== null}>
                {busy === 'save' ? 'Saving…' : 'Save'}
              </button>
              <button className="btn" onClick={() => void run(true)} disabled={busy !== null}>
                {busy === 'dry' ? 'Checking…' : 'Dry run'}
              </button>
              <button className="btn warn" onClick={() => void run(false)} disabled={busy !== null}>
                {busy === 'run' ? 'Running…' : 'Run for real'}
              </button>
              {selectedId !== null && (
                <button className="btn ghost danger" onClick={() => void remove()} disabled={busy !== null}>
                  Delete
                </button>
              )}
            </div>
          </div>

          <div className="snippets">
            <span className="muted small">Insert:</span>
            {SNIPPETS.map((snippet) => (
              <button key={snippet.label} className="chip" onClick={() => insertSnippet(snippet.text)}>
                {snippet.label}
              </button>
            ))}
            <button className="chip ghost" onClick={() => setShowHelp((value) => !value)}>
              {showHelp ? 'Hide' : 'Show'} language guide
            </button>
          </div>

          {showHelp && (
            <div className="help">
              <p className="muted small">
                One command per line. Put text with spaces in "quotes". Lines starting with # are comments.
              </p>
              <dl>
                {REFERENCE.map((entry) => (
                  <div key={entry.syntax}>
                    <dt>
                      <code>{entry.syntax}</code>
                    </dt>
                    <dd>{entry.description}</dd>
                  </div>
                ))}
              </dl>
            </div>
          )}

          <CodeEditor
            value={source}
            onChange={setSource}
            diagnostics={diagnostics}
            onShortcut={shortcut}
            jumpTo={jumpTo}
          />

          <div className="editor-status">
            {validation === null ? (
              <span className="muted small">Live checking is unavailable until the API is reachable.</span>
            ) : errorCount === 0 ? (
              <span className="pill ok">
                {validation.statementCount} command{validation.statementCount === 1 ? '' : 's'} ready
              </span>
            ) : (
              <span className="pill err">
                {errorCount} error{errorCount === 1 ? '' : 's'}
              </span>
            )}
            {warningCount > 0 && (
              <span className="pill warn">
                {warningCount} warning{warningCount === 1 ? '' : 's'}
              </span>
            )}
            {hasUnsaved && <span className="pill info">Unsaved changes</span>}
            <span className="muted small grow-right">Ctrl+S save · Ctrl+Enter dry run · Esc then Tab leaves the editor</span>
          </div>

          {notice && <p className={`alert ${notice.kind}`}>{notice.text}</p>}

          {diagnostics.length > 0 && (
            <ul className="diagnostics">
              {diagnostics.map((diagnostic, index) => (
                <li key={index}>
                  <button
                    className={`diag ${diagnostic.severity}`}
                    onClick={() => setJumpTo({ line: diagnostic.line, tick: Date.now() })}
                  >
                    <span className="diag-where">Line {diagnostic.line}</span>
                    {diagnostic.message}
                  </button>
                </li>
              ))}
            </ul>
          )}

          {runResult && <RunResults result={runResult} />}
        </section>
      </div>
    </div>
  )
}

function RunResults({ result }: { result: ScriptRunResult }) {
  return (
    <div className="run-results">
      <h3>{result.dryRun ? 'Dry run — nothing was changed' : 'Run finished'}</h3>
      <p className="muted small">
        {result.succeeded} succeeded · {result.failed} failed · {result.notRun} not run
        {!result.success && !result.dryRun && result.failed > 0 && ' · Commands before the failure were applied.'}
      </p>
      <div className="table-wrap">
        <table className="data">
          <thead>
            <tr>
              <th>Line</th>
              <th>Command</th>
              <th>Result</th>
              <th>Details</th>
            </tr>
          </thead>
          <tbody>
            {result.results.map((step) => (
              <tr key={`${step.line}-${step.statement}`}>
                <td>{step.line}</td>
                <td>
                  <code>{step.statement}</code>
                </td>
                <td>
                  <span className={`pill ${outcomeClass(step.outcome)}`}>{step.outcome}</span>
                </td>
                <td>{step.message}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  )
}

function outcomeClass(outcome: string): string {
  if (outcome === 'Created' || outcome === 'Updated') return 'ok'
  if (outcome === 'Failed') return 'err'
  return 'muted'
}
