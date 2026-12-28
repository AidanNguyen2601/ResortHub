import { useEffect, useMemo, useState } from 'react'
import { Link, useNavigate, useParams, useSearchParams } from 'react-router-dom'
import { Alert, App, Button, Collapse, Drawer, Empty, Form, Input, Popconfirm, Segmented, Select, Space, Switch, Tooltip } from 'antd'
import { CaretRightOutlined, DashboardOutlined, DeleteOutlined, EditOutlined, MinusCircleOutlined, PlusOutlined } from '@ant-design/icons'
import { call } from '../../api'
import { Bars, Columns, d, DateIn, dt, fold, Grid, Load, Num, Page, Panel, q as qty, search, short, useGet, useSend, useSession, type Col } from '../ui'
import { addWidget } from '../board'

export type Param = { name: string; label: string; type: 'date' | 'number' | 'text' | 'select' | 'bool'; value?: any; options?: { value: string; label: string }[] }
export type Result = { columns: { key: string; name: string; type: string }[]; rows: any[]; truncated: boolean; ms: number }
type ColCfg = { name: string; money?: boolean; hidden?: boolean }

/** Ngày tương đối trong giá trị mặc định: today, today-7, month-start. */
export function resolve(v: any, today: string) {
  if (typeof v !== 'string') return v
  const t = new Date(today + 'T00:00:00'), s = v.trim().toLowerCase(), iso = (x: Date) => `${x.getFullYear()}-${String(x.getMonth() + 1).padStart(2, '0')}-${String(x.getDate()).padStart(2, '0')}`
  const m = /^today([+-]\d+)?$/.exec(s); if (m) { t.setDate(t.getDate() + Number(m[1] ?? 0)); return iso(t) }
  if (s === 'month-start') return iso(new Date(t.getFullYear(), t.getMonth(), 1))
  if (s === 'month-end') return iso(new Date(t.getFullYear(), t.getMonth() + 1, 0))
  if (s === 'year-start') return iso(new Date(t.getFullYear(), 0, 1))
  if (s === 'last-month-start') return iso(new Date(t.getFullYear(), t.getMonth() - 1, 1))
  if (s === 'last-month-end') return iso(new Date(t.getFullYear(), t.getMonth(), 0))
  return v
}
export const defaults = (ps: Param[], today: string) => Object.fromEntries(ps.map(p => [p.name, resolve(p.value, today)]))

function ParamInputs({ params, values, onChange }: { params: Param[]; values: Record<string, any>; onChange: (v: Record<string, any>) => void }) {
  const set = (k: string, v: any) => onChange({ ...values, [k]: v })
  return <>{params.map(p => <div key={p.name}><label htmlFor={`p-${p.name}`}>{p.label || p.name}</label>
    {p.type === 'date' ? <DateIn id={`p-${p.name}`} allowClear value={values[p.name]} onChange={v => set(p.name, v)} />
      : p.type === 'number' ? <Num id={`p-${p.name}`} value={values[p.name]} onChange={v => set(p.name, v)} style={{ width: 140 }} />
        : p.type === 'bool' ? <div><Switch id={`p-${p.name}`} checked={!!values[p.name]} onChange={v => set(p.name, v)} /></div>
          : p.type === 'select' ? <Select id={`p-${p.name}`} allowClear style={{ minWidth: 170 }} value={values[p.name]} onChange={v => set(p.name, v)} options={p.options ?? []} />
            : <Input id={`p-${p.name}`} value={values[p.name]} onChange={e => set(p.name, e.target.value)} style={{ width: 180 }} />}</div>)}</>
}

