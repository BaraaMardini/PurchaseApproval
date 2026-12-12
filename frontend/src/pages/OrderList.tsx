import { useEffect, useMemo, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { ArrowDownUp, Plus, Search } from 'lucide-react'
import type { AnyOrder } from '../api'
import { useApp } from '../app'
import { useCrumbs } from '../layout'
import type { OrderConfig } from '../orders'
import { Avatar, Badge, Button, date, Empty, money, Skeleton, stateTone } from '../ui'

type SortKey = 'name' | 'partnerName' | 'dateOrder' | 'amountTotal'

export function OrderList({ cfg, initialTab, title }: { cfg: OrderConfig; initialTab: string; title: string }) {
  const nav = useNavigate()
  const { fail, refreshKey, t, language } = useApp()
  const [orders, setOrders] = useState<AnyOrder[] | null>(null)
  const [error, setError] = useState('')
  const [tab, setTab] = useState(initialTab)
  const [q, setQ] = useState('')
  const [sort, setSort] = useState<{ key: SortKey; asc: boolean }>({ key: 'name', asc: false })
  useCrumbs([{ label: t(cfg.section) }, { label: t(title) }])

  useEffect(() => setTab(initialTab), [initialTab])
  useEffect(() => {
    setOrders(null); setError('')
    cfg.api.list().then(o => setOrders(o as AnyOrder[])).catch(e => { setError(e.message); setOrders([]); fail(e) })
  }, [cfg, refreshKey, fail])

  const rows = useMemo(() => {
    const t = cfg.tabs.find(x => x.key === tab) ?? cfg.tabs[0]
    const term = q.trim().toLowerCase()
    return (orders ?? [])
      .filter(t.match)
      .filter(o => !term || [o.name, o.partnerName, o.userName ?? ''].some(v => v.toLowerCase().includes(term)))
      .sort((a, b) => {
        const va = a[sort.key] as string | number, vb = b[sort.key] as string | number
        return (va < vb ? -1 : va > vb ? 1 : 0) * (sort.asc ? 1 : -1)
      })
  }, [orders, tab, q, sort, cfg])

  const total = rows.reduce((s, o) => s + o.amountTotal, 0)
  const head = (key: SortKey, label: string, num?: boolean) => (
    <th className={`sortable ${num ? 'num' : ''}`} onClick={() => setSort(s => ({ key, asc: s.key === key ? !s.asc : true }))}>
      <span className="row" style={{ gap: 4, justifyContent: num ? 'flex-end' : undefined }}>{t(label)}{sort.key === key && <ArrowDownUp size={12} />}</span>
    </th>
  )

  return (
    <>
      <div className="page-head">
        <div>
          <h1 className="page-title">{t(title)}</h1>
          <p className="page-sub">{t('Requests for quotation sent to vendors and confirmed purchase orders.')}</p>
        </div>
        <Button variant="primary" icon={<Plus size={16} />} onClick={() => nav(`${cfg.base}/new`)}>{t(cfg.newLabel)}</Button>
      </div>

      <div className="card">
        <div className="toolbar">
          <div className="tabs" role="tablist">
            {cfg.tabs.map(tabOption => (
              <button key={tabOption.key} role="tab" aria-selected={tab === tabOption.key} className={`tab ${tab === tabOption.key ? 'active' : ''}`} onClick={() => setTab(tabOption.key)}>
                {t(tabOption.label)}<span className="n">{(orders ?? []).filter(tabOption.match).length}</span>
              </button>
            ))}
          </div>
          <div className="search">
            <Search size={16} />
            <input placeholder={t('Search reference, vendor…')} value={q} onChange={e => setQ(e.target.value)} />
          </div>
        </div>

        {orders === null ? <Skeleton /> : rows.length === 0 ? (
          <Empty title={t(error ? 'Could not load the orders' : 'Nothing here yet')} text={t(error || 'No order matches this filter.')}
            action={!error && <Button variant="primary" icon={<Plus size={16} />} onClick={() => nav(`${cfg.base}/new`)}>{t(cfg.newLabel)}</Button>} />
        ) : (
          <>
            <div className="table-wrap">
              <table className="data">
                <thead>
                  <tr>
                    {head('name', 'Reference')}
                    {head('partnerName', cfg.partnerLabel)}
                    <th>{t('Buyer')}</th>
                    {head('dateOrder', 'Order date')}
                    {head('amountTotal', 'Total', true)}
                    <th>{t("Status")}</th>
                  </tr>
                </thead>
                <tbody>
                  {rows.map(o => (
                    <tr key={o.id} className="click" onClick={() => nav(`${cfg.base}/${o.id}`)}>
                      <td><span className="ref">{o.name}</span></td>
                      <td><span className="party"><Avatar name={o.partnerName} size="sm" />{o.partnerName}</span></td>
                      <td className="muted">{o.userName ?? '—'}</td>
                      <td className="muted nowrap">{date(o.dateOrder, language)}</td>
                      <td className="num"><b>{money(o.amountTotal, o.currency, language)}</b></td>
                      <td><Badge tone={stateTone[o.state] ?? 'gray'}>{t(o.stateLabel)}</Badge></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <div className="table-foot">
              <span>{t(rows.length > 1 ? '{count} records' : '{count} record', { count: rows.length })}</span>
              <span>{t("Total")} <b className="tabular" style={{ color: 'var(--text)' }}>{money(total, rows[0]?.currency, language)}</b></span>
            </div>
          </>
        )}
      </div>
    </>
  )
}
