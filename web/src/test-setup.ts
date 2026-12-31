import '@testing-library/jest-dom/vitest'
import { afterEach, vi } from 'vitest'

// Chỉ áp cho môi trường jsdom: bù các API antd dùng mà jsdom chưa có, chặn gọi mạng thật.
if (typeof window !== 'undefined') {
  const { cleanup } = await import('@testing-library/react')
  afterEach(() => { cleanup(); localStorage.clear(); history.replaceState(null, '', '/') })
  window.matchMedia ??= ((q: string) => ({ matches: false, media: q, onchange: null, addListener() {}, removeListener() {}, addEventListener() {}, removeEventListener() {}, dispatchEvent: () => false })) as any
  globalThis.ResizeObserver ??= class { observe() {} unobserve() {} disconnect() {} } as any
  // Thiết lập riêng được ghi lên máy chủ sau 0,7 giây; trong kiểm thử trả về rỗng.
  vi.stubGlobal('fetch', vi.fn(async () => new Response('', { status: 200 })))
}
