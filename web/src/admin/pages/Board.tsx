import { useState, type CSSProperties, type ReactNode } from 'react'
import { Link } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { App, Button, Dropdown, Form, Input, InputNumber, Modal, Popconfirm, Segmented, Select, Space, Spin } from 'antd'
import { DeleteOutlined, DragOutlined, EditOutlined, MoreOutlined, PlusOutlined, ReloadOutlined, SettingOutlined, StarFilled } from '@ant-design/icons'
import { useFavs } from '../fav'
import { call } from '../../api'
import { Bars, Columns, dm, hkStatus, lineKind, money, None, Page, pct, q as qty, short, useGet, useSession } from '../ui'
import { prefs, usePref } from '../prefs'
import { boardKey, newId, starter, type Widget } from '../board'
import { defaults, ResultView } from './DynReports'

/** Các loại ô; money: cần quyền xem doanh thu, report: cần quyền xem báo cáo động. */
const kinds: { type: string; name: string; text: string; w: number; h: number; need?: string }[] = [
  { type: 'kpi', name: 'Chỉ số', text: 'Một con số lớn: công suất, khách đến, phòng bẩn, việc treo...', w: 1, h: 1 },
  { type: 'forecast', name: 'Công suất 14 ngày tới', text: 'Biểu đồ cột phòng đã đặt theo ngày', w: 2, h: 2 },
  { type: 'revenue7', name: 'Doanh thu 7 ngày', text: 'Doanh thu gồm thuế phí theo ngày kinh doanh', w: 2, h: 2, need: 'today.money' },
  { type: 'todayKinds', name: 'Doanh thu hôm nay theo bộ phận', text: 'Tiền phòng, ăn uống, dịch vụ của ngày kinh doanh', w: 2, h: 2, need: 'today.money' },
  { type: 'hk', name: 'Tình trạng buồng phòng', text: 'Số phòng bẩn, đang dọn, sạch, đã kiểm', w: 2, h: 1 },
  { type: 'todo', name: 'Việc cần làm', text: 'Đơn chờ xác nhận tiền, yêu cầu, sửa chữa, đơn mua, hàng thiếu', w: 2, h: 2 },
  { type: 'arrivals', name: 'Khách đến hôm nay', text: 'Danh sách phòng chờ nhận', w: 2, h: 2 },
  { type: 'departures', name: 'Khách đi hôm nay', text: 'Danh sách phòng trả, kèm số tiền còn nợ', w: 2, h: 2 },
  { type: 'events', name: 'Sự kiện 7 ngày tới', text: 'Tiệc, hội nghị đã giữ sảnh hoặc đã chốt', w: 2, h: 2 },
  { type: 'report', name: 'Báo cáo động', text: 'Bảng, biểu đồ hoặc con số từ một báo cáo động', w: 2, h: 2, need: 'dynreport.view' },
  { type: 'favorites', name: 'Trang yêu thích', text: 'Lối tắt tới các trang bạn đã ghim bằng ngôi sao', w: 1, h: 2 },
  { type: 'note', name: 'Ghi chú', text: 'Ghi chú riêng, ví dụ việc của ca hoặc số điện thoại hay dùng', w: 1, h: 2 },
]
const metrics: Record<string, string> = { occupancy: 'Công suất hôm nay', inHouse: 'Phòng đang ở', arrivals: 'Khách đến chờ nhận', departures: 'Khách đi chưa trả phòng', revenueToday: 'Doanh thu hôm nay', dirty: 'Phòng bẩn', tickets: 'Phiếu sửa đang mở', requests: 'Yêu cầu chưa xử lý', holds: 'Đơn đang giữ chỗ', purchases: 'Đơn mua chờ duyệt', lowStock: 'Mặt hàng dưới mức tối thiểu', feedbacks: 'Đánh giá chưa trả lời' }
const metricLink: Record<string, string> = { arrivals: '/', departures: '/', dirty: '/buong', tickets: '/sua-chua', requests: '/yeu-cau', holds: '/dat-phong', purchases: '/mua-hang', lowStock: '/kho', feedbacks: '/yeu-cau?tab=danh-gia', inHouse: '/so-do', occupancy: '/so-do', revenueToday: '/bao-cao?tab=r' }

