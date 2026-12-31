import { createContext, useContext, useMemo, useState, type CSSProperties, type ReactNode } from 'react'
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { App, Button, Checkbox, DatePicker, Drawer, Empty, Form, Input, InputNumber, Modal, Popconfirm, Popover, Result, Select, Space, Spin, Switch, Table, TimePicker, Tooltip, Upload, type InputNumberProps, type SelectProps, type TableProps } from 'antd'
import { ArrowDownOutlined, ArrowUpOutlined, DeleteOutlined, FileExcelOutlined, HolderOutlined, PaperClipOutlined, PlusOutlined, SettingOutlined, StarFilled, StarOutlined, UploadOutlined } from '@ant-design/icons'
import { favMax, here, useFavs } from './fav'
import { prefs, usePref } from './prefs'
import { t } from './i18n'
import dayjs, { type Dayjs } from 'dayjs'
import { call, download, type Role } from '../api'

export interface Prop { id: number; code: string; name: string; kind: string; city: string; businessDate: string; checkIn: string; checkOut: string; address: string; phone: string; legalName: string; taxCode: string; purchaseLimit: number }
export interface Session { user: { id: number; userName: string; fullName: string; role: Role }; property: Prop; properties: Prop[]; shift: { id: number; code: string } | null; today: string; grants: string[]; is: (...r: Role[]) => boolean; /** Có ít nhất một trong các quyền; Quản trị chuỗi có mọi quyền. */ can: (...keys: string[]) => boolean; logout: () => void }
export const SessionCtx = createContext<Session>(null!)
export const useSession = () => useContext(SessionCtx)

export function useGet<T = any>(path: string | null, every?: number) { return useQuery<T>({ queryKey: [path], queryFn: () => call<T>('GET', path!), enabled: path !== null, refetchInterval: every }) }
/** Gọi API ghi: báo kết quả và làm mới dữ liệu đang hiển thị. */
export function useSend() {
  const { message } = App.useApp(), qc = useQueryClient()
  const m = useMutation({ mutationFn: (a: { method: string; path: string; body?: unknown }) => call(a.method, a.path, a.body) })
  const send = async <T = any,>(method: string, path: string, body?: unknown, ok: string | null = 'Đã lưu.'): Promise<{ data: T } | null> => {
    try { const data = await m.mutateAsync({ method, path, body }); if (ok) message.success(ok); qc.invalidateQueries(); return { data } }
    catch (e) { message.error((e as Error).message, 6); return null }
  }
  return { send, busy: m.isPending }
}