/** Bảng và biểu đồ kết quả: cột số canh phải, ngày hiện dạng ngày, cột tiền tách nghìn. */
export function ResultView({ r, cols = [], chart, file, compact }: { r: Result; cols?: ColCfg[]; chart?: any; file?: string; compact?: boolean }) {
  const cfg = Object.fromEntries(cols.map(c => [c.name, c]))
  const gridCols: Col[] = r.columns.filter(c => !cfg[c.name]?.hidden).map(c => ({ title: c.name, dataIndex: c.key, key: c.key, num: c.type === 'number' && !cfg[c.name]?.money, money: c.type === 'number' && !!cfg[c.name]?.money, render: c.type === 'date' ? d : c.type === 'time' ? dt : c.type === 'bool' ? (v: any) => v == null ? '' : v ? 'Có' : 'Không' : undefined }))
  const lab = r.columns.find(c => c.name === chart?.label), val = r.columns.find(c => c.name === chart?.value)
  const fmt = (n: number) => cfg[val?.name ?? '']?.money ? short(n) : qty(n)
  const name = (x: any) => lab?.type === 'date' ? d(x).slice(0, 5) : String(x ?? '')
  const pic = chart?.kind && chart.kind !== 'none' && lab && val && r.rows.length > 0 && (chart.kind === 'bar'
    ? <Bars format={fmt} data={r.rows.slice(0, compact ? 8 : 30).map(x => ({ name: name(x[lab.key]), value: Number(x[val.key]) || 0 }))} />
    : <Columns label={val.name} format={fmt} height={compact ? 110 : 160} data={r.rows.slice(0, 90).map((x, i) => ({ key: String(i), value: Number(x[val.key]) || 0, name: name(x[lab.key]) }))} />)
  return <>{pic && (compact ? pic : <Panel>{pic}</Panel>)}{(!compact || !pic) && <Grid rowKey={(_: any) => r.rows.indexOf(_)} id={file ? `dyn:${file}` : undefined} dataSource={r.rows} file={compact ? undefined : file} size={compact ? 'small' : 'middle'} pagination={compact ? false : undefined} total={!compact && gridCols.some(c => c.num || c.money)} cols={gridCols} empty="Không có dòng nào" />}
    {!compact && <p className="soft">{qty(r.rows.length)} dòng, chạy {qty(r.ms)} ms{r.truncated && <span className="rose">. Đã cắt ở {qty(r.rows.length)} dòng đầu, hãy thu hẹp điều kiện.</span>}</p>}</>
}

function Viewer({ id }: { id: number }) {
  const s = useSession(), nav = useNavigate(), q = useGet<any>(`/dyn-reports/${id}`), { message } = App.useApp()
  const [values, setValues] = useState<Record<string, any> | null>(null), [res, setRes] = useState<Result | null>(null), [busy, setBusy] = useState(false), [err, setErr] = useState(''), [edit, setEdit] = useState(false)
  const run = async (v: Record<string, any>) => { setBusy(true); setErr(''); try { setRes(await call('POST', `/dyn-reports/${id}/run`, { values: v })) } catch (e) { setErr((e as Error).message); setRes(null) } setBusy(false) }
  useEffect(() => { if (q.data) { const v = defaults(q.data.params, s.property.businessDate); setValues(v); run(v) } }, [q.data?.id, q.data?.updatedAt])
  return <Load q={q}>{x => <Page title={x.name} extra={<Space wrap>
    <Button icon={<DashboardOutlined />} onClick={() => { addWidget({ type: 'report', w: 2, h: 2, title: x.name, opts: { report: x.id, view: x.chart?.kind && x.chart.kind !== 'none' ? 'chart' : 'table' } }, s.can('today.money')); message.success('Đã thêm vào bảng điều khiển.') }}>Thêm vào bảng điều khiển</Button>
    {s.can('dynreport.design') && <Button icon={<EditOutlined />} onClick={() => setEdit(true)}>Thiết kế</Button>}<Link to="/bao-cao-dong"><Button>Danh sách</Button></Link></Space>}>
    {x.description && <p className="soft" style={{ marginTop: -8 }}>{x.description}</p>}
    {values && <div className="params"><ParamInputs params={x.params} values={values} onChange={setValues} /><Button type="primary" icon={<CaretRightOutlined />} loading={busy} onClick={() => run(values)}>Xem báo cáo</Button></div>}
    {err && <Alert type="error" showIcon title={err} style={{ marginBottom: 14 }} />}
    {res && <ResultView r={res} cols={x.columns} chart={x.chart} file={x.name} />}
    {edit && <Designer value={x} onClose={() => setEdit(false)} onSaved={() => q.refetch()} onDeleted={() => nav('/bao-cao-dong')} />}
  </Page>}</Load>
}

const blank = { code: '', name: '', group: '', description: '', sql: 'SELECT\n  r."Code" AS "Mã đơn", g."FullName" AS "Khách", r."Arrival" AS "Ngày đến"\nFROM "Reservations" r\nJOIN "Guests" g ON g."Id" = r."GuestId"\nWHERE r."PropertyId" = @property AND r."Arrival" BETWEEN @from AND @to\nORDER BY r."Arrival"', params: [{ name: 'from', label: 'Từ ngày', type: 'date', value: 'today-7' }, { name: 'to', label: 'Đến ngày', type: 'date', value: 'today' }], chart: { kind: 'none' }, columns: [], groupIds: [], isActive: true }

