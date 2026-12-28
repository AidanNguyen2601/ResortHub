import { useMemo, useState } from 'react'
import { Alert, Button, Checkbox, Drawer, Form, Input, Popconfirm, Select, Space, Switch, Tabs } from 'antd'
import { CheckOutlined, CloseOutlined, CopyOutlined, DeleteOutlined, PlusOutlined, UndoOutlined } from '@ant-design/icons'
import { fold, Grid, Load, Page, Panel, roles, search, Tag, useCatalog, useGet, useSend, useSession, type Feature } from '../ui'

const groupsOf = (features: Feature[]) => [...new Set(features.map(f => f.group))].map(g => [g, features.filter(f => f.group === g)] as const)

/** Bảng chọn quyền theo tính năng: mỗi dòng một tính năng, mỗi ô một thao tác. */
function Matrix({ features, value, onChange, disabled }: { features: Feature[]; value: string[]; onChange: (v: string[]) => void; disabled?: boolean }) {
  const [find, setFind] = useState(''), set = new Set(value)
  const toggle = (keys: string[], on: boolean) => { const s = new Set(value); keys.forEach(k => on ? s.add(k) : s.delete(k)); onChange([...s].sort()) }
  const shown = features.filter(f => !find || fold(f.name + ' ' + f.group + ' ' + f.actions.map(a => a.name).join(' ')).includes(fold(find)))
  return <><div className="bar"><Input.Search allowClear placeholder="Tìm tính năng, thao tác" onChange={e => setFind(e.target.value)} style={{ width: 260 }} /><Space><span className="soft">{value.length} quyền</span><Button size="small" disabled={disabled} onClick={() => toggle(features.flatMap(f => f.actions.map(a => a.key)), true)}>Chọn tất cả</Button><Button size="small" disabled={disabled} onClick={() => onChange([])}>Bỏ tất cả</Button><Button size="small" disabled={disabled} onClick={() => toggle(features.flatMap(f => f.actions.filter(a => a.key.endsWith('.view')).map(a => a.key)), true)}>Chỉ xem mọi nơi</Button></Space></div>
    <div className="matrix"><table><thead><tr><th style={{ width: 230 }}>Tính năng</th><th>Thao tác được phép</th></tr></thead><tbody>
      {groupsOf(shown).map(([g, list]) => [<tr key={g} className="grp"><td colSpan={2}>{g}</td></tr>, ...list.map(f => { const keys = f.actions.map(a => a.key), n = keys.filter(k => set.has(k)).length; return <tr key={f.key}>
        <td><Checkbox disabled={disabled} checked={n === keys.length} indeterminate={n > 0 && n < keys.length} onChange={e => toggle(keys, e.target.checked)}><b>{f.name}</b></Checkbox></td>
        <td><div className="acts">{f.actions.map(a => <Checkbox key={a.key} disabled={disabled} checked={set.has(a.key)} onChange={e => toggle(a.key.endsWith('.view') && !e.target.checked ? keys : [a.key, ...(e.target.checked ? keys.filter(k => k.endsWith('.view')) : [])], e.target.checked)}>{a.name}</Checkbox>)}</div></td></tr> })])}
    </tbody></table></div><p className="soft">Bỏ quyền xem của một tính năng thì bỏ luôn các thao tác của tính năng đó; chọn một thao tác thì tự có quyền xem.</p></>
}