// ---------- Tên gọi ----------
type M = Record<string, string>
export const roles: M = { Admin: 'Quản trị chuỗi', Manager: 'Quản lý', FrontDesk: 'Lễ tân', Sales: 'Kinh doanh', HkLead: 'Tổ trưởng buồng', Housekeeper: 'Buồng phòng', Technician: 'Kỹ thuật', Waiter: 'Phục vụ', Cashier: 'Thu ngân nhà hàng', Kitchen: 'Bếp, bar', Spa: 'Dịch vụ', Storekeeper: 'Thủ kho', Accountant: 'Kế toán' }
export const resStatus: M = { Hold: 'Giữ chỗ', Confirmed: 'Đã xác nhận', InHouse: 'Đang ở', CheckedOut: 'Đã trả phòng', Cancelled: 'Đã hủy', NoShow: 'Không đến' }
export const stayStatus: M = { Booked: 'Chờ nhận', InHouse: 'Đang ở', Out: 'Đã trả', Cancelled: 'Đã bỏ', NoShow: 'Không đến' }
export const hkStatus: M = { Dirty: 'Bẩn', Cleaning: 'Đang dọn', Clean: 'Sạch', Inspected: 'Đã kiểm' }
export const hkKind: M = { Checkout: 'Khách trả phòng', Stayover: 'Khách đang ở', Deep: 'Tổng vệ sinh', Turndown: 'Dọn tối' }
export const hkTask: M = { Open: 'Chưa dọn', Doing: 'Đang dọn', Done: 'Chờ kiểm', Passed: 'Đã kiểm' }
export const lineKind: M = { Room: 'Tiền phòng', Food: 'Món ăn', Beverage: 'Đồ uống', Minibar: 'Minibar', Spa: 'Spa', Pool: 'Hồ bơi', Tour: 'Tour', Transport: 'Đưa đón', Laundry: 'Giặt ủi', Event: 'Sự kiện', Fee: 'Phí hủy', Damage: 'Bồi thường', Other: 'Khác', Discount: 'Giảm trừ' }
export const payMethod: M = { Cash: 'Tiền mặt', Transfer: 'Chuyển khoản', Card: 'Thẻ', Wallet: 'Ví điện tử', CityLedger: 'Ghi nợ đối tác', Points: 'Điểm thưởng' }
export const payKind: M = { Deposit: 'Đặt cọc', Payment: 'Thanh toán', Refund: 'Hoàn tiền' }
export const folioKind: M = { Reservation: 'Lưu trú', Outlet: 'Nhà hàng', Service: 'Dịch vụ', Event: 'Sự kiện' }
export const meal: M = { RoomOnly: 'Không kèm ăn', Breakfast: 'Bữa sáng', HalfBoard: 'Sáng và tối', FullBoard: 'Ba bữa' }
export const channelKind: M = { Direct: 'Trực tiếp', Website: 'Website', Ota: 'OTA', Agent: 'Đại lý', Corporate: 'Công ty' }
export const partnerKind: M = { Company: 'Công ty', Agent: 'Đại lý du lịch', Ota: 'OTA', Supplier: 'Nhà cung cấp' }
export const ticketStatus: M = { Open: 'Chờ nhận', Doing: 'Đang sửa', Done: 'Đã xong', Cancelled: 'Đã hủy' }
export const priority: M = { High: 'Gấp', Normal: 'Thường', Low: 'Khi rảnh' }
export const requestStatus: M = { Open: 'Mới', Doing: 'Đang làm', Done: 'Đã xong', Cancelled: 'Đã hủy' }
export const orderKind: M = { DineIn: 'Tại bàn', RoomService: 'Phục vụ phòng', Takeaway: 'Mang đi' }
export const orderStatus: M = { Open: 'Đang phục vụ', Closed: 'Đã tính tiền', Cancelled: 'Đã hủy' }
export const dish: M = { Draft: 'Chưa gửi', Sent: 'Chờ làm', Cooking: 'Đang làm', Ready: 'Sẵn sàng', Served: 'Đã phục vụ', Voided: 'Đã hủy' }
export const outletKind: M = { Restaurant: 'Nhà hàng', Bar: 'Quầy bar', RoomService: 'Phục vụ phòng', Cafe: 'Cà phê' }
export const tableStatus: M = { Booked: 'Đã đặt', Seated: 'Đã đến', Cancelled: 'Đã hủy', NoShow: 'Không đến' }
export const moveKind: M = { Receive: 'Nhận hàng mua', Sale: 'Bán món', SaleVoid: 'Hủy món trả lại', Minibar: 'Minibar', TransferOut: 'Chuyển đi', TransferIn: 'Chuyển đến', Issue: 'Xuất dùng', Waste: 'Hủy hàng', Count: 'Kiểm kê', SupplierReturn: 'Trả nhà cung cấp' }
export const purchaseStatus: M = { Pending: 'Chờ duyệt', Approved: 'Chờ nhận hàng', Received: 'Đã nhận đủ', Closed: 'Đã đóng', Cancelled: 'Đã hủy' }
export const serviceKind: M = { Spa: 'Spa', Pool: 'Hồ bơi', Tour: 'Tour', Transport: 'Đưa đón', Laundry: 'Giặt ủi', Other: 'Khác' }
export const serviceStatus: M = { Booked: 'Đã đặt', Doing: 'Đang phục vụ', Done: 'Đã xong', Cancelled: 'Đã hủy', NoShow: 'Không đến' }
export const eventKind: M = { Wedding: 'Tiệc cưới', Conference: 'Hội nghị', Gala: 'Tiệc công ty', Birthday: 'Sinh nhật', Other: 'Khác' }
export const eventStatus: M = { Inquiry: 'Hỏi giá', Tentative: 'Giữ sảnh', Confirmed: 'Đã chốt', Done: 'Đã xong', Cancelled: 'Đã hủy' }
export const taxKind: M = { Standard: 'Thuế thường', Alcohol: 'Rượu bia' }
export const options = (m: M, only?: string[]) => (only ?? Object.keys(m)).map(value => ({ value, label: m[value] }))

// ---------- Trạng thái ----------
const tone: Record<string, string> = { Confirmed: 'ink', InHouse: 'sea', Clean: 'sea', Inspected: 'sea', Ready: 'sea', Passed: 'sea', Received: 'sea', Seated: 'sea', Hold: 'mango', Dirty: 'mango', Pending: 'mango', Tentative: 'mango', Open: 'mango', Sent: 'mango', Inquiry: 'mango', High: 'rose', Cooking: 'ink', Doing: 'ink', Cleaning: 'ink', Approved: 'ink', Booked: 'ink' }
export const Tag = ({ v, m, c }: { v: string; m: M; c?: string }) => <span className={`tag ${c ?? tone[v] ?? 'mute'}`}>{m[v] ?? v}</span>

// ---------- Định dạng ----------
export const d = (v?: string | null) => v ? dayjs(v).format('DD/MM/YYYY') : ''
export const dm = (v?: string | null) => v ? dayjs(v).format('DD/MM') : ''
export const dt = (v?: string | null) => v ? dayjs(v).format('HH:mm DD/MM') : ''
export const hm = (v?: string | null) => v ? dayjs(v).format('HH:mm') : ''
export const ago = (v: string) => { const m = Math.max(0, dayjs().diff(v, 'minute')); return m < 60 ? `${m} phút` : m < 1440 ? `${Math.floor(m / 60)} giờ ${m % 60} phút` : `${Math.floor(m / 1440)} ngày` }
export const q = (v?: number | null) => v == null ? '' : v.toLocaleString('vi-VN', { maximumFractionDigits: 3 })
export const money = (v?: number | null) => v == null ? '' : Math.round(v).toLocaleString('vi-VN')
export const short = (v: number) => Math.abs(v) >= 1e9 ? (v / 1e9).toLocaleString('vi-VN', { maximumFractionDigits: 2 }) + ' tỷ' : Math.abs(v) >= 1e6 ? (v / 1e6).toLocaleString('vi-VN', { maximumFractionDigits: 1 }) + ' tr' : money(v)
export const pct = (v?: number | null) => v == null ? '' : v.toLocaleString('vi-VN', { maximumFractionDigits: 1 }) + '%'
export const iso = (v: Dayjs) => v.format('YYYY-MM-DD')
export const nights = (a: string, b: string) => dayjs(b).diff(a, 'day')
export const fold = (s: string) => s.toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/đ/g, 'd')
export const search = { filterOption: (s: string, o?: any) => fold(String(o?.label)).includes(fold(s)) }

