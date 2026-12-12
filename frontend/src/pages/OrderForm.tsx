import { useEffect, useState } from 'react'
import { useNavigate, useParams } from 'react-router-dom'
import { Plus, Save, Trash2 } from 'lucide-react'
import { api, type LineInput, type PurchaseOrder, type Settings } from '../api'
import { useApp } from '../app'
import { useCrumbs } from '../layout'
import { Avatar, Badge, Banner, Button, Empty, Skeleton, ago, money, stateTone } from '../ui'

const emptyLine: LineInput = { productId: null, quantity: 1, priceUnit: null, taxRate: 0 }
const steps = [['draft', 'RFQ'], ['sent', 'RFQ Sent'], ['to approve', 'To Approve'], ['purchase', 'Purchase Order']]
const actions = [
  { key: 'send', label: 'Mark as sent', ok: 'RFQ marked as sent' },
  { key: 'confirm', label: 'Confirm Order', ok: 'Order confirmed' },
  { key: 'approve', label: 'Approve Order', ok: 'Order approved' },
  { key: 'cancel', label: 'Cancel', ok: 'Order cancelled' },
] as const

export function OrderForm() {
  const { id } = useParams()
  const isNew = id === undefined
  const nav = useNavigate()
  const { me, fail, notify, confirm, refresh, t, language } = useApp()
  const [order, setOrder] = useState<PurchaseOrder | null>(null)
  const [settings, setSettings] = useState<Settings | null>(null)
  const [lookups, setLookups] = useState<Awaited<ReturnType<typeof api.lookups>> | null>(null)
  const [error, setError] = useState(false)
  const [vendor, setVendor] = useState(0)
  const [lines, setLines] = useState<LineInput[]>([])
  const [draft, setDraft] = useState<LineInput | null>(null)
  const [busy, setBusy] = useState('')

  useEffect(() => {
    let active = true
    if (id === undefined) api.lookups().then(x => { if (active) setLookups(x) }).catch(e => { if (active) { setError(true); fail(e) } })
    else api.purchase.get(Number(id)).then(x => { if (active) setOrder(x) }).catch(e => { if (active) { setError(true); fail(e) } })
    api.settings().then(x => { if (active) setSettings(x) }).catch(fail)
    return () => { active = false }
  }, [id, fail])

  useCrumbs([{ label: t('Purchase'), to: '/purchase/rfq' }, { label: isNew ? t('New RFQ') : order?.name ?? '…' }])
  const save = async () => {
    setBusy('save')
    try {
      const o = await api.purchase.create({ vendorId: vendor, lines })
      notify('ok', 'RFQ created')
      refresh()
      nav('/purchase/' + o.id)
    } catch (e) { fail(e) } finally { setBusy('') }
  }
  const act = async (action: typeof actions[number]) => {
    if (!order) return
    if (action.key === 'cancel' && !(await confirm({
      title: 'Cancel', text: 'Cancel this purchase order?', confirmLabel: 'Cancel', danger: true,
    }))) return
    setBusy(action.key)
    try {
      await api.purchase.action(order.id, action.key)
      notify('ok', action.ok)
      refresh()
      setOrder(await api.purchase.get(order.id))
    } catch (e) { fail(e) } finally { setBusy('') }
  }

  if (error) return <div className="card"><Empty title={t('Could not load the orders')} /></div>
  if (isNew ? !lookups : !order) return <div className="card"><Skeleton rows={8} /></div>

  const state = order?.state ?? 'draft'
  const independent = !!(order && settings?.preventPurchaseSelfApproval &&
    settings.poDoubleValidation === 'two_step' && order.amountTotal >= settings.poDoubleValidationAmount)
  const allowed = {
    send: state === 'draft',
    confirm: state === 'draft' || state === 'sent',
    approve: state === 'to approve' && !!me?.isAdmin && (!independent || me.id !== order?.userId),
    cancel: state === 'draft' || state === 'sent' || state === 'to approve',
  }
  const currency = order?.currency ?? settings?.currency
  const prices = (n: number) => money(n, currency, language)
  const rows = order?.lines ?? lines.map((line, index) => {
    const product = lookups?.products.find(x => x.id === line.productId)
    const priceUnit = line.priceUnit ?? product?.unitPrice ?? 0
    return { id: index, name: product?.name ?? '', quantity: line.quantity, priceUnit,
      taxRate: line.taxRate, priceSubtotal: priceUnit * line.quantity }
  })
  const validDraft = draft && draft.productId && draft.quantity > 0 &&
    (draft.priceUnit === null || draft.priceUnit >= 0) && draft.taxRate >= 0 && draft.taxRate <= 100

  return (
    <div className="form-layout">
      <div>
        <div className="control-panel">
          <div className="actions">
            {isNew ? <Button variant="primary" icon={<Save size={16} />} loading={busy === 'save'}
              disabled={!vendor || !lines.length || !!draft || !me} onClick={save}>{t('Save')}</Button>
              : actions.filter(a => allowed[a.key]).map(a => (
                <Button key={a.key} variant={a.key === 'cancel' ? 'danger' : a.key === 'send' ? 'default' : 'primary'}
                  disabled={!!busy || !me} loading={busy === a.key} onClick={() => act(a)}>{t(a.label)}</Button>
              ))}
          </div>
          <div className="statusbar">
            {state === 'cancel' ? <span className="step cancel">{t('Cancelled')}</span> : steps.map(([key, label]) => (
              <span className={`step ${key === state ? 'current' : ''}`} key={key}>{t(label)}</span>
            ))}
          </div>
        </div>

        <div className="card sheet">
          <div className="sheet-kicker">{t(isNew ? 'New RFQ' : state === 'purchase' ? 'Purchase Order' : 'Request for Quotation')}</div>
          <h1 className="sheet-title">{order?.name ?? t('New')}
            {order && <Badge tone={stateTone[state] ?? 'gray'}>{t(order.stateLabel)}</Badge>}
          </h1>
          {independent && state === 'to approve' && me?.id === order?.userId &&
            <Banner tone="warn" title={t('Independent approval required')}>{t('You created this order. Ask another purchase manager to approve it.')}</Banner>}

          <div className="fields">
            <div className="field"><label htmlFor="purchase-vendor">{t('Vendor')}</label>
              {isNew ? <select id="purchase-vendor" className="select" value={vendor} onChange={e => setVendor(Number(e.target.value))}>
                <option value={0}>{t('Select…')}</option>
                {lookups?.vendors.map(v => <option key={v.id} value={v.id}>{v.name}</option>)}
              </select> : <span id="purchase-vendor">{order?.partnerName}</span>}
            </div>
            <div className="field"><label>{t('Buyer')}</label><span>{order?.userName ?? me?.name ?? '—'}</span></div>
          </div>

          <div className="notebook">
            <div className="notebook-tabs"><div className="notebook-tab active">{t('Order Lines')}</div></div>
            <div className="lines-wrap"><table className="lines">
              <thead><tr>{['Product', 'Quantity', 'Unit price', 'Tax %', 'Subtotal'].map(x => <th key={x}>{t(x)}</th>)}{isNew && <th />}</tr></thead>
              <tbody>
                {rows.map(l => <tr key={l.id}>
                  <td>{l.name}</td><td>{l.quantity}</td><td>{prices(l.priceUnit)}</td><td>{l.taxRate}%</td><td>{prices(l.priceSubtotal)}</td>
                  {isNew && <td><Button size="sm" variant="ghost" aria-label={t('Delete line')}
                    onClick={() => setLines(old => old.filter((_, i) => i !== l.id))}><Trash2 size={14} /></Button></td>}
                </tr>)}
                {draft && <tr className="adding">
                  <td><select className="select cell" aria-label={t('Product')} value={draft.productId ?? ''}
                    onChange={e => setDraft({ ...draft, productId: Number(e.target.value) || null })}>
                    <option value="">{t('Product…')}</option>
                    {lookups?.products.map(p => <option key={p.id} value={p.id}>[{p.code}] {p.name}</option>)}
                  </select></td>
                  <td><input className="input cell num" aria-label={t('Quantity')} type="number" min="0.01" step="0.01" value={draft.quantity}
                    onChange={e => setDraft({ ...draft, quantity: Number(e.target.value) })} /></td>
                  <td><input className="input cell num" aria-label={t('Unit price')} type="number" min="0" step="0.01" placeholder={t('auto')}
                    value={draft.priceUnit ?? ''} onChange={e => setDraft({ ...draft, priceUnit: e.target.value === '' ? null : Number(e.target.value) })} /></td>
                  <td><input className="input cell num" aria-label={t('Tax %')} type="number" min="0" max="100" step="0.01"
                    value={draft.taxRate} onChange={e => setDraft({ ...draft, taxRate: Number(e.target.value) })} /></td>
                  <td colSpan={2}><div className="actions"><Button size="sm" variant="primary" disabled={!validDraft}
                    onClick={() => { setLines(old => [...old, draft]); setDraft(null) }}>{t('Add')}</Button>
                    <Button size="sm" variant="ghost" onClick={() => setDraft(null)}>{t('Discard')}</Button></div></td>
                </tr>}
              </tbody>
            </table></div>
            {isNew && !draft && <div className="add-links"><button className="link-btn" onClick={() => setDraft(emptyLine)}><Plus size={14} />{t('Add a product')}</button></div>}
          </div>

          {order && <div className="totals">
            <div className="row-t"><span>{t('Untaxed amount')}</span><span>{prices(order.amountUntaxed)}</span></div>
            <div className="row-t"><span>{t('Taxes')}</span><span>{prices(order.amountTax)}</span></div>
            <div className="row-t grand"><span>{t('Total')}</span><span>{prices(order.amountTotal)}</span></div>
          </div>}
        </div>
      </div>

      {order && <aside className="card chatter">
        <div className="card-head"><h3 className="card-title">{t('Activity')}</h3></div>
        <div className="card-body">{order.history.length === 0 ? <Empty title={t('No activity')} /> : order.history.map(a => (
          <div key={a.id} className="tl-item"><Avatar name={a.authorName} />
            <div className="tl-body">
              <div className="tl-head"><b>{a.authorName}</b><time>{ago(a.date, language)}</time></div>
              <div className="tl-text">{t(a.body)}</div>
              {a.newState && <div className="tl-change"><Badge tone={stateTone[a.newState] ?? 'gray'} plain>{t(a.newState)}</Badge></div>}
            </div>
          </div>
        ))}</div>
      </aside>}
    </div>
  )
}