function Kpi({ x, metric }: { x: any; metric: string }) {
  const w = x.waiting ?? {}, rev = (x.today ?? []).reduce((a: number, r: any) => a + r.amount, 0)
  const v: Record<string, [ReactNode, ReactNode?]> = {
    occupancy: [pct(x.rooms ? Math.round(1000 * x.inHouse / x.rooms) / 10 : 0), `${x.inHouse}/${x.rooms} phòng`], inHouse: [qty(x.inHouse), `${qty(x.guests)} khách`], arrivals: [qty(x.arrivals.length), `đã nhận ${x.arrived}`], departures: [qty(x.departures.length), `đã trả ${x.departed}`],
    revenueToday: [x.today ? short(rev) : '—', 'gồm thuế phí'], dirty: [qty(x.hk?.Dirty ?? 0), `${x.hk?.Cleaning ?? 0} đang dọn`], tickets: [qty(w.tickets)], requests: [qty(w.requests)], holds: [qty(w.holds), `${w.claims} báo đã chuyển`], purchases: [qty(w.purchases)], lowStock: [qty(w.lowStock)], feedbacks: [qty(w.feedbacks)],
  }
  const [val, sub] = v[metric] ?? ['']
  return <Link to={metricLink[metric] ?? '/'}><div className="val">{val}</div>{sub && <small>{sub}</small>}</Link>
}
function Rows({ list, empty, kind }: { list: any[]; empty: string; kind: 'in' | 'out' }) {
  if (!list.length) return <None text={empty} />
  return <div className="rows">{list.map(r => <Link key={r.id} to={`/dat-phong/${r.reservationId}`}><span className="room">{r.room ?? '—'}</span><span><b>{r.guest}</b>{r.vip && ' · VIP'}<small>{kind === 'in' ? `${r.type}, ${r.adults} người lớn${r.arrivalTime ? `, đến ${r.arrivalTime}` : ''}` : r.code}</small></span>{kind === 'out' && r.balance > 0 ? <span className="rose num">{money(r.balance)}</span> : <small>{kind === 'in' && r.hk ? hkStatus[r.hk] : ''}</small>}</Link>)}</div>
}
function ReportBox({ o }: { o: Record<string, any> }) {
  const s = useSession(), def = useGet<any>(o.report ? `/dyn-reports/${o.report}` : null)
  const values = def.data ? defaults(def.data.params, s.property.businessDate) : null
  const run = useQuery<any>({ queryKey: ['dyn-run', o.report, values], queryFn: () => call('POST', `/dyn-reports/${o.report}/run`, { values }), enabled: !!values, staleTime: 60_000, refetchInterval: 300_000 })
  if (!o.report) return <None text="Chọn báo cáo trong phần cài đặt của ô" />
  if (def.error || run.error) return <p className="rose">{((def.error ?? run.error) as Error).message}</p>
  if (!run.data) return <div className="spin" style={{ padding: 20 }}><Spin /></div>
  const r = run.data
  if (o.view === 'number') { const c = r.columns.find((c: any) => c.type === 'number'); const v = c ? r.rows.reduce((a: number, x: any) => a + (Number(x[c.key]) || 0), 0) : r.rows.length; return <Link to={`/bao-cao-dong/${o.report}`} className="kpibox"><div className="val">{(def.data.columns ?? []).some((x: any) => x.name === c?.name && x.money) ? short(v) : qty(v)}</div><small>{c ? `Tổng ${c.name.toLowerCase()}` : 'dòng'}</small></Link> }
  return <ResultView r={r} cols={def.data.columns} chart={o.view === 'chart' ? def.data.chart : { kind: 'none' }} compact />
}
function Body({ w, x }: { w: Widget; x: any }) {
  const o = w.opts ?? {}
  switch (w.type) {
    case 'kpi': return <Kpi x={x} metric={o.metric ?? 'occupancy'} />
    case 'forecast': return <Columns label="Công suất dự kiến" format={v => pct(x.rooms ? Math.round(1000 * v / x.rooms) / 10 : 0)} height={Math.max(70, w.h * 150 - 110)} data={x.forecast.map((f: any) => ({ key: f.date, value: f.sold, name: dm(f.date), soft: true }))} />
    case 'revenue7': return x.revenue ? <Columns label="Doanh thu" height={Math.max(70, w.h * 150 - 110)} data={x.revenue.map((r: any) => ({ key: r.date, value: r.total, name: dm(r.date) }))} /> : <None text="Không có quyền xem doanh thu" />
    case 'todayKinds': return x.today ? (x.today.length ? <Bars data={x.today.map((r: any) => ({ name: lineKind[r.kind] ?? r.kind, value: r.amount }))} /> : <None text="Chưa có doanh thu hôm nay" />) : <None text="Không có quyền xem doanh thu" />
    case 'hk': return <Bars format={qty} data={['Dirty', 'Cleaning', 'Clean', 'Inspected'].map(k => ({ name: hkStatus[k], value: x.hk?.[k] ?? 0 }))} />
    case 'todo': { const t = x.waiting; const list: [number, string, string][] = [[t.claims, 'Khách báo đã chuyển khoản', '/dat-phong'], [t.holds, 'Đơn đang giữ chỗ', '/dat-phong'], [t.requests, 'Yêu cầu của khách', '/yeu-cau'], [t.tickets, 'Phiếu sửa chữa', '/sua-chua'], [t.orders, 'Bàn đang phục vụ', '/ban'], [t.purchases, 'Đơn mua chờ duyệt', '/mua-hang'], [t.events, 'Sự kiện đang hỏi giá', '/su-kien'], [t.lowStock, 'Mặt hàng dưới mức tối thiểu', '/kho'], [t.feedbacks, 'Đánh giá chưa trả lời', '/yeu-cau?tab=danh-gia']]; const on = list.filter(l => l[0] > 0); return on.length ? <div className="rows">{on.map(([n, label, to]) => <Link key={label} to={to}><span className="room">{n}</span><span>{label}</span><span /></Link>)}</div> : <None text="Không còn việc treo" /> }
    case 'arrivals': return <Rows list={x.arrivals} empty="Không còn khách chờ nhận" kind="in" />
    case 'departures': return <Rows list={x.departures} empty="Không còn khách chờ trả" kind="out" />
    case 'events': return x.events.length ? <div className="rows">{x.events.map((e: any) => <Link key={e.id} to={`/su-kien/${e.id}`}><span className="room">{dm(e.start)}</span><span><b>{e.name}</b><small>{e.venue}, {e.guests} khách</small></span><span /></Link>)}</div> : <None text="Không có sự kiện trong 7 ngày tới" />
    case 'report': return <ReportBox o={o} />
    case 'favorites': return <FavList />
    case 'note': return <div className="note">{o.text || <span className="soft">Bấm cài đặt để viết ghi chú.</span>}</div>
    default: return null
  }
}
const titleOf = (w: Widget, reports: any[]) => w.title || (w.type === 'kpi' ? metrics[w.opts?.metric ?? 'occupancy'] : w.type === 'report' ? reports.find(r => r.id === w.opts?.report)?.name ?? 'Báo cáo động' : kinds.find(k => k.type === w.type)?.name ?? '')