// ---------- Khung ----------
/** Ngôi sao cạnh tiêu đề: thêm, bỏ trang đang xem khỏi danh sách yêu thích. */
function FavStar({ title }: { title: ReactNode }) {
  const f = useFavs(), { message } = App.useApp(), to = here(), on = f.has(to)
  return <Tooltip title={on ? 'Bỏ khỏi trang yêu thích' : f.full ? `Đã đủ ${favMax} trang yêu thích` : 'Thêm vào trang yêu thích'}><Button type="text" className={`favstar ${on ? 'on' : ''}`} aria-pressed={on} aria-label={on ? 'Bỏ khỏi trang yêu thích' : 'Thêm vào trang yêu thích'} disabled={!on && f.full}
    icon={on ? <StarFilled /> : <StarOutlined />} onClick={e => { const name = typeof title === 'string' ? title : (e.currentTarget.closest('.head')?.querySelector('h1')?.textContent ?? to); f.toggle(to, name); message.success(on ? 'Đã bỏ khỏi trang yêu thích.' : 'Đã thêm vào trang yêu thích.') }} /></Tooltip>
}
export const Page = ({ title, extra, children }: { title: ReactNode; extra?: ReactNode; children: ReactNode }) => <><div className="head"><h1>{title}<FavStar title={title} /></h1><Space wrap>{extra}</Space></div>{children}</>
export const Panel = ({ title, extra, children, className = '' }: { title?: ReactNode; extra?: ReactNode; children: ReactNode; className?: string }) => <section className={`panel ${className}`}>{title && <h2><span>{title}</span>{extra}</h2>}{children}</section>
export function Load({ q: x, children }: { q: { error: unknown; data?: any; refetch: () => void }; children: (data: any) => ReactNode }) {
  if (x.data !== undefined) return <>{children(x.data)}</>
  if (x.error) return <Result status="warning" title={(x.error as Error).message} extra={<Button onClick={() => x.refetch()}>Tải lại</Button>} />
  return <div className="spin"><Spin /></div>
}
export const None = ({ text }: { text: ReactNode }) => <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description={text} />
export const Facts = ({ list }: { list: [string, ReactNode][] }) => <dl className="facts">{list.filter(x => x[1] !== null && x[1] !== undefined && x[1] !== '').map(([k, v]) => <div key={k}><dt>{k}</dt><dd>{v}</dd></div>)}</dl>
/** Hỏi một câu trước khi làm, có ô ghi lý do khi cần. */
export function Ask({ title, text, reason, ok, danger, onOk, children, extra }: { title: string; text?: ReactNode; reason?: string; ok: string; danger?: boolean; onOk: (reason: string) => Promise<unknown>; children: (open: () => void) => ReactNode; extra?: ReactNode }) {
  const [open, set] = useState(false), [why, setWhy] = useState(''), [busy, setBusy] = useState(false)
  return <>{children(() => { setWhy(''); set(true) })}<Modal open={open} title={title} okText={ok} cancelText="Quay lại" confirmLoading={busy} okButtonProps={{ danger, disabled: !!reason && !why.trim() }} onCancel={() => set(false)} onOk={async () => { setBusy(true); if (await onOk(why)) set(false); setBusy(false) }} destroyOnHidden>
    {text && <p>{text}</p>}{extra}{reason && <Input.TextArea autoFocus rows={2} maxLength={200} placeholder={reason} aria-label={reason} value={why} onChange={e => setWhy(e.target.value)} />}</Modal></>
}

