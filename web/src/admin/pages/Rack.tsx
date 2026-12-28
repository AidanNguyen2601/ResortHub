import { useState, type DragEvent } from 'react'
import { useNavigate } from 'react-router-dom'
import { App, Button, Input, Segmented, Select, Space } from 'antd'
import { LeftOutlined, RightOutlined } from '@ant-design/icons'
import dayjs from 'dayjs'
import { d, DateIn, dm, fold, Load, Page, useGet, useSend, useSession, hkStatus } from '../ui'
import { NewBooking } from './NewBooking'

/** Sơ đồ phòng: hàng là phòng, cột là ngày. Thanh bắt đầu giữa ô ngày đến và kết thúc giữa ô ngày đi, vì khách nhận phòng chiều, trả phòng trưa. */
export default function Rack() {
  const s = useSession(), nav = useNavigate(), { modal } = App.useApp(), { send } = useSend()
  const [from, setFrom] = useState(dayjs(s.property.businessDate).subtract(1, 'day').format('YYYY-MM-DD')), [days, setDays] = useState(14), [type, setType] = useState<number>(), [find, setFind] = useState('')
  const [book, setBook] = useState<any>(null), [over, setOver] = useState<number | null>(null)
  const q = useGet<any>(`/rack?from=${from}&days=${days}`, 60_000), can = s.can('booking.add')
  const move = (n: number) => setFrom(dayjs(from).add(n, 'day').format('YYYY-MM-DD'))
  const drop = (e: DragEvent, room: any, x: any) => {
    e.preventDefault(); setOver(null)
    const st = x.stays.find((v: any) => v.id === Number(e.dataTransfer.getData('text')))
    if (!st || st.roomId === room.id) return
    const old = x.rooms.find((r: any) => r.id === st.roomId)
    modal.confirm({ title: `Chuyển ${st.guest} sang phòng ${room.number}?`, content: `${old ? `Đang ở phòng ${old.number}.` : 'Chưa xếp phòng.'} ${room.roomTypeId !== st.roomTypeId ? 'Phòng mới khác loại đã đặt, giá phòng giữ nguyên.' : ''}`, okText: 'Chuyển phòng', cancelText: 'Quay lại', onOk: () => send('POST', `/stays/${st.id}/room?roomId=${room.id}`, undefined, 'Đã chuyển phòng.') })
  }
  return <Page title="Sơ đồ phòng" extra={<><Button icon={<LeftOutlined />} aria-label="Lùi 7 ngày" onClick={() => move(-7)} /><DateIn value={from} onChange={v => v && setFrom(v)} /><Button icon={<RightOutlined />} aria-label="Tới 7 ngày" onClick={() => move(7)} /><Segmented value={days} onChange={v => setDays(Number(v))} options={[{ value: 7, label: '7 ngày' }, { value: 14, label: '14 ngày' }, { value: 30, label: '30 ngày' }]} />{can && <Button type="primary" onClick={() => setBook({})}>Đặt phòng</Button>}</>}>
    <Load q={q}>{x => {
      const dates = Array.from({ length: days }, (_, i) => dayjs(from).add(i, 'day')), n = days
      const pos = (a: string, b: string) => { const l = dayjs(a).diff(from, 'day') + .5, r = dayjs(b).diff(from, 'day') + .5, L = Math.max(0, l), R = Math.min(n, r); return { left: `calc(var(--l) + (100% - var(--l)) * ${L / n} + 2px)`, width: `calc((100% - var(--l)) * ${Math.max(.3, R - L) / n} - 4px)` } }
      const hit = (st: any) => !find || fold(`${st.guest} ${st.code} ${st.groupName}`).includes(fold(find))
      const Bar = ({ st }: { st: any }) => <button className={`stay ${st.res === 'Hold' ? 'Hold' : st.status}`} style={{ ...pos(st.arrival, st.departure), opacity: hit(st) ? 1 : .2 }} draggable={can && st.status !== 'Out'} onDragStart={e => e.dataTransfer.setData('text', String(st.id))} onClick={() => nav(`/dat-phong/${st.reservationId}`)} title={`${st.guest}, ${st.code}\n${d(st.arrival)} đến ${d(st.departure)}, ${st.adults + st.children} khách${st.groupName ? `\n${st.groupName}` : ''}`}>{st.vip && '★ '}{st.guest}</button>
      return <><div className="bar"><Space wrap><Input allowClear placeholder="Tô sáng khách, mã đơn, đoàn" value={find} onChange={e => setFind(e.target.value)} style={{ width: 240 }} /><Select allowClear placeholder="Mọi loại phòng" value={type} onChange={setType} popupMatchSelectWidth={false} style={{ minWidth: 160 }} options={x.types.map((t: any) => ({ value: t.id, label: t.name }))} /></Space>
        <div className="legend">{[['Booked', 'Chờ nhận'], ['InHouse', 'Đang ở'], ['Hold', 'Giữ chỗ'], ['Out', 'Đã trả'], ['block', 'Khóa']].map(([c, t]) => <span key={c}><i className={`stay ${c}`} />{t}</span>)}</div></div>
        <div className="rack" style={{ '--n': n } as any}>
          <div className="r rh"><div>Phòng</div>{dates.map(t => <div key={t.valueOf()} className={t.format('YYYY-MM-DD') === x.today ? 'now' : [5, 6].includes(t.day()) ? 'we' : ''}>{t.format('dd')}<br />{t.format('DD/MM')}</div>)}</div>
          {x.types.filter((t: any) => !type || t.id === type).map((t: any) => {
            const lanes: any[][] = [] // đơn chưa xếp phòng, dồn vào ít hàng nhất mà không chồng nhau
            for (const v of x.stays.filter((v: any) => v.roomTypeId === t.id && !v.roomId).sort((a: any, b: any) => a.arrival.localeCompare(b.arrival))) { const free = lanes.find(l => l.at(-1).departure <= v.arrival); free ? free.push(v) : lanes.push([v]) }
            return <div key={t.id}><div className="r rt"><div>{t.name}</div>{dates.map(v => { const left = x.free.find((f: any) => f.type === t.id && f.date === v.format('YYYY-MM-DD'))?.left ?? 0; return <div key={v.valueOf()} className={left <= 0 ? 'zero' : ''} title={`Còn ${left} phòng`}>{left > 0 ? `còn ${left}` : 'hết'}</div> })}</div>
              {lanes.map((l, i) => <div className="r" key={`w${i}`}><div className="rl soft">Chưa xếp</div>{dates.map(v => <span key={v.valueOf()} className="cell" />)}{l.map(st => <Bar key={st.id} st={st} />)}</div>)}
              {x.rooms.filter((r: any) => r.roomTypeId === t.id).map((r: any) => <div className="r" key={r.id} onDragOver={e => { e.preventDefault(); setOver(r.id) }} onDragLeave={() => setOver(null)} onDrop={e => drop(e, r, x)}><div className="rl">{r.number}<span className={`dot ${r.hk}`} title={hkStatus[r.hk]} role="img" aria-label={hkStatus[r.hk]} /></div>
                {dates.map(v => { const day = v.format('YYYY-MM-DD'); return <button key={day} tabIndex={-1} disabled={!can || day < x.today} className={`cell ${[5, 6].includes(v.day()) ? 'we' : ''} ${over === r.id ? 'over' : ''}`} aria-label={`Đặt phòng ${r.number} ngày ${dm(day)}`} onClick={() => setBook({ arrival: day, departure: v.add(1, 'day').format('YYYY-MM-DD'), typeId: t.id, roomId: r.id })} /> })}
                {x.blocks.filter((b: any) => b.roomId === r.id).map((b: any) => <div key={`b${b.id}`} className="stay block" style={pos(b.from, b.to)} title={`${b.reason}\n${d(b.from)} đến ${d(b.to)}`}>{b.reason}</div>)}
                {x.stays.filter((v: any) => v.roomId === r.id).map((st: any) => <Bar key={st.id} st={st} />)}</div>)}</div>
          })}</div><p className="soft">Bấm ô trống để đặt phòng. Kéo thanh khách sang hàng khác để đổi phòng.</p></>
    }}</Load>
    {book && <NewBooking first={book} onClose={() => setBook(null)} />}
  </Page>
}
