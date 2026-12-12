import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { ArrowRight, FileText, ShoppingCart, Timer } from 'lucide-react'
import { api, type PurchaseOrder } from '../api'
import { useApp } from '../app'
import { useCrumbs } from '../layout'
import { Avatar, Badge, Empty, money, Skeleton, stateTone } from '../ui'

const stages = [['draft', 'RFQs', '#98a2b3'], ['sent', 'RFQ Sent', '#2e90fa'],
  ['to approve', 'To Approve', '#f79009'], ['purchase', 'Purchase Orders', '#12b76a'], ['cancel', 'Cancelled', '#f04438']]

export function Dashboard() {
  const { me, refreshKey, fail, t, language } = useApp()
  const [orders, setOrders] = useState<PurchaseOrder[] | null>(null)
  const [error, setError] = useState(false)
  useCrumbs([{ label: t('Dashboard') }])
  useEffect(() => {
    let active = true
    setError(false)
    api.purchase.list().then(x => { if (active) setOrders(x) }).catch(e => { if (active) { setError(true); fail(e) } })
    return () => { active = false }
  }, [refreshKey, fail])

  const hour = new Date().getHours()
  const list = orders ?? []
  const waiting = list.filter(o => o.state === 'to approve')
  const kpis = [
    { label: 'RFQs', value: list.filter(o => o.state === 'draft' || o.state === 'sent').length, icon: <FileText size={20} />, tone: 'accent' },
    { label: 'Waiting for approval', value: waiting.length, icon: <Timer size={20} />, tone: 'amber' },
    { label: 'Purchase Orders', value: list.filter(o => o.state === 'purchase').length, icon: <ShoppingCart size={20} />, tone: 'green' },
  ]

  return <>
    <div className="page-head"><div>
      <h1 className="page-title">{t(hour < 12 ? 'Good morning' : hour < 18 ? 'Good afternoon' : 'Good evening')}{me && `${language === 'ar' ? '،' : ','} ${me.name.split(' ')[0]}`}</h1>
      <p className="page-sub">{t('Here is what happens in purchasing today.')}</p>
    </div></div>
    {error ? <div className="card"><Empty title={t('Could not load the orders')} /></div>
      : !orders ? <div className="card"><Skeleton rows={6} /></div> : <>
        <div className="kpis">{kpis.map(k => <div key={k.label} className="card kpi">
          <div className={`kpi-icon tone-${k.tone}`}>{k.icon}</div>
          <div><div className="kpi-label">{t(k.label)}</div><div className="kpi-value">{k.value}</div></div>
        </div>)}</div>
        <div className="grid-2">
          <div className="card">
            <div className="card-head"><h3 className="card-title"><ShoppingCart size={17} />{t('Purchase pipeline')}</h3>
              <Link to="/purchase/rfq" className="link-btn">{t('Open')} <ArrowRight size={14} className="directional" /></Link></div>
            <div className="card-body">
              <div className="pipeline">{stages.map(([state, label, color]) => {
                const count = list.filter(o => o.state === state).length
                return count > 0 && <span key={state} title={t(label)} style={{ width: `${count / list.length * 100}%`, background: color }} />
              })}</div>
              <div className="legend">{stages.map(([state, label, color]) => <div key={state} className="legend-item">
                <i style={{ background: color }} /><span>{t(label)}</span><b>{list.filter(o => o.state === state).length}</b>
              </div>)}</div>
            </div>
          </div>
          <div className="card">
            <div className="card-head"><h3 className="card-title"><Timer size={17} />{t('Purchase orders to approve')}</h3></div>
            {!waiting.length ? <Empty title={t('Nothing to approve')} /> : waiting.map(o =>
              <Link key={o.id} to={`/purchase/${o.id}`} className="list-row">
                <Avatar name={o.partnerName} /><div className="grow"><b>{o.name}</b> <span className="muted">{o.partnerName}</span></div>
                <b className="tabular">{money(o.amountTotal, o.currency, language)}</b><Badge tone={stateTone[o.state]}>{t('To Approve')}</Badge>
              </Link>)}
          </div>
        </div>
      </>}
  </>
}
