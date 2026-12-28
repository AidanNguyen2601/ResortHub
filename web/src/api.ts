export type Role = 'Admin' | 'Manager' | 'FrontDesk' | 'Sales' | 'HkLead' | 'Housekeeper' | 'Technician' | 'Waiter' | 'Cashier' | 'Kitchen' | 'Spa' | 'Storekeeper' | 'Accountant'

const read = (k: string) => { try { return localStorage.getItem(k) } catch { return null } }
const write = (k: string, v: string | null) => { try { v === null ? localStorage.removeItem(k) : localStorage.setItem(k, v) } catch { /* trình duyệt chặn lưu trữ */ } }
export const store = { get: read, set: write }
export const token = { get: () => read('resort.token'), set: (t: string | null) => write('resort.token', t) }
export const property = { get: () => read('resort.property'), set: (id: number) => write('resort.property', String(id)) }
let onExpired = () => {}
export const setOnExpired = (f: () => void) => { onExpired = f }

async function raw(method: string, path: string, body?: unknown, open = false) {
  const headers: Record<string, string> = {}
  const t = open ? null : token.get()
  if (t) { headers.Authorization = `Bearer ${t}`; const p = property.get(); if (p) headers['X-Property'] = p }
  if (read('resort.lang') === 'en') headers['X-Lang'] = 'en'
  const isForm = body instanceof FormData
  if (body !== undefined && !isForm) headers['Content-Type'] = 'application/json'
  let res: Response
  try { res = await fetch('/api' + path, { method, headers, body: body === undefined ? undefined : isForm ? body : JSON.stringify(body) }) }
  catch { throw new Error(headers['X-Lang'] ? 'Cannot reach the server. Check your connection.' : 'Không kết nối được máy chủ.') }
  if (!res.ok) {
    if (res.status === 401 && t) onExpired()
    const msg = await res.json().then(j => j.message).catch(() => null)
    throw new Error(msg ?? (res.status === 403 ? 'Bạn không có quyền xem nội dung này.' : res.status === 401 ? 'Phiên đăng nhập đã hết hạn.' : headers['X-Lang'] ? 'Something went wrong. Please try again.' : 'Có lỗi xảy ra, vui lòng thử lại.'))
  }
  return res
}
const parse = async (r: Response) => { const s = await r.text(); return s ? JSON.parse(s) : undefined }
export const call = async <T = any>(method: string, path: string, body?: unknown): Promise<T> => parse(await raw(method, path, body))
/** Gọi phần công khai của website, không kèm phiên nhân viên. */
export const open = async <T = any>(method: string, path: string, body?: unknown): Promise<T> => parse(await raw(method, '/public' + path, body, true))
export async function download(id: string, name: string) { save(await (await raw('GET', `/files/${id}`)).blob(), name) }
export function save(blob: Blob, name: string) {
  const a = document.createElement('a')
  a.href = URL.createObjectURL(blob); a.download = name; a.click()
  setTimeout(() => URL.revokeObjectURL(a.href), 10_000)
}
