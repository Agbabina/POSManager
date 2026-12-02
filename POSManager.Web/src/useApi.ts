import { useCallback, useEffect, useState } from 'react'
import { messageOf } from './api'

interface State<T> {
  key: string
  data: T | null
  error: string | null
}

/**
 * Loads data when the page opens and whenever `deps` change.
 * `reload()` fetches again. While a new request is running the previous data stays visible.
 */
export function useApi<T>(load: () => Promise<T>, deps: readonly unknown[] = []) {
  const [tick, setTick] = useState(0)
  const [state, setState] = useState<State<T>>({ key: '', data: null, error: null })

  const key = `${tick}:${JSON.stringify(deps)}`

  useEffect(() => {
    let cancelled = false

    load().then(
      (data) => {
        if (!cancelled) setState({ key, data, error: null })
      },
      (error: unknown) => {
        if (!cancelled) setState({ key, data: null, error: messageOf(error) })
      },
    )

    return () => {
      cancelled = true
    }
    // `load` is recreated on every render; `key` already captures everything that should trigger a fetch.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [key])

  const reload = useCallback(() => setTick((value) => value + 1), [])

  return { data: state.data, error: state.error, loading: state.key !== key, reload }
}