// ---------- Bảng ----------
export type Col = { title: ReactNode; key?: string; dataIndex?: string; num?: boolean; money?: boolean; render?: (v: any, r: any) => ReactNode; text?: (r: any) => string | number | null; width?: number | string; className?: string; align?: 'right' | 'center'; fixed?: any; onCell?: any }
type GridProps = Omit<TableProps<any>, 'columns'> & { cols: (Col | false | null | undefined)[]; empty?: ReactNode; bar?: ReactNode; file?: string; whole?: () => Promise<any[]>; total?: boolean; id?: string }
async function toExcel(name: string, cols: Col[], rows: any[]) {
  const { default: write } = await import('write-excel-file/browser')
  const list = cols.filter(c => typeof c.title === 'string' && c.title)
  const cell = (c: Col, r: any) => { const raw = c.text ? c.text(r) : c.dataIndex ? r[c.dataIndex] : null; if (raw == null || raw === '') return null; if (typeof raw === 'number') return { value: raw, type: Number, format: '#,##0.###' }; return { value: /^\d{4}-\d\d-\d\dT/.test(raw) ? dayjs(raw).format('HH:mm DD/MM/YYYY') : /^\d{4}-\d\d-\d\d$/.test(raw) ? d(raw) : t(String(raw)), type: String } }
  await (write as any)([list.map(c => ({ value: t(c.title as string), fontWeight: 'bold', backgroundColor: '#E3EFEC' })), ...rows.map(r => list.map(c => cell(c, r)))], { columns: list.map(c => ({ width: c.num || c.money ? 16 : 24 })) }).toFile(`${t(name)} ${dayjs().format('DD-MM-YYYY')}.xlsx`)
}
/** file: tên tệp khi xuất Excel; có thì hiện nút xuất. whole: lấy đủ mọi trang. total: cộng các cột số ở dòng cuối. id: khóa lưu cấu hình cột, mặc định theo trang và tên cột. */
type GridPref = { order?: string[]; hidden?: string[]; widths?: Record<string, number>; size?: number }
const colId = (c: Col, i: number) => String(c.key ?? c.dataIndex ?? i)
const label = (c: Col) => typeof c.title === 'string' ? c.title : ''
const hash = (s: string) => { let h = 5381; for (let i = 0; i < s.length; i++) h = (h * 33) ^ s.charCodeAt(i); return (h >>> 0).toString(36) }
export const pageSizes = [20, 50, 100]
/** Ô tiêu đề cột: kéo để đổi chỗ, kéo mép phải để đổi độ rộng. */
function HeaderCell({ colKey, movable, onMove, onResize, children, className, ...rest }: any) {
  if (!colKey) return <th className={className} {...rest}>{children}</th>
  return <th {...rest} data-col={colKey} className={`${className ?? ''} ${movable ? 'movable' : ''}`} draggable={movable}
    onDragStart={movable ? (e: any) => { e.dataTransfer.setData('text/x-col', colKey); e.dataTransfer.effectAllowed = 'move' } : undefined}
    onDragOver={movable ? (e: any) => { if (e.dataTransfer.types.includes('text/x-col')) { e.preventDefault(); e.currentTarget.classList.add('dropping') } } : undefined}
    onDragLeave={(e: any) => e.currentTarget.classList.remove('dropping')}
    onDrop={movable ? (e: any) => { e.preventDefault(); e.currentTarget.classList.remove('dropping'); const from = e.dataTransfer.getData('text/x-col'); if (from && from !== colKey) onMove(from, colKey) } : undefined}>
    {children}<span className="rz" role="separator" aria-orientation="vertical" aria-label="Kéo để đổi độ rộng cột" draggable={false} onDragStart={(e: any) => { e.preventDefault(); e.stopPropagation() }} onClick={(e: any) => e.stopPropagation()} onMouseDown={(e: any) => { e.preventDefault(); e.stopPropagation(); onResize(e) }} /></th>
}
function ColumnSetup({ list, order, hidden, onChange, onReset }: { list: Col[]; order: string[]; hidden: string[]; onChange: (order: string[], hidden: string[]) => void; onReset: () => void }) {
  const byId = Object.fromEntries(list.map((c, i) => [colId(c, i), c])), [drag, setDrag] = useState<string | null>(null)
  const move = (from: string, to: string) => { const o = order.filter(x => x !== from); o.splice(o.indexOf(to), 0, from); onChange(o, hidden) }
  return <div className="colsetup"><p className="soft">Bỏ chọn để ẩn cột. Kéo dòng, hoặc kéo tiêu đề cột trên bảng, để đổi thứ tự; kéo mép phải tiêu đề để đổi độ rộng.</p>
    <ul>{order.filter(k => byId[k]).map(k => <li key={k} draggable onDragStart={() => setDrag(k)} onDragOver={e => e.preventDefault()} onDrop={() => { if (drag && drag !== k) move(drag, k); setDrag(null) }} className={drag === k ? 'drag' : ''}>
      <HolderOutlined aria-hidden /><Checkbox checked={!hidden.includes(k)} onChange={e => onChange(order, e.target.checked ? hidden.filter(x => x !== k) : [...hidden, k])}>{label(byId[k])}</Checkbox>
      <span className="ud"><Button size="small" type="text" icon={<ArrowUpOutlined />} aria-label="Lên" disabled={order.indexOf(k) === 0} onClick={() => { const i = order.indexOf(k); const o = [...order]; [o[i - 1], o[i]] = [o[i], o[i - 1]]; onChange(o, hidden) }} /><Button size="small" type="text" icon={<ArrowDownOutlined />} aria-label="Xuống" disabled={order.indexOf(k) === order.length - 1} onClick={() => { const i = order.indexOf(k); const o = [...order]; [o[i + 1], o[i]] = [o[i], o[i + 1]]; onChange(o, hidden) }} /></span></li>)}</ul>
    <Space><Button size="small" onClick={() => onChange(order, [])}>Hiện tất cả</Button><Button size="small" onClick={onReset}>Khôi phục mặc định</Button></Space></div>
}
export function Grid({ cols, empty, bar, file, whole, total, id, ...p }: GridProps) {
  const { message } = App.useApp(), [busy, setBusy] = useState(false), [live, setLive] = useState<Record<string, number> | null>(null)
  const all = cols.filter(Boolean) as Col[], rows = (p.dataSource ?? []) as any[]
  const key = `grid:${id ?? hash(location.pathname.replace(/\/\d+/g, '/:id') + '|' + all.map(label).join('|'))}`
  const [cfg, setCfg] = usePref<GridPref>(key, {})
  const ids = all.map(colId), movable = ids.filter((_, i) => label(all[i]))
  const order = [...(cfg.order ?? []).filter(k => movable.includes(k)), ...movable.filter(k => !(cfg.order ?? []).includes(k))]
  const hidden = (cfg.hidden ?? []).filter(k => movable.includes(k) && movable.length > 1)
  const byId = Object.fromEntries(all.map((c, i) => [ids[i], c]))
  const list = [...order.filter(k => !hidden.includes(k)).map(k => byId[k]), ...all.filter((_, i) => !movable.includes(ids[i]))]
  const widths = live ?? cfg.widths ?? {}, resized = Object.keys(widths).length > 0
  const size = cfg.size ?? 50
  const moveCol = (from: string, to: string) => { const o = order.filter(x => x !== from); o.splice(o.indexOf(to), 0, from); setCfg({ ...cfg, order: o }) }
  const resize = (e: MouseEvent, k: string) => {
    const th = (e.target as HTMLElement).closest('th')!, row = th.parentElement!
    const start = Object.fromEntries([...row.querySelectorAll<HTMLElement>('th[data-col]')].map(x => [x.dataset.col!, Math.round(x.getBoundingClientRect().width)]))
    const x0 = e.clientX, w0 = start[k]
    let now = start
    const onMove = (m: MouseEvent) => { now = { ...start, [k]: Math.max(56, w0 + m.clientX - x0) }; setLive(now) }
    const onUp = () => { removeEventListener('mousemove', onMove); removeEventListener('mouseup', onUp); document.body.classList.remove('resizing'); setCfg({ ...cfg, widths: now }); setLive(null) }
    addEventListener('mousemove', onMove); addEventListener('mouseup', onUp); document.body.classList.add('resizing')
  }
  const columns = list.map(({ num, money: m, text: _, ...c }, i) => { const k = colId(c, all.indexOf(list[i])); return { ...c, width: widths[k] ?? c.width, ellipsis: resized && !!widths[k] ? true : undefined, fixed: i > 0 && i === list.length - 1 && !c.title && c.key && innerWidth > 900 ? 'right' as const : undefined, key: k, align: num || m ? 'right' as const : c.align, className: `${c.className ?? ''} ${num || m ? 'num' : ''}`, render: c.render ?? (num ? q : m ? money : undefined), onHeaderCell: () => ({ colKey: k, movable: movable.includes(k), onMove: moveCol, onResize: (e: MouseEvent) => resize(e, k) }) as any } })
  const sum = resized ? list.reduce((a, c, i) => a + (widths[colId(c, all.indexOf(list[i]))] ?? 120), 0) : 0
  const paging = p.pagination !== undefined ? p.pagination : rows.length > pageSizes[0] ? { pageSize: size, showSizeChanger: true, pageSizeOptions: pageSizes, showTotal: (n: number) => `${q(n)} dòng`, onShowSizeChange: (_: number, s: number) => setCfg({ ...cfg, size: s }) } : false
  const setup = movable.length > 2 && <Popover trigger="click" placement="bottomRight" title="Cột hiển thị" content={<ColumnSetup list={all} order={order} hidden={hidden} onChange={(o, h) => setCfg({ ...cfg, order: o, hidden: h })} onReset={() => prefs.reset(key)} />}><Button icon={<SettingOutlined />} aria-label="Cấu hình cột">{hidden.length ? `Cột (${list.length}/${all.length})` : 'Cột'}</Button></Popover>
  return <>{(bar || file || setup) && <div className="bar"><div>{bar}</div><Space wrap>{setup}{file && <Button icon={<FileExcelOutlined />} disabled={!rows.length} loading={busy} onClick={async () => { setBusy(true); try { await toExcel(file, list, whole ? await whole() : rows) } catch (e) { message.error((e as Error).message) } setBusy(false) }}>Xuất Excel</Button>}</Space></div>}
    <Table<any> rowKey="id" size="middle" scroll={{ x: resized ? sum : 'max-content' }} tableLayout={resized ? 'fixed' : undefined} components={{ header: { cell: HeaderCell } }} locale={{ emptyText: <None text={empty ?? 'Chưa có dữ liệu'} /> }} {...(({ pagination, ...x }) => x)(p)} pagination={paging}
      columns={columns}
      summary={total && rows.length ? () => <Table.Summary.Row className="sum">{list.map((c, i) => <Table.Summary.Cell key={i} index={i} align={c.num || c.money ? 'right' : undefined}>{i === 0 ? 'Tổng' : (c.num || c.money) && c.dataIndex ? (c.money ? money : q)(rows.reduce((a, r) => a + (Number(r[c.dataIndex!]) || 0), 0)) : ''}</Table.Summary.Cell>)}</Table.Summary.Row> : undefined} /></>
}
/** Danh sách lấy từng trang từ máy chủ, chọn được 20, 50, 100 dòng mỗi trang. Dùng: <Grid {...list.grid} />. */
export function useList(path: string, first = 50) {
  const [at, setAt] = useState({ path, page: 1 }), page = at.path === path ? at.page : 1
  const [size, setSize] = usePref<number>(`page:${path.split('?')[0]}`, first)
  const url = (p: number, n: number) => `${path}${path.includes('?') ? '&' : '?'}page=${p}&size=${n}`
  const r = useQuery<any>({ queryKey: [url(page, size)], queryFn: () => call('GET', url(page, size)), placeholderData: keepPreviousData })
  const total = r.data?.total ?? 0
  const whole = async () => { const all: any[] = []; for (let p = 1; p <= 100; p++) { const x = await call('GET', url(p, 100)); all.push(...x.items); if (all.length >= x.total) break } return all }
  return { data: r.data, error: r.error, refetch: r.refetch, grid: { loading: r.isLoading, dataSource: r.data?.items, whole, pagination: total > pageSizes[0] ? { current: page, pageSize: size, total, showSizeChanger: true, pageSizeOptions: pageSizes, showTotal: (n: number) => `${q(n)} dòng`, onChange: (p: number, s: number) => { if (s !== size) { setSize(s); setAt({ path, page: 1 }) } else setAt({ path, page: p }) } } : false as const } }
}