/** Thiết kế báo cáo động: câu SQL chỉ đọc, tham số, cột tiền, biểu đồ, nhóm được xem. */
function Designer({ value, onClose, onSaved, onDeleted }: { value: any; onClose: () => void; onSaved?: (id: number) => void; onDeleted?: () => void }) {
  const s = useSession(), { send, busy } = useSend(), [form] = Form.useForm(), [res, setRes] = useState<Result | null>(null), [err, setErr] = useState(''), [running, setRunning] = useState(false)
  const groups = useGet<any[]>(s.can('perm.manage') ? '/perm-groups' : null).data ?? [], schema = useGet<any[]>('/dyn-reports/schema').data ?? [], [find, setFind] = useState('')
  const start = useMemo(() => ({ ...blank, ...value, moneyCols: (value?.columns ?? []).filter((c: ColCfg) => c.money).map((c: ColCfg) => c.name), hiddenCols: (value?.columns ?? []).filter((c: ColCfg) => c.hidden).map((c: ColCfg) => c.name) }), [value])
  const names = res?.columns.map(c => c.name) ?? [...new Set([...(start.columns ?? []).map((c: ColCfg) => c.name), start.chart?.label, start.chart?.value].filter(Boolean))] as string[]
  const pack = (v: any) => ({ code: v.code, name: v.name, group: v.group, description: v.description, sql: v.sql, params: (v.params ?? []).filter((p: any) => p?.name), chart: v.chart ?? { kind: 'none' }, columns: [...new Set([...(v.moneyCols ?? []), ...(v.hiddenCols ?? [])])].map(n => ({ name: n, money: (v.moneyCols ?? []).includes(n), hidden: (v.hiddenCols ?? []).includes(n) })), groupIds: v.groupIds ?? [], isActive: v.isActive })
  const preview = async () => { const v = form.getFieldsValue(true), ps = (v.params ?? []).filter((p: any) => p?.name); setRunning(true); setErr(''); try { setRes(await call('POST', '/dyn-reports/preview', { sql: v.sql, params: ps, values: defaults(ps, s.property.businessDate) })) } catch (e) { setErr((e as Error).message); setRes(null) } setRunning(false) }
  const insert = (text: string) => { const v = form.getFieldValue('sql') ?? ''; form.setFieldValue('sql', v + (v.endsWith(' ') || v.endsWith('\n') ? '' : ' ') + text) }
  return <Drawer open onClose={onClose} size={1100} title={value?.id ? `Thiết kế: ${value.name}` : 'Tạo báo cáo động'} destroyOnHidden footer={<Space wrap>
    <Button type="primary" loading={busy} onClick={() => form.submit()}>Lưu báo cáo</Button><Button icon={<CaretRightOutlined />} loading={running} onClick={preview}>Chạy thử</Button><Button onClick={onClose}>Đóng</Button>
    {value?.id && <Popconfirm title="Xóa báo cáo này?" okText="Xóa" cancelText="Quay lại" onConfirm={async () => { if (await send('DELETE', `/dyn-reports/${value.id}`, undefined, 'Đã xóa.')) { onClose(); onDeleted?.() } }}><Button danger icon={<DeleteOutlined />}>Xóa</Button></Popconfirm>}</Space>}>
    <Form form={form} layout="vertical" initialValues={start} onFinish={async () => { const v = form.getFieldsValue(true); const r = await send(value?.id ? 'PUT' : 'POST', value?.id ? `/dyn-reports/${value.id}` : '/dyn-reports', pack(v)); if (r) { onSaved?.(value?.id ?? r.data.id); onClose() } }}>
      <div className="form2"><Form.Item name="name" label="Tên báo cáo" rules={[{ required: true, message: 'Nhập tên báo cáo' }]}><Input maxLength={200} /></Form.Item><Form.Item name="code" label="Mã" rules={[{ required: true, message: 'Nhập mã' }]}><Input maxLength={40} placeholder="VD: DT_THANG" /></Form.Item>
        <Form.Item name="group" label="Nhóm báo cáo"><Input maxLength={100} placeholder="Doanh thu, Khách hàng, Kho..." /></Form.Item><Form.Item name="isActive" label="Đang dùng" valuePropName="checked"><Switch /></Form.Item>
        <Form.Item className="full" name="description" label="Mô tả cho người xem"><Input.TextArea autoSize={{ minRows: 1, maxRows: 3 }} maxLength={1000} /></Form.Item></div>
      <div className="cols2" style={{ gridTemplateColumns: 'minmax(0, 1fr) 280px' }}>
        <div><Form.Item name="sql" label="Câu truy vấn (SQL của PostgreSQL, chỉ SELECT hoặc WITH)" className="sql" rules={[{ required: true, message: 'Nhập câu truy vấn' }]} extra={<>Có sẵn <code>@property</code> cơ sở đang làm, <code>@properties</code> các cơ sở người xem được vào (dùng <code>= ANY(@properties)</code>), <code>@user</code>, <code>@today</code> ngày kinh doanh. Tên bảng, cột viết trong ngoặc kép. Chạy trong giao dịch chỉ đọc, tối đa 15 giây, 5.000 dòng.</>}><Input.TextArea autoSize={{ minRows: 12, maxRows: 26 }} spellCheck={false} className="notranslate" /></Form.Item>
          {err && <Alert type="error" showIcon title={err} style={{ marginBottom: 12 }} />}
          <Form.Item noStyle shouldUpdate>{() => { const sql = String(form.getFieldValue('sql') ?? ''); return !/@propert(y|ies)/.test(sql) && <Alert type="warning" showIcon style={{ marginBottom: 12 }} title="Câu truy vấn chưa lọc theo cơ sở" description="Không dùng @property hoặc @properties thì người xem thấy được dữ liệu của mọi cơ sở. Chỉ bỏ khi báo cáo dùng dữ liệu chung của chuỗi như danh mục khách." /> }}</Form.Item>
          <h3 style={{ margin: '4px 0 8px' }}>Tham số</h3>
          <Form.List name="params">{(fields, { add, remove }) => <>{fields.map(f => <Space key={f.key} align="baseline" wrap style={{ marginBottom: 4 }}>
            <Form.Item name={[f.name, 'name']} rules={[{ required: true, pattern: /^[a-z_][a-z0-9_]*$/, message: 'chữ thường, số, _' }]}><Input placeholder="tên, vd from" style={{ width: 120 }} className="notranslate" /></Form.Item>
            <Form.Item name={[f.name, 'label']}><Input placeholder="Nhãn hiển thị" style={{ width: 160 }} /></Form.Item>
            <Form.Item name={[f.name, 'type']} initialValue="text"><Select style={{ width: 110 }} options={[{ value: 'date', label: 'Ngày' }, { value: 'number', label: 'Số' }, { value: 'text', label: 'Chữ' }, { value: 'bool', label: 'Có, không' }]} /></Form.Item>
            <Form.Item name={[f.name, 'value']}><Input placeholder="Mặc định: today-7, 10..." style={{ width: 170 }} /></Form.Item>
            <Button type="text" icon={<MinusCircleOutlined />} aria-label="Bỏ tham số" onClick={() => remove(f.name)} /></Space>)}
            <Button size="small" icon={<PlusOutlined />} onClick={() => add({ type: 'text' })}>Thêm tham số</Button><p className="soft">Dùng trong SQL bằng @tên. Ngày mặc định: today, today-30, today+7, month-start, month-end, last-month-start, last-month-end, year-start.</p></>}</Form.List>
          <h3 style={{ margin: '14px 0 8px' }}>Hiển thị</h3>
          <div className="form2"><Form.Item name={['chart', 'kind']} label="Biểu đồ"><Segmented options={[{ value: 'none', label: 'Không' }, { value: 'column', label: 'Cột đứng' }, { value: 'bar', label: 'Thanh ngang' }]} /></Form.Item><span />
            <Form.Item name={['chart', 'label']} label="Cột làm nhãn"><Select allowClear options={names.map(n => ({ value: n, label: n }))} /></Form.Item><Form.Item name={['chart', 'value']} label="Cột làm giá trị"><Select allowClear options={names.map(n => ({ value: n, label: n }))} /></Form.Item>
            <Form.Item name="moneyCols" label="Cột tiền (tách nghìn, không lẻ)"><Select mode="multiple" options={names.map(n => ({ value: n, label: n }))} /></Form.Item><Form.Item name="hiddenCols" label="Cột ẩn"><Select mode="multiple" options={names.map(n => ({ value: n, label: n }))} /></Form.Item>
            <Form.Item className="full" name="groupIds" label="Chỉ các nhóm quyền này được xem" extra="Để trống: ai có quyền xem báo cáo động đều xem được."><Select mode="multiple" options={groups.map(g => ({ value: g.id, label: g.name }))} showSearch={search} /></Form.Item></div>
        </div>
        <div><b>Bảng và cột</b><Input size="small" allowClear placeholder="Tìm bảng, cột" style={{ margin: '6px 0' }} onChange={e => setFind(e.target.value)} />
          <div className="schema"><Collapse size="small" items={schema.filter(t => !find || fold(t.table + ' ' + t.columns.map((c: any) => c.name).join(' ')).includes(fold(find))).map(t => ({ key: t.table, label: <code className="notranslate">{t.table}</code>, children: <div>{t.columns.map((c: any) => <div key={c.name}><Tooltip title="Bấm để chèn vào câu truy vấn"><a onClick={() => insert(`"${c.name}"`)} className="notranslate">{c.name}</a></Tooltip> <small>{c.type}</small></div>)}<Button size="small" type="link" onClick={() => insert(`"${t.table}"`)}>Chèn tên bảng</Button></div> }))} /></div></div>
      </div>
    </Form>
    {res && <><h3 style={{ margin: '12px 0' }}>Kết quả chạy thử</h3><Form.Item noStyle shouldUpdate>{() => { const v = form.getFieldsValue(true); return <ResultView r={res} cols={pack(v).columns} chart={v.chart} /> }}</Form.Item></>}
  </Drawer>
}

