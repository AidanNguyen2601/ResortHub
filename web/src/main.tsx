import { StrictMode, Suspense, lazy } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import 'dayjs/locale/vi'
import '@fontsource-variable/bricolage-grotesque/index.css'
import '@fontsource/be-vietnam-pro/400.css'
import '@fontsource/be-vietnam-pro/500.css'
import '@fontsource/be-vietnam-pro/600.css'

// Khách không phải tải mã của trang quản lý, và ngược lại.
const Admin = lazy(() => import('./admin/App'))
const Site = lazy(() => import('./site/Site'))
const client = new QueryClient({ defaultOptions: { queries: { retry: false, staleTime: 10_000 } } })
const staff = location.pathname === '/admin' || location.pathname.startsWith('/admin/')

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <QueryClientProvider client={client}>
      <Suspense>{staff ? <BrowserRouter basename="/admin"><Admin /></BrowserRouter> : <BrowserRouter><Site /></BrowserRouter>}</Suspense>
    </QueryClientProvider>
  </StrictMode>,
)