// ---------- Ô nhập ----------
export const Num = (p: InputNumberProps<number>) => <InputNumber<number> controls={false} style={{ width: '100%' }} {...p} formatter={v => { if (v == null) return ''; const [a, b] = `${v}`.split('.'); return a.replace(/\B(?=(\d{3})+(?!\d))/g, '.') + (b === undefined ? '' : ',' + b) }} parser={v => Number((v ?? '').replaceAll('.', '').replace(',', '.').replace(/[^\d.-]/g, ''))} />
export const DateIn = ({ value, onChange, allowClear = false, ...p }: { value?: string | null; onChange?: (v: string | null) => void; allowClear?: boolean; disabled?: boolean; id?: string; min?: string }) => <DatePicker format="DD/MM/YYYY" style={{ width: '100%', minWidth: 130 }} allowClear={allowClear} id={p.id} disabled={p.disabled} minDate={p.min ? dayjs(p.min) : undefined} value={value ? dayjs(value) : null} onChange={v => onChange?.(v ? iso(v) : null)} />
export const TimeIn = ({ value, onChange, id }: { value?: string; onChange?: (v: string) => void; id?: string }) => <TimePicker id={id} format="HH:mm" minuteStep={5} allowClear={false} needConfirm={false} style={{ width: '100%' }} value={value ? dayjs('2000-01-01T' + value) : null} onChange={v => v && onChange?.(v.format('HH:mm:ss'))} />
export const StampIn = ({ value, onChange, id }: { value?: string; onChange?: (v: string) => void; id?: string }) => <DatePicker id={id} showTime={{ format: 'HH:mm', minuteStep: 5 }} format="HH:mm DD/MM/YYYY" allowClear={false} needConfirm={false} style={{ width: '100%' }} value={value ? dayjs(value) : null} onChange={v => v && onChange?.(v.format('YYYY-MM-DDTHH:mm:00') + '+07:00')} />
export function Pick({ from, label = x => x.name, only, ...p }: SelectProps & { from: string; label?: (x: any) => string; only?: (x: any) => boolean }) {
  const list = useGet<any[]>(from).data ?? []
  return <Select placeholder="Chọn" popupMatchSelectWidth={false} style={{ width: '100%' }} {...p} showSearch={search} options={list.filter(x => (x.isActive !== false && (!only || only(x))) || x.id === p.value).map(x => ({ value: x.id, label: label(x) }))} />
}
export function usePeriod(first: [Dayjs, Dayjs]) {
  const [r, set] = useState(first), now = dayjs()
  return { from: iso(r[0]), to: iso(r[1]), qs: `from=${iso(r[0])}&to=${iso(r[1])}`, picker: <DatePicker.RangePicker value={r} allowClear={false} format="DD/MM/YYYY" onChange={v => v && set(v as [Dayjs, Dayjs])} presets={[{ label: 'Hôm nay', value: [now, now] }, { label: '7 ngày qua', value: [now.subtract(6, 'day'), now] }, { label: 'Tháng này', value: [now.startOf('month'), now] }, { label: 'Tháng trước', value: [now.subtract(1, 'month').startOf('month'), now.subtract(1, 'month').endOf('month')] }]} /> }
}