function Groups({ features }: { features: Feature[] }) {
  const list = useGet<any[]>('/perm-groups'), { send, busy } = useSend(), [at, setAt] = useState<number | null>(null), [draft, setDraft] = useState<any>(null), [adding, setAdding] = useState(false)
  const cur = draft ?? list.data?.find(g => g.id === at) ?? list.data?.[0]
  const pick = (g: any) => { setAt(g.id); setDraft(null) }
  const save = async () => { if (await send('PUT', `/perm-groups/${cur.id}`, cur)) setDraft(null) }
  return <Load q={list}>{(groups: any[]) => <div className="cols2" style={{ gridTemplateColumns: 'minmax(260px, 340px) minmax(0, 1fr)' }}>
    <Panel title="Nhóm quyền" extra={<Button size="small" type="primary" icon={<PlusOutlined />} onClick={() => setAdding(true)}>Thêm nhóm</Button>}>
      <div className="rows">{groups.map(g => <a key={g.id} href="#" onClick={e => { e.preventDefault(); pick(g) }} style={g.id === cur?.id ? { background: 'var(--glaze)' } : undefined}>
        <span className="room" style={{ fontSize: 14 }}>{g.members}</span><span><b>{g.name}</b><small>{g.role ? `Nhóm hệ thống, vai trò ${roles[g.role]?.toLowerCase()}` : 'Nhóm tự tạo'}{!g.isActive && ', đang tắt'}</small></span><small>{g.grants.length} quyền</small></a>)}</div>
      <p className="soft" style={{ marginTop: 10 }}>Số bên trái là số người trong nhóm. Một người có thể ở nhiều nhóm; quyền thực tế là hợp các nhóm.</p>
    </Panel>
    {cur && <Panel title={<>{cur.name} {cur.role && <Tag v="sys" m={{ sys: 'Hệ thống' }} c="ink" />}</>} extra={<Space wrap>
      <Button size="small" icon={<CopyOutlined />} onClick={async () => { const r = await send('POST', `/perm-groups/${cur.id}/copy`, undefined, 'Đã tạo bản sao.'); if (r) { setAt(r.data.id); setDraft(null) } }}>Sao chép</Button>
      {cur.role && <Popconfirm title="Đưa nhóm về quyền mặc định của vai trò?" okText="Khôi phục" cancelText="Quay lại" onConfirm={async () => { await send('POST', `/perm-groups/${cur.id}/reset`, undefined, 'Đã khôi phục quyền mặc định.'); setDraft(null) }}><Button size="small" icon={<UndoOutlined />}>Khôi phục mặc định</Button></Popconfirm>}
      {!cur.role && <Popconfirm title="Xóa nhóm quyền này?" okText="Xóa" cancelText="Quay lại" onConfirm={async () => { if (await send('DELETE', `/perm-groups/${cur.id}`, undefined, 'Đã xóa.')) { setAt(null); setDraft(null) } }}><Button size="small" danger icon={<DeleteOutlined />}>Xóa</Button></Popconfirm>}
    </Space>}>
      <Form layout="vertical" className="form2"><Form.Item label="Tên nhóm"><Input value={cur.name} maxLength={100} onChange={e => setDraft({ ...cur, name: e.target.value })} /></Form.Item><Form.Item label="Đang dùng"><Switch checked={cur.isActive} onChange={v => setDraft({ ...cur, isActive: v })} /></Form.Item><Form.Item className="full" label="Mô tả"><Input value={cur.description} maxLength={500} onChange={e => setDraft({ ...cur, description: e.target.value })} /></Form.Item></Form>
      <Matrix features={features} value={cur.grants} onChange={v => setDraft({ ...cur, grants: v })} />
      <div style={{ marginTop: 14 }}><Space><Button type="primary" disabled={!draft} loading={busy} onClick={save}>Lưu nhóm</Button><Button disabled={!draft} onClick={() => setDraft(null)}>Bỏ thay đổi</Button>{draft && <span className="rose">Chưa lưu</span>}</Space></div>
    </Panel>}
    <NewGroup open={adding} onClose={() => setAdding(false)} onMade={id => { setAt(id); setDraft(null) }} />
  </div>}</Load>
}
function NewGroup({ open, onClose, onMade }: { open: boolean; onClose: () => void; onMade: (id: number) => void }) {
  const { send, busy } = useSend(), [form] = Form.useForm(), groups = useGet<any[]>(open ? '/perm-groups' : null).data ?? []
  return <Drawer open={open} onClose={onClose} title="Thêm nhóm quyền" size={460} destroyOnHidden footer={<Space><Button type="primary" loading={busy} onClick={() => form.submit()}>Tạo nhóm</Button><Button onClick={onClose}>Đóng</Button></Space>}>
    <Form form={form} layout="vertical" onFinish={async v => { const from = groups.find(g => g.id === v.from); const r = await send('POST', '/perm-groups', { name: v.name, description: v.description, grants: from?.grants ?? [], isActive: true }, 'Đã tạo nhóm.'); if (r) { onMade(r.data.id); onClose() } }}>
      <Form.Item name="name" label="Tên nhóm" rules={[{ required: true, message: 'Nhập tên nhóm' }]}><Input autoFocus maxLength={100} placeholder="Ví dụ: Trưởng ca lễ tân" /></Form.Item>
      <Form.Item name="description" label="Mô tả"><Input maxLength={500} /></Form.Item>
      <Form.Item name="from" label="Bắt đầu từ quyền của nhóm" extra="Để trống thì nhóm chưa có quyền nào."><Select allowClear options={groups.map(g => ({ value: g.id, label: g.name }))} /></Form.Item></Form></Drawer>
}