function Settings({ w, reports, onClose, onSave }: { w: Widget; reports: any[]; onClose: () => void; onSave: (w: Widget) => void }) {
  const [form] = Form.useForm(), type = w.type
  return <Modal open title="Cài đặt ô" okText="Lưu" cancelText="Quay lại" onCancel={onClose} onOk={() => form.submit()} destroyOnHidden>
    <Form form={form} layout="vertical" initialValues={{ title: w.title, w: w.w, h: w.h, ...w.opts }} onFinish={v => { const { title, w: ww, h, ...opts } = v; onSave({ ...w, title: title?.trim() || undefined, w: ww, h, opts: { ...w.opts, ...opts } }); onClose() }}>
      <Form.Item name="title" label="Tiêu đề" extra="Để trống thì dùng tên mặc định."><Input maxLength={80} /></Form.Item>
      {type === 'kpi' && <Form.Item name="metric" label="Chỉ số"><Select options={Object.entries(metrics).map(([value, label]) => ({ value, label }))} /></Form.Item>}
      {type === 'report' && <><Form.Item name="report" label="Báo cáo" rules={[{ required: true, message: 'Chọn báo cáo' }]}><Select showSearch={{ filterOption: (s, o) => String(o?.label).toLowerCase().includes(s.toLowerCase()) }} options={reports.map(r => ({ value: r.id, label: r.name }))} /></Form.Item>
        <Form.Item name="view" label="Hiển thị" initialValue="chart"><Segmented options={[{ value: 'chart', label: 'Biểu đồ' }, { value: 'table', label: 'Bảng' }, { value: 'number', label: 'Con số tổng' }]} /></Form.Item></>}
      {type === 'note' && <Form.Item name="text" label="Nội dung"><Input.TextArea autoSize={{ minRows: 4, maxRows: 12 }} maxLength={2000} /></Form.Item>}
      <Space size="large"><Form.Item name="w" label="Độ rộng (cột)"><InputNumber min={1} max={4} /></Form.Item><Form.Item name="h" label="Chiều cao (hàng)"><InputNumber min={1} max={4} /></Form.Item></Space>
    </Form></Modal>
}