// ---------- Danh mục thêm, sửa ----------
export type FieldDef = { name: string; label: string; kind?: 'text' | 'area' | 'num' | 'money' | 'switch' | 'date' | 'time' | 'select' | 'tags' | 'pick' | 'custom'; options?: { value: any; label: string }[]; from?: string; pickLabel?: (x: any) => string; only?: (x: any) => boolean; multiple?: boolean; required?: boolean; half?: boolean; hint?: ReactNode; first?: any; render?: (form: any) => ReactNode; suffix?: string }
export const FieldItem = ({ f, form }: { f: FieldDef; form?: any }) => {
  if (f.kind === 'custom') return <div className="full">{f.render!(form)}</div>
  const c = f.kind === 'area' ? <Input.TextArea autoSize={{ minRows: 2, maxRows: 6 }} /> : f.kind === 'num' || f.kind === 'money' ? <Num suffix={f.kind === 'money' ? 'đ' : f.suffix} /> : f.kind === 'switch' ? <Switch /> : f.kind === 'date' ? <DateIn allowClear={!f.required} /> : f.kind === 'time' ? <TimeIn /> : f.kind === 'select' ? <Select options={f.options} showSearch={search} mode={f.multiple ? 'multiple' : undefined} /> : f.kind === 'tags' ? <Select mode="tags" options={f.options} tokenSeparators={[',']} /> : f.kind === 'pick' ? <Pick from={f.from!} label={f.pickLabel} only={f.only} allowClear={!f.required} mode={f.multiple ? 'multiple' : undefined} /> : <Input />
  return <Form.Item className={f.half ? '' : 'full'} name={f.name} label={f.label} valuePropName={f.kind === 'switch' ? 'checked' : 'value'} extra={f.hint} rules={f.required ? [{ required: true, message: `Nhập ${f.label.toLowerCase()}` }] : undefined}>{c}</Form.Item>
}
export function EditForm({ open, title, value, fields, onClose, onSave, wide }: { open: boolean; title: string; value: any; fields: FieldDef[]; onClose: () => void; onSave: (v: any) => Promise<unknown>; wide?: boolean }) {
  const [form] = Form.useForm(), [busy, setBusy] = useState(false)
  const start = useMemo(() => ({ ...Object.fromEntries(fields.filter(f => f.first !== undefined).map(f => [f.name, f.first])), ...value }), [value, open])
  return <Drawer open={open} title={title} size={wide ? 760 : 520} onClose={onClose} destroyOnHidden footer={<Space><Button type="primary" loading={busy} onClick={() => form.submit()}>Lưu</Button><Button onClick={onClose}>Đóng</Button></Space>}>
    <Form form={form} layout="vertical" className="form2" initialValues={start} onFinish={async v => { setBusy(true); if (await onSave({ ...value, ...form.getFieldsValue(true), ...v })) onClose(); setBusy(false) }}>{fields.map(f => <FieldItem key={f.name} f={f} form={form} />)}</Form></Drawer>
}
/** Trang danh mục: bảng, nút thêm, ngăn sửa. */
export function Catalog({ path, name, cols, fields, can = true, wide, blank = {}, remove, filter, bar, extra, images }: { path: string; name: string; cols: (Col | false)[]; fields: FieldDef[]; can?: boolean; wide?: boolean; blank?: any; remove?: boolean; filter?: (x: any) => boolean; bar?: ReactNode; extra?: (x: any) => ReactNode; images?: string }) {
  const list = useGet<any[]>(path), { send } = useSend(), [edit, setEdit] = useState<any>(null), base = path.split('?')[0]
  return <><Grid loading={list.isLoading} dataSource={filter ? list.data?.filter(filter) : list.data} bar={<Space wrap>{can && <Button type="primary" icon={<PlusOutlined />} onClick={() => setEdit({ ...blank, isActive: true })}>Thêm {name}</Button>}{bar}</Space>}
    cols={[...cols, { title: '', key: 'x', align: 'right', render: (_, x) => <Space>{extra?.(x)}{can && <Button size="small" onClick={() => setEdit(x)}>Sửa</Button>}{can && remove && <Popconfirm title={`Xóa ${name} này?`} okText="Xóa" cancelText="Quay lại" onConfirm={() => send('DELETE', `${base}/${x.id}`, undefined, 'Đã xóa.')}><Button size="small" danger icon={<DeleteOutlined />} aria-label="Xóa" /></Popconfirm>}</Space> }]} />
    <EditForm open={!!edit} wide={wide} title={edit?.id ? `Sửa ${name}` : `Thêm ${name}`} value={edit} fields={[...fields, ...(images && edit?.id ? [{ name: '_img', label: '', kind: 'custom' as const, render: () => <Attach owner={`${images}:${edit.id}`} image /> }] : [])]} onClose={() => setEdit(null)} onSave={v => send(edit.id ? 'PUT' : 'POST', edit.id ? `${base}/${edit.id}` : base, v)} /></>
}
export const active: Col = { title: 'Đang dùng', dataIndex: 'isActive', render: v => v ? 'Có' : <span className="mute">Đã tắt</span>, text: r => r.isActive ? 'Có' : 'Không' }

