import { useEffect, useState } from 'react'
import { Save, ShieldCheck, ShoppingCart } from 'lucide-react'
import { api, type Settings as S } from '../api'
import { useApp } from '../app'
import { useCrumbs } from '../layout'
import { Banner, Button, Empty, Skeleton, Switch } from '../ui'

export function Settings() {
  const { me, notify, fail, refresh, t } = useApp()
  const [settings, setSettings] = useState<S | null>(null)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState(false)
  useCrumbs([{ label: t('Configuration') }, { label: t('Settings') }])
  useEffect(() => {
    let active = true
    api.settings().then(x => { if (active) setSettings(x) }).catch(e => { if (active) { setError(true); fail(e) } })
    return () => { active = false }
  }, [fail])

  if (error) return <div className="card"><Empty title={t('Could not load settings')} /></div>
  if (!settings) return <div className="card"><Skeleton /></div>
  const admin = !!me?.isAdmin
  const save = async () => {
    setSaving(true)
    try { setSettings(await api.saveSettings(settings)); notify('ok', 'Settings saved'); refresh() }
    catch (e) { fail(e) } finally { setSaving(false) }
  }
  return <>
    <div className="page-head">
      <div><h1 className="page-title">{t('Settings')}</h1><p className="page-sub">{t('currency')} {settings.currency}</p></div>
      <Button variant="primary" icon={<Save size={16} />} loading={saving} disabled={!admin} onClick={save}>{t('Save')}</Button>
    </div>
    {!admin && <Banner tone="info" title={t('Read only')}>{t('Only purchase managers can change these settings.')}</Banner>}
    <div className="grid-2 mt">
      <div className="card">
        <div className="card-head"><h3 className="card-title"><ShoppingCart size={17} />{t('Purchase')}</h3></div>
        <div className="setting">
          <Switch disabled={!admin} checked={settings.poDoubleValidation === 'two_step'}
            onChange={v => setSettings({ ...settings, poDoubleValidation: v ? 'two_step' : 'one_step' })} />
          <div className="setting-text"><b>{t('Purchase Order Approval')}</b>
            <p>{t('Require approval at or above the minimum amount.')}</p>
            {settings.poDoubleValidation === 'two_step' && <div className="setting-extra">
              <label className="muted small" htmlFor="approval-threshold">{t('Minimum amount')}</label>
              <input id="approval-threshold" className="input" style={{ width: 140 }} type="number" min="0" step="0.01"
                disabled={!admin} value={settings.poDoubleValidationAmount}
                onChange={e => setSettings({ ...settings, poDoubleValidationAmount: Number(e.target.value) })} />
              <span className="muted small">{settings.currency}</span>
            </div>}
          </div>
        </div>
      </div>
      <div className="card">
        <div className="card-head"><h3 className="card-title"><ShieldCheck size={17} />{t('Independent purchase approval')}</h3></div>
        <div className="setting">
          <Switch disabled={!admin} checked={settings.preventPurchaseSelfApproval}
            onChange={v => setSettings({ ...settings, preventPurchaseSelfApproval: v })} />
          <div className="setting-text"><b>{t('Prevent self-approval')}</b>
            <p>{t('For two-step orders at or above the threshold, a manager cannot approve an order they created. A different manager can complete the approval.')}</p>
          </div>
        </div>
      </div>
    </div>
  </>
}