function Users({ features }: { features: Feature[] }) {
  const s = useSession(), list = useGet<any[]>('/perms/users'), full = useGet<any[]>('/users'), groups = useGet<any[]>('/perm-groups').data ?? [], [edit, setEdit] = useState<any>(null), { send, busy } = useSend(), [form] = Form.useForm()
  const options = features.flatMap(f => f.actions.map(a => ({ value: a.key, label: `${f.name}: ${a.name.toLowerCase()}` })))
  return <><Grid id="perm-users" loading={list.isLoading} dataSource={list.data} file="Phân quyền người dùng" cols={[
    { title: 'Tài khoản', dataIndex: 'userName', render: (v, r) => <><b>{v}</b><br /><small>{r.fullName}</small></> },
    { title: 'Vai trò', dataIndex: 'role', render: v => roles[v], text: r => roles[r.role] },
    { title: 'Nhóm quyền', dataIndex: 'groups', render: v => v.join(', '), text: r => r.groups.join(', ') },
    { title: 'Quyền riêng', dataIndex: 'grants', render: v => v.length ? <span className="perm-on">+{v.length}</span> : '', text: r => r.grants.join(', ') },
    { title: 'Quyền bị cấm', dataIndex: 'denies', render: v => v.length ? <span className="rose">−{v.length}</span> : '', text: r => r.denies.join(', ') },
    { title: 'Vùng dữ liệu', dataIndex: 'scope', render: v => v.join(', '), text: r => r.scope.join(', ') },
    { title: 'Số quyền thực tế', dataIndex: 'effective', render: v => v.length, text: r => r.effective.length, align: 'right' },
    { title: '', key: 'a', align: 'right', render: (_, r) => r.role !== 'Admin' && <Button size="small" onClick={() => { const u = full.data?.find(x => x.id === r.id); setEdit({ ...u, ...r }) }}>Giao quyền</Button> },
  ]} />
    <Drawer open={!!edit} onClose={() => setEdit(null)} size={620} title={edit && `Giao quyền cho ${edit.fullName}`} destroyOnHidden footer={<Space><Button type="primary" loading={busy} onClick={() => form.submit()}>Lưu</Button><Button onClick={() => setEdit(null)}>Đóng</Button></Space>}>
      {edit && <Form form={form} layout="vertical" initialValues={edit} onFinish={async v => { if (await send('PUT', `/users/${edit.id}`, { userName: edit.userName, fullName: edit.fullName, role: edit.role, phone: edit.phone, isActive: edit.isActive, propertyIds: v.propertyIds, groupIds: v.groupIds, grants: v.grants, denies: v.denies })) setEdit(null) }}>
        <Form.Item name="groupIds" label="Nhóm quyền" extra="Quyền thực tế là hợp quyền của các nhóm."><Select mode="multiple" options={groups.map(g => ({ value: g.id, label: g.name + (g.isActive ? '' : ' (đang tắt)') }))} showSearch={search} /></Form.Item>
        <Form.Item name="grants" label="Quyền riêng, cộng thêm" extra="Cấp riêng cho người này, không ảnh hưởng người khác trong nhóm."><Select mode="multiple" options={options} showSearch={search} /></Form.Item>
        <Form.Item name="denies" label="Quyền bị cấm" extra="Cấm thắng mọi quyền từ nhóm và quyền riêng."><Select mode="multiple" options={options} showSearch={search} /></Form.Item>
        <Form.Item name="propertyIds" label="Vùng dữ liệu: các cơ sở được vào" extra="Chỉ thấy và thao tác dữ liệu của các cơ sở này."><Select mode="multiple" options={s.properties.map(p => ({ value: p.id, label: p.name }))} /></Form.Item>
      </Form>}
    </Drawer></>
}