/** Ảnh, tệp của một đối tượng. image: ảnh hiện công khai trên website. */
export function Attach({ owner, image, canAdd = true }: { owner: string; image?: boolean; canAdd?: boolean }) {
  const { message } = App.useApp(), list = useGet<any[]>(`/files?owner=${owner}`), { send } = useSend(), [busy, setBusy] = useState(false)
  if (!canAdd && !list.data?.length) return null
  return <div className="files">{image && <b>Ảnh trên website và app</b>}<Space wrap>{list.data?.map(f => image ? <span className="thumb" key={f.id}><img src={`/api/images/${f.id}`} alt={f.name} /><Button size="small" danger icon={<DeleteOutlined />} aria-label={`Xóa ${f.name}`} onClick={() => send('DELETE', `/files/${f.id}`, undefined, 'Đã xóa.')} /></span> : <Button key={f.id} icon={<PaperClipOutlined />} onClick={() => download(f.id, f.name).catch(e => message.error(e.message))}>{f.name}</Button>)}
    {canAdd && <Upload showUploadList={false} accept={image ? 'image/*' : undefined} multiple customRequest={async ({ file }) => { setBusy(true); try { const b = new FormData(); b.append('file', file as File); await call('POST', `/files?owner=${owner}`, b); await list.refetch() } catch (e) { message.error((e as Error).message) } setBusy(false) }}><Button icon={<UploadOutlined />} loading={busy}>{image ? 'Tải ảnh lên' : 'Đính kèm'}</Button></Upload>}</Space></div>
}

