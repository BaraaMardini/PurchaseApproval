import { api, type PurchaseOrder } from './api'

export const purchaseConfig = {
  base: '/purchase',
  section: 'Purchase',
  partnerLabel: 'Vendor',
  newLabel: 'New RFQ',
  api: api.purchase,
  tabs: [
    { key: 'all', label: 'All', match: () => true },
    { key: 'rfq', label: 'RFQs', match: (o: PurchaseOrder) => o.state === 'draft' || o.state === 'sent' },
    { key: 'approve', label: 'To Approve', match: (o: PurchaseOrder) => o.state === 'to approve' },
    { key: 'orders', label: 'Purchase Orders', match: (o: PurchaseOrder) => o.state === 'purchase' },
    { key: 'cancel', label: 'Cancelled', match: (o: PurchaseOrder) => o.state === 'cancel' },
  ],
}

export type OrderConfig = typeof purchaseConfig