/** Bảng điều khiển: mỗi người tự chọn, sắp xếp, đổi cỡ các ô; quản trị đặt được bảng mặc định cho mọi người. */
export default function Board() {
  const s = useSession(), { message } = App.useApp(), money = s.can('today.money')
  const [saved, setSaved] = usePref<Widget[] | null>(boardKey, null), [cols, setCols] = usePref<number>('dashboard.cols', 4)
  const list = saved ?? starter(money)
  const q = useGet<any>('/dashboard', 60_000), reports = useGet<any[]>(s.can('dynreport.view') ? '/dyn-reports' : null).data ?? []
  const [edit, setEdit] = useState(false), [adding, setAdding] = useState(false), [cfg, setCfg] = useState<Widget | null>(null), [drag, setDrag] = useState<string | null>(null), [over, setOver] = useState<string | null>(null)
  const save = (l: Widget[]) => setSaved(l)
  const patch = (id: string, p: Partial<Widget>) => save(list.map(w => w.id === id ? { ...w, ...p } : w))
  const move = (from: string, to: string) => { const l = list.filter(w => w.id !== from); l.splice(l.findIndex(w => w.id === to), 0, list.find(w => w.id === from)!); save(l) }
  const allowed = kinds.filter(k => !k.need || s.can(k.need))
  const add = (k: typeof kinds[number]) => { const w: Widget = { id: newId(), type: k.type, w: k.w, h: k.h, opts: k.type === 'kpi' ? { metric: 'occupancy' } : k.type === 'report' ? { view: 'chart' } : {} }; save([...list, w]); setAdding(false); if (k.type === 'report' || k.type === 'note' || k.type === 'kpi') setCfg(w) }
  return <Page title="Bảng điều khiển" extra={<Space wrap>
    <Button type={edit ? 'primary' : 'default'} icon={<DragOutlined />} onClick={() => setEdit(!edit)}>{edit ? 'Xong' : 'Sắp xếp'}</Button>
    <Button icon={<PlusOutlined />} onClick={() => setAdding(true)}>Thêm ô</Button>
    <Segmented value={cols} onChange={v => setCols(v as number)} options={[{ value: 3, label: '3 cột' }, { value: 4, label: '4 cột' }, { value: 6, label: '6 cột' }]} />
    <Dropdown trigger={['click']} menu={{ items: [
      { key: 'r', icon: <ReloadOutlined />, label: prefs.hasDefault(boardKey) ? 'Về bảng mặc định chung' : 'Về bảng mặc định', onClick: () => { prefs.reset(boardKey); message.success('Đã về bảng mặc định.') } },
      ...(s.can('dashboard.share') ? [{ key: 's', icon: <SettingOutlined />, label: 'Đặt bảng này làm mặc định cho mọi người', onClick: async () => { try { await prefs.share(boardKey, list); message.success('Người chưa tự sắp xếp sẽ thấy bảng này.') } catch (e) { message.error((e as Error).message) } } }, ...(prefs.hasDefault(boardKey) ? [{ key: 'u', label: 'Bỏ bảng mặc định chung', onClick: () => prefs.unshare(boardKey) }] : [])] : []),
    ] }}><Button icon={<MoreOutlined />} aria-label="Thêm thao tác" /></Dropdown></Space>}>
    {edit && <p className="soft" style={{ marginTop: -8 }}>Kéo các ô để đổi chỗ. Dùng nút trên mỗi ô để đổi cỡ, cài đặt hoặc bỏ ô. Thay đổi được lưu ngay theo tài khoản của bạn.</p>}
    {q.data ? <div className={`board ${edit ? 'edit' : ''}`} style={{ '--cols': cols } as CSSProperties}>{list.map(w => <section key={w.id} className={`widget ${w.type} ${over === w.id ? 'over' : ''}`} style={{ gridColumn: `span ${Math.min(w.w, cols)}`, gridRow: `span ${w.h}` }}
      draggable={edit} onDragStart={() => setDrag(w.id)} onDragEnd={() => { setDrag(null); setOver(null) }} onDragOver={e => { if (drag) { e.preventDefault(); setOver(w.id) } }} onDrop={e => { e.preventDefault(); if (drag && drag !== w.id) move(drag, w.id); setDrag(null); setOver(null) }}>
      <header><h2>{titleOf(w, reports)}</h2><div className="wtools">
        <Dropdown trigger={['click']} menu={{ items: [{ key: 'w', label: 'Rộng hơn', disabled: w.w >= 4, onClick: () => patch(w.id, { w: Math.min(4, w.w + 1) }) }, { key: 'n', label: 'Hẹp hơn', disabled: w.w <= 1, onClick: () => patch(w.id, { w: Math.max(1, w.w - 1) }) }, { key: 't', label: 'Cao hơn', disabled: w.h >= 4, onClick: () => patch(w.id, { h: Math.min(4, w.h + 1) }) }, { key: 's', label: 'Thấp hơn', disabled: w.h <= 1, onClick: () => patch(w.id, { h: Math.max(1, w.h - 1) }) }] }}><Button className="ed" size="small" type="text" icon={<DragOutlined />} aria-label="Đổi cỡ" /></Dropdown>
        <Button size="small" type="text" icon={<EditOutlined />} aria-label="Cài đặt ô" onClick={() => setCfg(w)} className={w.type === 'note' || w.type === 'report' ? '' : 'ed'} />
        <Popconfirm title="Bỏ ô này khỏi bảng?" okText="Bỏ" cancelText="Quay lại" onConfirm={() => save(list.filter(x => x.id !== w.id))}><Button className="ed" size="small" type="text" danger icon={<DeleteOutlined />} aria-label="Bỏ ô" /></Popconfirm>
      </div></header><div className="body"><Body w={w} x={q.data} /></div></section>)}
      {!list.length && <None text="Bảng đang trống. Bấm Thêm ô để chọn nội dung." />}</div> : <div className="spin"><Spin /></div>}
    <Modal open={adding} onCancel={() => setAdding(false)} footer={null} title="Thêm ô vào bảng điều khiển" width={720}><div className="wlist">{allowed.map(k => <button key={k.type} onClick={() => add(k)}><b>{k.name}</b><small>{k.text}</small></button>)}</div></Modal>
    {cfg && <Settings w={cfg} reports={reports} onClose={() => setCfg(null)} onSave={w => patch(w.id, w)} />}
  </Page>
}
function FavList() {
  const { list } = useFavs()
  return list.length ? <div className="rows">{list.map((f, k) => <Link key={f.to} to={f.to}><span className="room"><StarFilled /></span><span><b>{f.name}</b>{k < 9 && <small>Alt + {k + 1}</small>}</span><span /></Link>)}</div> : <None text="Chưa có trang yêu thích. Bấm ngôi sao cạnh tiêu đề trang để ghim." />
}
