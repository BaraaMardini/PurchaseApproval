import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState, type ReactNode } from 'react'
import { AlertTriangle, CheckCircle2, X, XCircle } from 'lucide-react'
import { api, ApiError, getUserId, setUserId, type User } from './api'
import { translate, type Language } from './i18n'
import { Button } from './ui'

type Toast = { id: number; kind: 'ok' | 'err'; title: string; text?: string }
type ConfirmOpts = { title: string; text: string; confirmLabel?: string; danger?: boolean }

type Ctx = {
  language: Language
  setLanguage: (language: Language) => void
  t: (message: string, values?: Record<string, string | number>) => string
  users: User[]
  me?: User
  userId: number
  switchUser: (id: number) => void
  theme: 'light' | 'dark'
  toggleTheme: () => void
  notify: (kind: 'ok' | 'err', title: string, text?: string) => void
  fail: (e: unknown) => void
  confirm: (o: ConfirmOpts) => Promise<boolean>
  refreshKey: number
  refresh: () => void
}

const AppCtx = createContext<Ctx>(null!)
export const useApp = () => useContext(AppCtx)

/** res.groups implied_ids: a manager group contains the user group (same as User.Has in the backend). */
const IMPLIED: Record<string, string[]> = {
  'purchase.group_purchase_manager': ['purchase.group_purchase_user'],
}
export const can = (u: User | undefined, group: string) =>
  !!u && (u.groups.some(g => g === group || (IMPLIED[g] ?? []).includes(group)))

export function AppProvider({ children }: { children: ReactNode }) {
  const [users, setUsers] = useState<User[]>([])
  const [userId, setId] = useState(getUserId())
  const [theme, setTheme] = useState<'light' | 'dark'>(() => {
    try { return (localStorage.getItem('odoo.theme') as 'light' | 'dark') ?? 'light' } catch { return 'light' }
  })
  const [language, setLanguage] = useState<Language>(() => {
    try { return localStorage.getItem('remedix.language') === 'ar' ? 'ar' : 'en' } catch { return 'en' }
  })
  const t = useCallback((message: string, values?: Record<string, string | number>) => translate(language, message, values), [language])

  useEffect(() => {
    document.documentElement.lang = language
    document.documentElement.dir = language === 'ar' ? 'rtl' : 'ltr'
    document.title = t('Remedix Procurement')
    try { localStorage.setItem('remedix.language', language) } catch { /* ignore */ }
  }, [language, t])

  const [toasts, setToasts] = useState<Toast[]>([])
  const [dialog, setDialog] = useState<(ConfirmOpts & { resolve: (v: boolean) => void }) | null>(null)
  const [refreshKey, setRefreshKey] = useState(0)
  const seq = useRef(0)

  useEffect(() => { document.documentElement.dataset.theme = theme; try { localStorage.setItem('odoo.theme', theme) } catch { /* ignore */ } }, [theme])

  const notify = useCallback((kind: 'ok' | 'err', title: string, text?: string) => {
    const id = ++seq.current
    setToasts(t => [...t, { id, kind, title, text }])
    setTimeout(() => setToasts(t => t.filter(x => x.id !== id)), kind === 'err' ? 7000 : 3500)
  }, [])

  const fail = useCallback((e: unknown) => {
    if (e instanceof ApiError) {
      const title = e.status === 403 ? 'Access denied' : e.status === 409 ? 'Action not possible in this state' : e.status === 0 ? 'Server unreachable' : 'Validation error'
      notify('err', title, e.message)
    } else notify('err', 'Unexpected error', String(e))
  }, [notify])

  useEffect(() => { api.users().then(list => {
    setUsers(list)
    const current = getUserId()
    if (list.length && !list.some(user => user.id === current)) {
      setUserId(list[0].id)
      setId(list[0].id)
      setRefreshKey(key => key + 1)
    }
  }).catch(fail) }, [fail])

  const confirm = useCallback((o: ConfirmOpts) => new Promise<boolean>(resolve => setDialog({ ...o, resolve })), [])
  const close = (v: boolean) => { dialog?.resolve(v); setDialog(null) }

  const value = useMemo<Ctx>(() => ({
    language, setLanguage, t,
    users, userId, me: users.find(u => u.id === userId),
    switchUser: (id: number) => { setUserId(id); setId(id); setRefreshKey(k => k + 1) },
    theme, toggleTheme: () => setTheme(t => (t === 'light' ? 'dark' : 'light')),
    notify, fail, confirm, refreshKey, refresh: () => setRefreshKey(k => k + 1),
  }), [language, t, users, userId, theme, notify, fail, confirm, refreshKey])

  return (
    <AppCtx.Provider value={value}>
      {children}
      <div className="toasts" role="status">
        {toasts.map(toast => (
          <div key={toast.id} className={`toast ${toast.kind}`}>
            <span className="t-icon">{toast.kind === 'ok' ? <CheckCircle2 size={20} /> : <XCircle size={20} />}</span>
            <div className="grow"><b>{translate(language, toast.title)}</b>{toast.text && <span>{translate(language, toast.text)}</span>}</div>
            <button className="btn ghost icon sm" aria-label={t("Close")} onClick={() => setToasts(x => x.filter(y => y.id !== toast.id))}><X size={14} /></button>
          </div>
        ))}
      </div>
      {dialog && (
        <div className="overlay" onClick={() => close(false)}>
          <div className="modal" role="dialog" aria-modal onClick={e => e.stopPropagation()}>
            <div className={`modal-icon ${dialog.danger ? 'tone-red' : 'tone-accent'}`}><AlertTriangle size={22} /></div>
            <h3>{t(dialog.title)}</h3>
            <p>{t(dialog.text)}</p>
            <div className="modal-foot">
              <Button onClick={() => close(false)}>{t("Cancel")}</Button>
              <Button variant={dialog.danger ? 'danger' : 'primary'} className={dialog.danger ? 'solid' : ''} autoFocus onClick={() => close(true)}>
                {t(dialog.confirmLabel ?? 'Confirm')}
              </Button>
            </div>
          </div>
        </div>
      )}
    </AppCtx.Provider>
  )
}
