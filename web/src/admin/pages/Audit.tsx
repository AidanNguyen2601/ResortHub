import { useState } from 'react'
import { Input, Select, Space, Typography } from 'antd'
import dayjs from 'dayjs'
import { Bars, dt, Grid, Load, Page, Panel, Pick, q as qty, Tag, useCatalog, useGet, useList, usePeriod } from '../ui'

const kinds = ['Thêm', 'Sửa', 'Xóa', 'Thao tác', 'Đăng nhập', 'Từ chối']
const tone: Record<string, string> = { 'Thêm': 'sea', 'Sửa': 'ink', 'Xóa': 'rose', 'Thao tác': 'mango', 'Đăng nhập': 'mute', 'Từ chối': 'rose' }
const kindMap = Object.fromEntries(kinds.map(k => [k, k]))

/** Nhật ký thao tác: ai làm gì, lúc nào, ở phân hệ nào, từ máy nào; lọc, thống kê, xuất Excel. */
export default function Audit() {
  const p = usePeriod([dayjs().subtract(6, 'day'), dayjs()]), cat = useCatalog()
  const [user, setUser] = useState<number>(), [module, setModule] = useState<string>(), [kind, setKind] = useState<string>(), [find, setFind] = useState('')
  const qs = [p.qs, user && `userId=${user}`, module && `module=${module}`, kind && `kind=${encodeURIComponent(kind)}`, find && `q=${encodeURIComponent(find)}`].filter(Boolean).join('&')
  const list = useList(`/audit?${qs}`), stats = useGet<any>(`/audit/stats?${qs}`)
  const mod = (k: string) => cat.names[k] ?? (k || 'Khác')
  return <Page title="Nhật ký thao tác" extra={p.picker}>
    <div className="bar"><Space wrap>
      <Pick from="/staff" placeholder="Mọi người dùng" allowClear value={user} onChange={setUser} label={x => x.fullName} style={{ width: 200 }} />
      <Select placeholder="Mọi phân hệ" allowClear value={module} onChange={setModule} style={{ width: 200 }} popupMatchSelectWidth={false} options={[{ value: 'auth', label: 'Đăng nhập' }, ...cat.features.map(f => ({ value: f.key, label: `${f.group}: ${f.name}` }))]} showSearch={{ filterOption: (s, o) => String(o?.label).toLowerCase().includes(s.toLowerCase()) }} />
      <Select placeholder="Mọi loại thao tác" allowClear value={kind} onChange={setKind} style={{ width: 170 }} options={kinds.map(k => ({ value: k, label: k }))} />
      <Input.Search allowClear placeholder="Tìm trong nội dung" onSearch={setFind} style={{ width: 240 }} />
    </Space></div>
    <Load q={stats}>{s => <div className="cols2 even">
      <Panel title={`Theo người làm, ${qty(s.total)} thao tác`}><Bars format={qty} data={s.users.map((x: any) => ({ name: x.name, value: x.n }))} /></Panel>
      <Panel title="Theo phân hệ và loại"><Bars format={qty} data={s.modules.slice(0, 8).map((x: any) => ({ name: mod(x.key), value: x.n }))} /><div className="todo" style={{ marginTop: 12 }}>{s.kinds.map((x: any) => <a key={x.key} className={x.key === 'Từ chối' ? 'bad' : ''} href="#" onClick={e => { e.preventDefault(); setKind(x.key) }}>{x.key || 'Khác'}: {qty(x.n)}</a>)}</div></Panel>
    </div>}</Load>
    <Grid {...list.grid} id="audit" file="Nhật ký thao tác" empty="Không có thao tác nào trong khoảng này" cols={[
      { title: 'Lúc', dataIndex: 'at', render: dt, text: r => r.at },
      { title: 'Người làm', dataIndex: 'user', render: v => v ?? <span className="mute">Khách hoặc hệ thống</span>, text: r => r.user ?? 'Khách hoặc hệ thống' },
      { title: 'Loại', dataIndex: 'kind', render: v => v ? <Tag v={v} m={kindMap} c={tone[v]} /> : '' },
      { title: 'Phân hệ', dataIndex: 'module', render: mod, text: r => mod(r.module) },
      { title: 'Việc', dataIndex: 'action', render: v => <b>{v}</b> },
      { title: 'Chi tiết', dataIndex: 'detail', render: v => <Typography.Paragraph className="notranslate" style={{ margin: 0, maxWidth: 420 }} ellipsis={{ rows: 2, expandable: 'collapsible' }}>{v}</Typography.Paragraph> },
      { title: 'Đường dẫn', dataIndex: 'path', render: v => <code className="notranslate">{v}</code> },
      { title: 'Địa chỉ máy', dataIndex: 'ip', className: 'notranslate' },
    ]} />
    <p className="soft">Mọi thao tác ghi dữ liệu thành công đều được ghi tự động; lần bị từ chối vì thiếu quyền và các lần đăng nhập cũng được ghi. Nhật ký không sửa, không xóa được.</p>
  </Page>
}
