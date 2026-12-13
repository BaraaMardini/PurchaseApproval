export type User = { id: number; name: string; jobTitle: string; isAdmin: boolean; groups: string[] }
export type Activity = { id: number; date: string; authorName: string; body: string; oldState?: string; newState?: string }
export type LineInput = { productId: number | null; quantity: number; priceUnit: number | null; taxRate: number }
export type OrderLine = {
  id: number; name: string; quantity: number; priceUnit: number; taxRate: number; priceSubtotal: number
}
export type PurchaseOrder = {
  id: number; name: string; state: string; stateLabel: string; partnerId: number; partnerName: string
  userId: number; userName: string; dateOrder: string; approvedAt?: string; amountUntaxed: number
  amountTax: number; amountTotal: number; currency: string; lines: OrderLine[]; history: Activity[]
}
export type AnyOrder = PurchaseOrder
export type Settings = {
  currency: string; poDoubleValidation: 'one_step' | 'two_step'
  poDoubleValidationAmount: number; preventPurchaseSelfApproval: boolean
}

export const GROUPS: Record<string, string> = {
  'purchase.group_purchase_user': 'Purchase · User',
  'purchase.group_purchase_manager': 'Purchase · Administrator',
}

export class ApiError extends Error {
  status: number
  code: string
  constructor(status: number, code: string, message: string) {
    super(message)
    this.status = status
    this.code = code
  }
}

let currentUserId = (() => {
  try {
    const id = Number(localStorage.getItem('purchaseApproval.userId'))
    return Number.isInteger(id) && id > 0 ? id : 1
  } catch { return 1 }
})()
export const getUserId = () => currentUserId
export const setUserId = (id: number) => {
  currentUserId = id
  try { localStorage.setItem('purchaseApproval.userId', String(id)) } catch { /* private mode */ }
}

type Result<T> = { data?: T; message?: string; errorType?: number; title?: string }

async function call<T>(method: string, url: string, body?: unknown, emptyList?: T): Promise<T> {
  let res: Response
  try {
    res = await fetch('/api' + url, {
      method,
      headers: { 'Content-Type': 'application/json', 'X-User-Id': String(currentUserId) },
      body: body === undefined ? undefined : JSON.stringify(body),
    })
  } catch {
    throw new ApiError(0, 'Network', 'Could not reach the purchase API.')
  }
  const result = await res.json().catch(() => null) as Result<T> | null
  if (res.status === 404 && result?.errorType === 2 && emptyList !== undefined) return emptyList
  if (!res.ok || result?.data == null) {
    throw new ApiError(res.ok ? 502 : res.status, String(result?.errorType ?? 'Error'),
      result?.message ?? result?.title ?? 'Could not reach the purchase API.')
  }
  return result.data
}

type LookupUser = { id: number; name: string; isManager: boolean }
type Lookups = {
  vendors: { id: number; name: string }[]
  products: { id: number; code: string; name: string; unitPrice: number }[]
}
type RawOrder = {
  id: number; name: string; statusCode: string; statusName: string; vendorID: number; vendorName: string
  createdByUserID: number; createdByUserName: string; createdAt: string; approvedAt?: string
  amountUntaxed: number; amountTax: number; amountTotal: number; currencyCode: string
  lines?: { id: number; productName: string; quantity: number; unitPrice: number; taxRate: number; lineUntaxed: number }[]
  history?: { id: number; createdAt: string; actorUserName: string; action: string; fromStatusCode?: string; toStatusCode?: string }[]
}
type RawSettings = {
  currencyCode: string; approvalMode: Settings['poDoubleValidation']
  approvalThreshold: number; preventSelfApproval: boolean
}
const utc = (value: string) => /(?:Z|[+-]\d{2}:\d{2})$/i.test(value) ? value : value + 'Z'
const order = (o: RawOrder): PurchaseOrder => ({
  id: o.id, name: o.name, state: o.statusCode, stateLabel: o.statusName,
  partnerId: o.vendorID, partnerName: o.vendorName ?? '', userId: o.createdByUserID,
  userName: o.createdByUserName ?? '', dateOrder: utc(o.createdAt), approvedAt: o.approvedAt ? utc(o.approvedAt) : undefined,
  amountUntaxed: o.amountUntaxed, amountTax: o.amountTax, amountTotal: o.amountTotal, currency: o.currencyCode,
  lines: (o.lines ?? []).map(l => ({
    id: l.id, name: l.productName, quantity: l.quantity, priceUnit: l.unitPrice, taxRate: l.taxRate, priceSubtotal: l.lineUntaxed,
  })),
  history: (o.history ?? []).map(h => ({
    id: h.id, date: utc(h.createdAt), authorName: h.actorUserName ?? '', body: h.action,
    oldState: h.fromStatusCode, newState: h.toStatusCode,
  })),
})
const settings = (s: RawSettings): Settings => ({
  currency: s.currencyCode, poDoubleValidation: s.approvalMode,
  poDoubleValidationAmount: s.approvalThreshold, preventPurchaseSelfApproval: s.preventSelfApproval,
})
const purchase = {
  list: async () => (await call<RawOrder[]>('GET', '/purchase-orders/all', undefined, [])).map(order),
  get: async (id: number) => order(await call<RawOrder>('GET', '/purchase-orders/' + id)),
  create: ({ vendorId, lines }: { vendorId: number; lines: LineInput[] }) =>
    call<{ id: number }>('POST', '/purchase-orders', {
      vendorID: vendorId, lines: lines.map(l => ({
        productID: l.productId, quantity: l.quantity, unitPrice: l.priceUnit, taxRate: l.taxRate,
      })),
    }),
  action: (id: number, action: string) => call<RawOrder>('POST', `/purchase-orders/${id}/${action}`),
}
export const api = {
  lookups: async (): Promise<Lookups> => {
    const [vendors, products] = await Promise.all([
      call<Lookups['vendors']>('GET', '/vendors'),
      call<Lookups['products']>('GET', '/products'),
    ])
    return { vendors, products }
  },
  users: async (): Promise<User[]> => (await call<LookupUser[]>('GET', '/users')).map(u => ({
    id: u.id, name: u.name, jobTitle: u.isManager ? 'Purchase Manager' : 'Buyer',
    isAdmin: u.isManager, groups: [u.isManager ? 'purchase.group_purchase_manager' : 'purchase.group_purchase_user'],
  })),
  settings: async () => settings(await call<RawSettings>('GET', '/purchase-settings')),
  saveSettings: async (s: Settings) => settings(await call<RawSettings>('PUT', '/purchase-settings', {
    approvalMode: s.poDoubleValidation, approvalThreshold: s.poDoubleValidationAmount,
    preventSelfApproval: s.preventPurchaseSelfApproval,
  })),
  purchase,
}