function List() {
  const s = useSession(), list = useGet<any[]>('/dyn-reports'), nav = useNavigate(), [params, setParams] = useSearchParams(), [q, setQ] = useState('')
  const adding = params.get('new') === '1'
  return <Page title="Báo cáo động" extra={s.can('dynreport.design') && <Button type="primary" icon={<PlusOutlined />} onClick={() => setParams({ new: '1' })}>Tạo báo cáo</Button>}>
    <p className="soft" style={{ marginTop: -8 }}>Báo cáo tạo từ câu truy vấn trên dữ liệu (dataset SQL), có tham số, biểu đồ, xuất Excel và gắn được lên bảng điều khiển.</p>
    <Load q={list}>{(x: any[]) => { const rows = x.filter(r => !q || fold(r.name + ' ' + r.group + ' ' + r.code + ' ' + r.description).includes(fold(q))); return x.length ? <Grid id="dyn-list" dataSource={rows} bar={<Input.Search allowClear placeholder="Tìm báo cáo" onChange={e => setQ(e.target.value)} style={{ width: 280 }} />} onRow={r => ({ onClick: () => nav(`/bao-cao-dong/${r.id}`), style: { cursor: 'pointer' } })} cols={[
      { title: 'Báo cáo', dataIndex: 'name', render: (v, r) => <><Link to={`/bao-cao-dong/${r.id}`}><b>{v}</b></Link><br /><small>{r.description}</small></> }, { title: 'Nhóm', dataIndex: 'group' }, { title: 'Mã', dataIndex: 'code', className: 'notranslate' },
      { title: 'Tham số', dataIndex: 'params', render: v => v.map((p: Param) => p.label || p.name).join(', '), text: r => r.params.map((p: Param) => p.label || p.name).join(', ') },
      { title: 'Biểu đồ', dataIndex: 'chart', render: v => ({ column: 'Cột đứng', bar: 'Thanh ngang' } as any)[v?.kind] ?? '', text: r => r.chart?.kind ?? '' },
      { title: 'Cập nhật', dataIndex: 'updatedAt', render: (v, r) => <>{dt(v)}<br /><small>{r.updatedBy}</small></>, text: r => r.updatedAt },
      ...(s.can('dynreport.design') ? [{ title: 'Đang dùng', dataIndex: 'isActive', render: (v: boolean) => v ? 'Có' : <span className="mute">Đã tắt</span> }] : [])]} /> : <Empty description="Chưa có báo cáo động" /> }}</Load>
    {adding && <Designer value={null} onClose={() => setParams({})} onSaved={id => nav(`/bao-cao-dong/${id}`)} />}
  </Page>
}

export default function DynReports() { const { id } = useParams(); return id ? <Viewer key={id} id={Number(id)} /> : <List /> }
