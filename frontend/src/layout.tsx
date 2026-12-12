import { createContext, useContext, useEffect, useRef, useState, type ReactNode } from 'react'
import { Link, NavLink, useLocation } from 'react-router-dom'
import {
  BadgeCheck, ChevronDown, ChevronRight, FileText, LayoutDashboard, Menu, Moon, Settings,
  ShoppingCart, Sun, Timer,
} from 'lucide-react'
import { api, GROUPS } from './api'
import { can, useApp } from './app'
import { Avatar } from './ui'

type Crumb = { label: string; to?: string }
const CrumbCtx = createContext<(c: Crumb[]) => void>(() => {})
export const useCrumbs = (crumbs: Crumb[]) => {
  const set = useContext(CrumbCtx)
  const key = JSON.stringify(crumbs)
  // eslint-disable-next-line react-hooks/exhaustive-deps
  useEffect(() => set(crumbs), [key])
}

export function Layout({ children }: { children: ReactNode }) {
  const { me, refreshKey, language, setLanguage, t } = useApp()
  const [crumbs, setCrumbs] = useState<Crumb[]>([])
  const [open, setOpen] = useState(false)
  const [toApprove, setToApprove] = useState(0)
  const location = useLocation()

  useEffect(() => setOpen(false), [location.pathname])
  useEffect(() => {
    api.purchase.list().then(orders => setToApprove(orders.filter(o => o.state === "to approve").length)).catch(() => {})
  }, [refreshKey, location.pathname])

  const purchase = can(me, 'purchase.group_purchase_user')

  return (
    <CrumbCtx.Provider value={setCrumbs}>
      <div className="shell">
        <aside className={`sidebar ${open ? 'open' : ''}`}>
          <div className="brand">
            <div className="brand-mark">R</div>
            <div><div className="brand-name">{t("Remedix Procurement")}</div><div className="brand-sub">{t("Purchase approval · NM-010")}</div></div>
          </div>
          <NavLink to="/" end className="nav-link"><LayoutDashboard size={18} />{t("Dashboard")}</NavLink>

          {purchase && <>
            <div className="nav-section">{t("Purchase")}</div>
            <NavLink to="/purchase/rfq" className="nav-link"><FileText size={18} />{t("Requests for Quotation")}</NavLink>
            <NavLink to="/purchase/approve" className="nav-link"><Timer size={18} />{t('To Approve')}
              {toApprove > 0 && <span className="count">{toApprove}</span>}</NavLink>
            <NavLink to="/purchase/orders" className="nav-link"><ShoppingCart size={18} />{t("Purchase Orders")}</NavLink>
          </>}

          <div className="nav-section">{t("Configuration")}</div>
          <NavLink to="/settings" className="nav-link"><Settings size={18} />{t("Settings")}</NavLink>

          <div className="sidebar-foot">
            <div className="row"><BadgeCheck size={14} />{t("Business logic ported from Odoo 20.0")}</div>
          </div>
        </aside>
        <div className={`backdrop ${open ? 'open' : ''}`} onClick={() => setOpen(false)} />

        <div className="main">
          <header className="topbar">
            <button className="icon-btn menu-toggle" aria-label={t("Menu")} onClick={() => setOpen(o => !o)}><Menu size={18} /></button>
            <nav className="crumbs grow" aria-label={t("Breadcrumb")}>
              {crumbs.map((c, i) => (
                <span key={i} className="row" style={{ gap: 6 }}>
                  {i > 0 && <ChevronRight size={14} className="directional" />}
                  {c.to && i < crumbs.length - 1 ? <Link to={c.to}>{c.label}</Link> : <span className={i === crumbs.length - 1 ? 'current' : ''}>{c.label}</span>}
                </span>
              ))}
            </nav>
            <select className="select language-select" aria-label={t('Language')} value={language}
              onChange={event => setLanguage(event.target.value === 'ar' ? 'ar' : 'en')}>
              <option value="en" lang="en">English</option>
              <option value="ar" lang="ar">العربية</option>
            </select>
            <ThemeButton />
            <UserMenu />
          </header>
          <main className="content">{children}</main>
        </div>
      </div>
    </CrumbCtx.Provider>
  )
}

function ThemeButton() {
  const { theme, toggleTheme, t } = useApp()
  return (
    <button className="icon-btn" onClick={toggleTheme} aria-label={t("Toggle theme")} title={t("Toggle light / dark")}>
      {theme === 'light' ? <Moon size={17} /> : <Sun size={17} />}
    </button>
  )
}

function UserMenu() {
  const { users, me, userId, switchUser, t } = useApp()
  const [open, setOpen] = useState(false)
  const ref = useRef<HTMLDivElement>(null)
  useEffect(() => {
    const close = (e: MouseEvent) => { if (!ref.current?.contains(e.target as Node)) setOpen(false) }
    document.addEventListener('mousedown', close)
    return () => document.removeEventListener('mousedown', close)
  }, [])
  if (!me) return null
  return (
    <div className="user-menu" ref={ref}>
      <button className="user-btn" onClick={() => setOpen(o => !o)} aria-haspopup="menu" aria-expanded={open}>
        <Avatar name={me.name} />
        <span className="who"><b>{me.name}</b><span>{t(me.jobTitle)}</span></span>
        <ChevronDown size={15} className="muted" />
      </button>
      {open && (
        <div className="dropdown" role="menu">
          <div className="dropdown-head">{t("Signed in as")}</div>
          <div className="dropdown-item active" style={{ cursor: 'default' }}>
            <Avatar name={me.name} size="lg" />
            <div className="meta"><b>{me.name}</b><span>{t(me.jobTitle)}</span></div>
          </div>
          <div className="groups">
            {me.isAdmin ? <span className="chip">{t("Purchase · Administrator")}</span>
              : me.groups.length ? me.groups.map(g => <span key={g} className="chip">{t(GROUPS[g] ?? g)}</span>)
              : <span className="chip">{t("No purchase / sales group")}</span>}
          </div>
          <div className="dropdown-sep" />
          <div className="dropdown-head">{t("Switch user (demo)")}</div>
          {users.map(u => (
            <button key={u.id} role="menuitem" className={`dropdown-item ${u.id === userId ? 'active' : ''}`}
              onClick={() => { switchUser(u.id); setOpen(false) }}>
              <Avatar name={u.name} size="sm" />
              <span className="meta"><b>{u.name}</b><span>{t(u.jobTitle)}</span></span>
            </button>
          ))}
        </div>
      )}
    </div>
  )
}