/** Kiểm tra: một người có những quyền gì và vì sao; một quyền thuộc về những ai. */
function Check({ features }: { features: Feature[] }) {
  const users = useGet<any[]>('/perms/users').data ?? [], groups = useGet<any[]>('/perm-groups').data ?? [], [uid, setUid] = useState<number>(), [key, setKey] = useState<string>()
  const u = users.find(x => x.id === uid), names = useMemo(() => Object.fromEntries(features.flatMap(f => f.actions.map(a => [a.key, `${f.name}: ${a.name.toLowerCase()}`]))), [features])
  const why = (k: string) => { if (!u) return ''; if (u.role === 'Admin') return 'Quản trị chuỗi'; if (u.denies.includes(k)) return 'Bị cấm riêng'; const g = groups.filter(g => g.isActive && u.groupIds.includes(g.id) && g.grants.includes(k)).map(g => g.name); return [...g, ...(u.grants.includes(k) ? ['Quyền riêng'] : [])].join(', ') }
  return <div className="cols2 even">
    <Panel title="Quyền của một người"><Select style={{ width: '100%', marginBottom: 12 }} placeholder="Chọn tài khoản" value={uid} onChange={setUid} showSearch={search} options={users.map(x => ({ value: x.id, label: `${x.userName}, ${x.fullName}` }))} />
      {u && <><p className="soft">Vai trò {roles[u.role]?.toLowerCase()}. Vùng dữ liệu: {u.scope.join(', ') || 'chưa giao cơ sở nào'}. {u.effective.length} quyền.</p>
        <div className="matrix" style={{ maxHeight: 520 }}><table><tbody>{groupsOf(features).map(([g, list]) => [<tr key={g} className="grp"><td colSpan={3}>{g}</td></tr>, ...list.flatMap(f => f.actions.map(a => { const on = u.role === 'Admin' || u.effective.includes(a.key); return <tr key={a.key}><td>{on ? <CheckOutlined className="perm-on" aria-label="Có" /> : <CloseOutlined className="perm-off" aria-label="Không" />}</td><td className={on ? '' : 'perm-off'}>{f.name}: {a.name.toLowerCase()}</td><td><small>{why(a.key)}</small></td></tr> }))])}</tbody></table></div></>}
    </Panel>
    <Panel title="Ai có một quyền"><Select style={{ width: '100%', marginBottom: 12 }} placeholder="Chọn quyền" value={key} onChange={setKey} showSearch={search} options={Object.entries(names).map(([value, label]) => ({ value, label }))} />
      {key && <Grid id="perm-who" rowKey="id" pagination={false} dataSource={users.filter(x => x.isActive && (x.role === 'Admin' || x.effective.includes(key)))} cols={[{ title: 'Tài khoản', dataIndex: 'userName', render: (v, r) => <><b>{v}</b> <small>{r.fullName}</small></> }, { title: 'Vai trò', dataIndex: 'role', render: v => roles[v] }, { title: 'Vì sao có', key: 'w', render: (_, r) => { const g = groups.filter(g => g.isActive && r.groupIds.includes(g.id) && g.grants.includes(key)).map(g => g.name); return r.role === 'Admin' ? 'Quản trị chuỗi' : [...g, ...(r.grants.includes(key) ? ['Quyền riêng'] : [])].join(', ') } }, { title: 'Vùng dữ liệu', dataIndex: 'scope', render: v => v.join(', ') }]} />}
    </Panel></div>
}
function Defaults({ features, roleNames }: { features: Feature[]; roleNames: { key: string; name: string }[] }) {
  const list = roleNames.filter(r => r.key !== 'Admin')
  return <><p className="soft">Quyền phần mềm cấp sẵn cho nhóm hệ thống của từng vai trò. Nhóm đã sửa thì bấm Khôi phục mặc định ở tab Nhóm quyền để về như bảng này.</p>
    <div className="matrix"><table><thead><tr><th>Quyền</th>{list.map(r => <th key={r.key} style={{ textAlign: 'center' }}>{r.name}</th>)}</tr></thead><tbody>
      {groupsOf(features).map(([g, fs]) => [<tr key={g} className="grp"><td colSpan={list.length + 1}>{g}</td></tr>, ...fs.flatMap(f => f.actions.map(a => <tr key={a.key}><td>{f.name}: {a.name.toLowerCase()}</td>{list.map(r => <td key={r.key} style={{ textAlign: 'center' }}>{a.roles.includes(r.key) ? <CheckOutlined className="perm-on" aria-label="Có" /> : ''}</td>)}</tr>))])}
    </tbody></table></div></>
}

export default function Access() {
  const cat = useCatalog(), roleNames = useGet<any>('/perms/catalog').data?.roles ?? []
  if (cat.loading) return null
  return <Page title="Phân quyền"><Alert type="info" showIcon style={{ marginBottom: 16 }} title="Phân quyền theo bốn lớp" description={<>
    <b>Nhóm quyền</b>: tập quyền dùng chung, mỗi vai trò có sẵn một nhóm hệ thống. <b>Người dùng</b>: thuộc một hay nhiều nhóm, cộng quyền riêng hoặc bị cấm riêng. <b>Tính năng</b>: mỗi màn hình có các thao tác xem, thêm, sửa, hủy, duyệt tách bạch, máy chủ kiểm tra ở từng thao tác chứ không chỉ ẩn nút. <b>Vùng dữ liệu</b>: mỗi người chỉ vào được các cơ sở được giao, dữ liệu cơ sở khác không đọc được.</>} />
    <Tabs destroyOnHidden items={[{ key: 'g', label: 'Nhóm quyền', children: <Groups features={cat.features} /> }, { key: 'u', label: 'Người dùng', children: <Users features={cat.features} /> }, { key: 'c', label: 'Kiểm tra quyền', children: <Check features={cat.features} /> }, { key: 'd', label: 'Mặc định theo vai trò', children: <Defaults features={cat.features} roleNames={roleNames} /> }]} /></Page>
}
