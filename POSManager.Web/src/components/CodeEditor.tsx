import { useCallback, useEffect, useMemo, useRef } from 'react'
import type { ClipboardEvent, KeyboardEvent } from 'react'
import type { ScriptDiagnostic } from '../api'
import { highlightLine } from '../posscript'

export interface JumpTarget {
  line: number
  /** Changes each time so jumping to the same line twice still works. */
  tick: number
}

interface Props {
  value: string
  onChange: (value: string) => void
  diagnostics: ScriptDiagnostic[]
  onShortcut: (action: 'save' | 'run') => void
  jumpTo: JumpTarget | null
}

const LINE_HEIGHT = 22

/**
 * A small code editor: a transparent textarea on top of a coloured copy of the text,
 * with a line-number gutter that marks lines the API reported problems on.
 */
export function CodeEditor({ value, onChange, diagnostics, onShortcut, jumpTo }: Props) {
  const areaRef = useRef<HTMLTextAreaElement>(null)
  const layerRef = useRef<HTMLDivElement>(null)
  const gutterRef = useRef<HTMLDivElement>(null)
  const releaseTabRef = useRef(false)

  const lines = useMemo(() => value.split('\n'), [value])

  const problems = useMemo(() => {
    const byLine = new Map<number, { severity: 'error' | 'warning'; messages: string[] }>()
    for (const diagnostic of diagnostics) {
      const existing = byLine.get(diagnostic.line)
      if (!existing) {
        byLine.set(diagnostic.line, { severity: diagnostic.severity, messages: [diagnostic.message] })
      } else {
        existing.messages.push(diagnostic.message)
        if (diagnostic.severity === 'error') existing.severity = 'error'
      }
    }
    return byLine
  }, [diagnostics])

  const syncScroll = useCallback(() => {
    const area = areaRef.current
    if (!area) return
    if (layerRef.current) layerRef.current.style.transform = `translate(${-area.scrollLeft}px, ${-area.scrollTop}px)`
    if (gutterRef.current) gutterRef.current.style.transform = `translateY(${-area.scrollTop}px)`
  }, [])

  useEffect(() => {
    if (!jumpTo) return
    const area = areaRef.current
    if (!area) return

    const all = area.value.split('\n')
    const target = Math.min(Math.max(jumpTo.line, 1), all.length)
    let offset = 0
    for (let i = 0; i < target - 1; i++) offset += all[i].length + 1

    area.focus()
    area.setSelectionRange(offset, offset + all[target - 1].length)
    area.scrollTop = Math.max(0, (target - 3) * LINE_HEIGHT)
    syncScroll()
  }, [jumpTo, syncScroll])

  const insertText = (area: HTMLTextAreaElement, text: string) => {
    // execCommand keeps the browser's undo history; setRangeText is the fallback.
    if (!document.execCommand('insertText', false, text)) {
      area.setRangeText(text, area.selectionStart, area.selectionEnd, 'end')
      onChange(area.value)
    }
  }

  const handleKeyDown = (event: KeyboardEvent<HTMLTextAreaElement>) => {
    const modifier = event.ctrlKey || event.metaKey
    const key = event.key.toLowerCase()

    if (modifier && key === 's') {
      event.preventDefault()
      onShortcut('save')
      return
    }

    if (modifier && key === 'enter') {
      event.preventDefault()
      onShortcut('run')
      return
    }

    // Tab inserts spaces. Press Escape first to move focus out with Tab instead.
    if (key === 'escape') {
      releaseTabRef.current = true
      return
    }

    if (key === 'tab' && !event.shiftKey && !releaseTabRef.current) {
      event.preventDefault()
      insertText(event.currentTarget, '  ')
      return
    }

    releaseTabRef.current = false
  }

  // Pasting from Word or Excel can bring non-breaking spaces and curly quotes that break the language.
  const handlePaste = (event: ClipboardEvent<HTMLTextAreaElement>) => {
    const pasted = event.clipboardData.getData('text')
    const cleaned = pasted
      .replace(/[“”]/g, '"')
      .replace(/[‘’]/g, "'")
      .replace(/ /g, ' ')

    if (cleaned === pasted) return
    event.preventDefault()
    insertText(event.currentTarget, cleaned)
  }

  return (
    <div className="editor">
      <div className="editor-gutter" aria-hidden="true">
        <div ref={gutterRef} className="editor-gutter-inner">
          {lines.map((_, index) => {
            const problem = problems.get(index + 1)
            return (
              <div
                key={index}
                className={`gutter-line${problem ? ` ${problem.severity}` : ''}`}
                title={problem?.messages.join('\n')}
              >
                {index + 1}
              </div>
            )
          })}
        </div>
      </div>

      <div className="editor-body">
        <div className="editor-layer" aria-hidden="true">
          <div ref={layerRef} className="editor-layer-inner">
            {lines.map((line, index) => {
              const problem = problems.get(index + 1)
              return (
                <div key={index} className={`code-line${problem ? ` ${problem.severity}` : ''}`}>
                  {line.length === 0
                    ? '​'
                    : highlightLine(line).map((segment, position) => (
                        <span key={position} className={`tok-${segment.kind}`}>
                          {segment.text}
                        </span>
                      ))}
                </div>
              )
            })}
          </div>
        </div>

        <textarea
          ref={areaRef}
          className="editor-input"
          value={value}
          onChange={(event) => onChange(event.target.value)}
          onScroll={syncScroll}
          onKeyDown={handleKeyDown}
          onPaste={handlePaste}
          spellCheck={false}
          autoCapitalize="off"
          autoCorrect="off"
          wrap="off"
          aria-label="PosScript source"
        />
      </div>
    </div>
  )
}
