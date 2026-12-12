import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter, Route, Routes, useLocation } from 'react-router-dom'
import { AppProvider, useApp } from './app'
import { Layout } from './layout'
import { purchaseConfig } from './orders'
import { Dashboard } from './pages/Dashboard'
import { OrderForm } from './pages/OrderForm'
import { OrderList } from './pages/OrderList'
import { Settings } from './pages/Settings'
import './index.css'

function Routed() {
  const { userId } = useApp()
  const location = useLocation()
  return (
    <Layout>
      {/* key = user: every page reloads its data when the user is switched */}
      <Routes key={userId}>
        <Route path="/" element={<Dashboard />} />
        <Route path="/purchase/rfq" element={<OrderList cfg={purchaseConfig} initialTab="rfq" title="Requests for Quotation" />} />
        <Route path="/purchase/approve" element={<OrderList cfg={purchaseConfig} initialTab="approve" title="To Approve" />} />
        <Route path="/purchase/orders" element={<OrderList cfg={purchaseConfig} initialTab="orders" title="Purchase Orders" />} />
        <Route path="/purchase/new" element={<OrderForm key={location.pathname} />} />
        <Route path="/purchase/:id" element={<OrderForm key={location.pathname} />} />
        <Route path="/settings" element={<Settings />} />
      </Routes>
    </Layout>
  )
}

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <AppProvider>
      <BrowserRouter><Routed /></BrowserRouter>
    </AppProvider>
  </StrictMode>,
)
