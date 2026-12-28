import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { Alert, Button, Checkbox, Drawer, Form, Input, Select, Space } from 'antd'
import { DeleteOutlined } from '@ant-design/icons'
import dayjs from 'dayjs'
import { DateIn, dm, money, nights, None, Num, Pick, useGet, useSend, useSession } from '../ui'

type Line = { typeId: number; planId: number; adults: number; children: number; n: number; roomId?: number; price?: number | null; label: string; list: number }
/** Ngăn đặt phòng của lễ tân: chọn ngày, chọn loại phòng và gói, điền khách. */
export function NewBooking({ first, onClose }: { first: { arrival?: string; departure?: string; typeId?: number; roomId?: number }; onClose: () => void }) {
  const s = useSession(), nav = useNavigate(), { send, busy } = useSend(), [form] = Form.useForm()
  const day = first.arrival ?? s.property.businessDate
  const [f, setF] = useState({ arrival: day, departure: first.departure ?? dayjs(day).add(1, 'day').format('YYYY-MM-DD'), adults: 2, children: 0 }), [lines, setLines] = useState<Line[]>([])
  const offers = useGet<any[]>(`/offers?from=${f.arrival}&to=${f.departure}&adults=${f.adults}&children=${f.children}`), channels = useGet<any[]>('/channels').data ?? []
  const free = useGet<any>(first.roomId ? `/rack?from=${f.arrival}&days=7` : null).data?.rooms.find((r: any) => r.id === first.roomId)
  const n = nights(f.arrival, f.departure), total = lines.reduce((a, l) => a + l.n * (l.price != null ? l.price * n : l.list), 0)
  const set = (v: Partial<typeof f>) => { const x = { ...f, ...v }; if (x.departure <= x.arrival) x.departure = dayjs(x.arrival).add(1, 'day').format('YYYY-MM-DD'); setF(x); if (v.arrival || v.departure) setLines([]) }
  const add = (t: any, p: any) => setLines([...lines, { typeId: t.id, planId: p.id, adults: f.adults, children: f.children, n: 1, roomId: t.id === first.typeId && !lines.some(l => l.roomId) ? first.roomId : undefined, label: `${t.name}, ${p.name.toLowerCase()}`, list: p.total }])
  const change = (i: number, v: Partial<Line>) => setLines(lines.map((l, k) => k === i ? { ...l, ...v } : l))
  const save = async (v: any) => {
    const r = await send<any>('POST', '/reservations', { arrival: f.arrival, departure: f.departure, guest: { fullName: v.fullName, phone: v.phone, email: v.email, idNumber: v.idNumber }, channelId: v.channelId, partnerId: v.partnerId ?? null, groupName: v.groupName, promoCode: v.promoCode, note: v.note, arrivalTime: v.arrivalTime, hold: !!v.hold, externalRef: v.externalRef, rooms: lines.flatMap(l => Array.from({ length: l.n }, () => ({ roomTypeId: l.typeId, ratePlanId: l.planId, adults: l.adults, children: l.children, roomId: l.n === 1 ? l.roomId ?? null : null, price: l.price ?? null }))) }, 'Đã đặt phòng.')
    if (r) { onClose(); nav(`/dat-phong/${r.data.id}`) }
  }
  return <Drawer open size={860} title="Đặt phòng" onClose={onClose} footer={<div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}><Space><Button type="primary" loading={busy} disabled={!lines.length} onClick={() => form.submit()}>Đặt phòng</Button><Button onClick={onClose}>Đóng</Button></Space><b className="num">{lines.length > 0 && `Tổng theo bảng giá ${money(total)} đ`}</b></div>}>
    <Space wrap style={{ marginBottom: 16 }}><DateIn min={s.property.businessDate} value={f.arrival} onChange={v => v && set({ arrival: v })} /><span>đến</span><DateIn value={f.departure} onChange={v => v && set({ departure: v })} /><b>{n} đêm</b><Select aria-label="Người lớn" value={f.adults} onChange={v => set({ adults: v })} options={[1, 2, 3, 4, 5, 6].map(v => ({ value: v, label: `${v} người lớn` }))} /><Select aria-label="Trẻ em" value={f.children} onChange={v => set({ children: v })} options={[0, 1, 2, 3].map(v => ({ value: v, label: `${v} trẻ em` }))} /></Space>
    {offers.error && <Alert type="error" title={(offers.error as Error).message} />}
    {offers.data?.length === 0 && <None text="Không loại phòng nào nhận đủ số khách này. Giảm số khách mỗi phòng rồi thêm nhiều phòng." />}
    <table className="lines"><tbody>{[...(offers.data ?? [])].sort((a, b) => Number(b.id === first.typeId) - Number(a.id === first.typeId)).map(t => <tr key={t.id}><td style={{ width: '32%' }}><b>{t.name}</b><br /><small className={t.left <= 0 ? 'rose' : ''}>{t.left > 0 ? `còn ${t.left} phòng` : 'hết phòng'}{t.closed && `. ${t.closed}`}</small></td><td><Space wrap>{t.plans.map((p: any) => <Button key={p.id} disabled={lines.filter(l => l.typeId === t.id).reduce((a, l) => a + l.n, 0) >= t.left} onClick={() => add(t, p)}>{p.name}: {money(p.total)}</Button>)}</Space></td></tr>)}</tbody></table>
    {lines.length > 0 && <table className="lines" style={{ margin: '14px 0' }}><thead><tr><th>Phòng đã chọn</th><th style={{ width: 74 }}>Số phòng</th><th style={{ width: 170 }}>Giá riêng mỗi đêm</th><th /></tr></thead><tbody>{lines.map((l, i) => <tr key={i}><td>{l.label}<br /><small>{l.adults} người lớn{l.children > 0 && `, ${l.children} trẻ em`}{l.roomId && free && `, xếp phòng ${free.number}`}</small></td><td><Num min={1} max={50} value={l.n} onChange={v => change(i, { n: v || 1 })} /></td><td><Num placeholder={`theo bảng giá`} min={0} value={l.price ?? undefined} onChange={v => change(i, { price: v })} suffix="đ" /></td><td><Button icon={<DeleteOutlined />} aria-label="Bỏ phòng này" onClick={() => setLines(lines.filter((_, k) => k !== i))} /></td></tr>)}</tbody></table>}
    <Form form={form} layout="vertical" className="form2" onFinish={save} initialValues={{ channelId: channels.find(c => c.kind === 'Direct')?.id }} key={channels.length ? 1 : 0} style={{ marginTop: 18 }}>
      <Form.Item name="fullName" label="Họ tên khách" rules={[{ required: true, message: 'Nhập họ tên khách' }]}><Input maxLength={150} /></Form.Item><Form.Item name="phone" label="Điện thoại" rules={[{ required: true, message: 'Nhập số điện thoại' }]}><Input /></Form.Item>
      <Form.Item name="email" label="Email" rules={[{ type: 'email', message: 'Email không hợp lệ' }]}><Input /></Form.Item><Form.Item name="idNumber" label="Số giấy tờ"><Input /></Form.Item>
      <Form.Item name="channelId" label="Nguồn khách" extra="Đơn qua OTA, đại lý lấy chênh lệch giá của kênh"><Pick from="/channels" /></Form.Item><Form.Item name="externalRef" label="Mã đơn của kênh"><Input /></Form.Item>
      <Form.Item name="partnerId" label="Công ty, đại lý trả tiền"><Pick from="/partners" allowClear only={x => x.kind !== 'Supplier'} /></Form.Item><Form.Item name="groupName" label="Tên đoàn"><Input /></Form.Item>
      <Form.Item name="promoCode" label="Mã khuyến mại"><Input /></Form.Item><Form.Item name="arrivalTime" label="Giờ dự kiến đến"><Input placeholder="14:30" maxLength={20} /></Form.Item>
      <Form.Item name="note" label={`Ghi chú nội bộ`} className="full"><Input.TextArea rows={2} /></Form.Item><Form.Item name="hold" valuePropName="checked" className="full" extra="Tự nhả phòng nếu quá hạn mà chưa cọc"><Checkbox>Chỉ giữ chỗ, chờ khách đặt cọc</Checkbox></Form.Item>
    </Form><small>{dm(f.arrival)} đến {dm(f.departure)}. Giá đã gồm phí phục vụ và thuế.</small>
  </Drawer>
}
