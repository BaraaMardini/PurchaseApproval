import { type ReactNode } from 'react'
import { AlertTriangle, CheckCircle2, Inbox, Loader2, XCircle } from 'lucide-react'

import { translate, type Language } from './i18n'

// ------------------------------------------------------------------ formatting
export const money = (n: number, currency = 'USD', language: Language = 'en') =>
  new Intl.NumberFormat(language === 'ar' ? 'ar-SY' : 'en-US', { style: 'currency', currency, minimumFractionDigits: 2 }).format(n)
export const num = (n: number) => new Intl.NumberFormat('en-US', { maximumFractionDigits: 2 }).format(n)
export const date = (d?: string | null, language: Language = 'en') => (d ? new Date(d).toLocaleDateString(language === 'ar' ? 'ar-SY' : 'en-GB', { day: '2-digit', month: 'short', year: 'numeric' }) : '—')
export const dateTime = (d?: string | null) =>
  d ? new Date(d).toLocaleString('en-GB', { day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit' }) : '—'
export const ago = (d: string, language: Language = 'en') => {
  const s = (Date.now() - new Date(d).getTime()) / 1000
  if (s < 60) return translate(language, 'just now')
  if (s < 3600) return translate(language, '{count} min ago', { count: Math.floor(s / 60) })
  if (s < 86400) return translate(language, '{count} h ago', { count: Math.floor(s / 3600) })
  if (s < 86400 * 7) return translate(language, '{count} d ago', { count: Math.floor(s / 86400) })
  return date(d, language)
}

// ------------------------------------------------------------------ avatar
const palette = ['#7c3aed', '#2563eb', '#0891b2', '#059669', '#d97706', '#dc2626', '#db2777', '#714b67']
export const initials = (name: string) => name.split(' ').filter(Boolean).slice(0, 2).map(p => p[0]).join('').toUpperCase()
export function Avatar({ name, size = '' }: { name: string; size?: '' | 'sm' | 'lg' }) {
  const color = palette[[...name].reduce((a, c) => a + c.charCodeAt(0), 0) % palette.length]
  return <span className={`avatar ${size}`} style={{ background: color }}>{initials(name)}</span>
}

// ------------------------------------------------------------------ status badges
export type Tone = 'gray' | 'blue' | 'amber' | 'green' | 'red' | 'violet'
export function Badge({ tone, children, plain }: { tone: Tone; children: ReactNode; plain?: boolean }) {
  return <span className={`badge b-${tone} ${plain ? 'plain' : ''}`}>{children}</span>
}

export const stateTone: Record<string, Tone> = {
  draft: 'gray', sent: 'blue', 'to approve': 'amber', purchase: 'green', sale: 'green', cancel: 'red',
}

// ------------------------------------------------------------------ button
type BtnProps = React.ButtonHTMLAttributes<HTMLButtonElement> & {
  variant?: 'primary' | 'danger' | 'ghost' | 'default'; size?: 'sm'; loading?: boolean; icon?: ReactNode
}
export function Button({ variant = 'default', size, loading, icon, children, className = '', ...rest }: BtnProps) {
  return (
    <button className={`btn ${variant === 'default' ? '' : variant} ${size ?? ''} ${className}`} disabled={loading || rest.disabled} {...rest}>
      {loading ? <Loader2 size={15} className="spin" /> : icon}
      {children}
    </button>
  )
}

// ------------------------------------------------------------------ misc
export function Empty({ title, text, icon, action }: { title: string; text?: string; icon?: ReactNode; action?: ReactNode }) {
  return (
    <div className="empty">
      <div className="empty-icon">{icon ?? <Inbox size={24} />}</div>
      <h4>{title}</h4>
      {text && <p style={{ margin: '0 0 14px' }}>{text}</p>}
      {action}
    </div>
  )
}

export function Skeleton({ rows = 5 }: { rows?: number }) {
  return (
    <div style={{ padding: 18 }} className="stack">
      {Array.from({ length: rows }).map((_, i) => (
        <div key={i} className="row"><div className="skel" style={{ width: 90 }} /><div className="skel grow" /><div className="skel" style={{ width: 80 }} /></div>
      ))}
    </div>
  )
}

export function Banner({ tone, title, children }: { tone: 'warn' | 'info' | 'danger'; title: string; children?: ReactNode }) {
  const Icon = tone === 'danger' ? XCircle : tone === 'warn' ? AlertTriangle : CheckCircle2
  return (
    <div className={`banner ${tone}`}>
      <Icon size={18} />
      <div><b>{title}</b>{children}</div>
    </div>
  )
}

export function Switch({ checked, onChange, disabled }: { checked: boolean; onChange: (v: boolean) => void; disabled?: boolean }) {
  return (
    <label className="switch">
      <input type="checkbox" checked={checked} disabled={disabled} onChange={e => onChange(e.target.checked)} />
      <span />
    </label>
  )
}