// ---------- Thu tiền ----------
/** Chọn ghi vào phòng hoặc thu ngay; dùng cho nhà hàng và dịch vụ. */
export function Settle({ open, title, amount, stayId, canPay = true, onClose, onOk }: { open: boolean; title: string; amount: number; stayId?: number | null; canPay?: boolean; onClose: () => void; onOk: (v: any) => Promise<unknown> }) {
  const [way, setWay] = useState<string>(), [stay, setStay] = useState<number>(), [ref, setRef] = useState(''), [partner, setPartner] = useState<number>(), [busy, setBusy] = useState(false)
  const inHouse = useGet<any[]>(open ? '/stays/in-house' : null), picked = way ?? (stayId ? 'Room' : undefined), room = stay ?? stayId ?? undefined
  return <Modal open={open} title={title} onCancel={onClose} okText={picked === 'Room' ? 'Ghi vào phòng' : 'Thu tiền'} cancelText="Quay lại" confirmLoading={busy} okButtonProps={{ disabled: !picked || picked === 'Room' && !room || picked === 'CityLedger' && !partner }} afterClose={() => { setWay(undefined); setStay(undefined); setRef('') }}
    onOk={async () => { setBusy(true); if (await onOk(picked === 'Room' ? { stayId: room } : { method: picked, ref, partnerId: partner })) onClose(); setBusy(false) }}>
    <p className="big">{money(amount)} đ</p><div className="ways">{[['Room', 'Ghi vào phòng'], ...(canPay ? ['Cash', 'Card', 'Transfer', 'Wallet', 'CityLedger'].map(k => [k, payMethod[k]]) : [])].map(([k, v]) => <Button key={k} size="large" type={picked === k ? 'primary' : 'default'} aria-pressed={picked === k} onClick={() => setWay(k)}>{v}</Button>)}</div>
    {picked === 'Room' && <Select autoFocus style={{ width: '100%' }} size="large" placeholder="Tìm số phòng hoặc tên khách" value={room} onChange={setStay} showSearch={search} options={inHouse.data?.map(s => ({ value: s.id, label: `${s.room}, ${s.guest}` }))} />}
    {picked === 'CityLedger' && <Pick from="/partners" value={partner} onChange={setPartner} only={x => x.kind !== 'Supplier'} />}{picked && ['Card', 'Transfer', 'Wallet'].includes(picked) && <Input placeholder="Mã giao dịch (nếu có)" value={ref} onChange={e => setRef(e.target.value)} />}</Modal>
}
export function PayModal({ open, title, amount, kinds = ['Payment'], partnerId, onClose, onOk }: { open: boolean; title: string; amount: number; kinds?: string[]; partnerId?: number | null; onClose: () => void; onOk: (v: any) => Promise<unknown> }) {
  const [form] = Form.useForm(), [busy, setBusy] = useState(false), kind = Form.useWatch('kind', form), method = Form.useWatch('method', form)
  return <Modal open={open} title={title} onCancel={onClose} okText={kind === 'Refund' ? 'Hoàn tiền' : 'Thu tiền'} cancelText="Quay lại" confirmLoading={busy} onOk={() => form.submit()} destroyOnHidden><Form form={form} layout="vertical" initialValues={{ kind: kinds[0], method: partnerId ? 'CityLedger' : 'Card', amount: amount > 0 ? amount : undefined, partnerId }} onFinish={async v => { setBusy(true); if (await onOk(v)) onClose(); setBusy(false) }}>
    {kinds.length > 1 ? <Form.Item name="kind" label="Loại phiếu"><Select options={options(payKind, kinds)} /></Form.Item> : <Form.Item name="kind" hidden><Input /></Form.Item>}
    <Form.Item name="method" label="Hình thức"><Select options={options(payMethod, kind === 'Refund' ? ['Cash', 'Transfer', 'Card', 'Wallet'] : undefined)} /></Form.Item>
    {method === 'CityLedger' && <Form.Item name="partnerId" label="Đối tác ghi nợ" rules={[{ required: true, message: 'Chọn đối tác' }]}><Pick from="/partners" only={x => x.kind !== 'Supplier'} /></Form.Item>}
    <Form.Item name="amount" label="Số tiền" rules={[{ required: true, message: 'Nhập số tiền' }]}><Num suffix="đ" autoFocus /></Form.Item><Form.Item name="ref" label="Mã giao dịch, ghi chú"><Input maxLength={100} /></Form.Item></Form></Modal>
}

// ---------- Biểu đồ nhỏ ----------
/** Cột theo ngày; một chuỗi số, nhãn ở cột đang trỏ và cột cao nhất. */
export function Columns({ data, format = short, label, height = 150 }: { data: { key: string; value: number; name: string; soft?: boolean }[]; format?: (n: number) => string; label: string; height?: number }) {
  const [on, set] = useState<number | null>(null), max = Math.max(1, ...data.map(x => x.value)), top = data.findIndex(x => x.value === max), at = on ?? top
  return <figure className="cols" role="img" aria-label={`${label}: ${data.map(x => `${x.name} ${format(x.value)}`).join(', ')}`} style={{ '--h': `${height}px` } as CSSProperties} onMouseLeave={() => set(null)}>{data.map((x, i) => <div key={x.key} onMouseEnter={() => set(i)} className={i === at ? 'on' : ''}>{i === at && <b>{format(x.value)}</b>}<i className={x.soft ? 'soft' : ''} style={{ height: `${x.value / max * 100}%` }} />{(data.length <= 16 || i % Math.ceil(data.length / 12) === 0) && <span>{x.name}</span>}</div>)}</figure>
}
export const Bars = ({ data, format = money }: { data: { name: ReactNode; value: number }[]; format?: (n: number) => string }) => { const max = Math.max(1, ...data.map(x => x.value)); return <div className="hbars">{data.map((x, i) => <div key={i}><span>{x.name}</span><i><b style={{ width: `${Math.max(0, x.value) / max * 100}%` }} /></i><span className="num">{format(x.value)}</span></div>)}</div> }
export const Toggle = ({ value, onChange, children }: { value: boolean; onChange: (v: boolean) => void; children: ReactNode }) => <Checkbox checked={value} onChange={e => onChange(e.target.checked)}>{children}</Checkbox>

// ---------- Phân quyền ----------
export type Feature = { key: string; group: string; name: string; actions: { key: string; name: string; roles: string[] }[] }
/** Danh mục quyền theo tính năng, lấy từ máy chủ. */
export function useCatalog() {
  const q = useGet<{ features: Feature[]; roles: { key: string; name: string }[] }>('/perms/catalog')
  const features = q.data?.features ?? []
  const names: Record<string, string> = Object.fromEntries(features.flatMap(f => [[f.key, f.name], ...f.actions.map(a => [a.key, `${f.name}: ${a.name.toLowerCase()}`])]))
  return { features, names: { auth: 'Đăng nhập', ...names } as Record<string, string>, loading: q.isLoading }
}
