import { useState } from 'react'
import { Link } from 'react-router-dom'
import { Button, Empty, Input, Segmented } from 'antd'
import { BarChartOutlined, CodeOutlined, PlusOutlined } from '@ant-design/icons'
import { fold, Page, Panel, useGet, useSession } from '../ui'

/** Báo cáo chuẩn của hệ thống: tên, nội dung, nơi xem, quyền cần. */
type Std = { name: string; text: string; to: string; perm: string; group: string }
export const standard: Std[] = [
  { group: 'Lưu trú', name: 'Công suất phòng, ADR, RevPAR', text: 'Phòng có sẵn, đã bán, công suất, giá bán bình quân, doanh thu trên mỗi phòng theo từng ngày đã chốt.', to: '/bao-cao?tab=o', perm: 'report.view' },
  { group: 'Lưu trú', name: 'Dự báo công suất 60 ngày', text: 'Phòng đã đặt và tiền phòng dự kiến cho 60 ngày tới, theo các đơn hiện có.', to: '/bao-cao?tab=f', perm: 'report.view' },
  { group: 'Lưu trú', name: 'Hủy và không đến', text: 'Số đơn hủy, không đến, tỷ lệ, đêm phòng mất và phí hủy theo từng kênh bán.', to: '/bao-cao?tab=huy', perm: 'report.view' },
  { group: 'Lưu trú', name: 'Kênh bán và hoa hồng', text: 'Số đơn, đêm phòng, tiền phòng và tiền hoa hồng phải trả theo kênh.', to: '/bao-cao?tab=c', perm: 'report.view' },
  { group: 'Lưu trú', name: 'Danh sách khai báo tạm trú', text: 'Khách lưu trú theo ngày với giấy tờ, quốc tịch, địa chỉ, để khai báo với công an.', to: '/khach', perm: 'guest.residence' },
  { group: 'Lưu trú', name: 'Đánh giá sau khi ở', text: 'Điểm phòng, phục vụ, ăn uống và nhận xét của khách, kèm trả lời.', to: '/yeu-cau?tab=danh-gia', perm: 'request.view' },
  { group: 'Doanh thu', name: 'Doanh thu theo bộ phận, phí và thuế', text: 'Doanh thu từng bộ phận tách giá trước phí, phí phục vụ, thuế GTGT; theo điểm bán và theo hình thức thu.', to: '/bao-cao?tab=r', perm: 'report.view' },
  { group: 'Doanh thu', name: 'So sánh các cơ sở', text: 'Công suất, ADR, RevPAR và doanh thu phòng, ăn uống, khác của từng cơ sở được vào.', to: '/bao-cao?tab=x', perm: 'report.view' },
  { group: 'Doanh thu', name: 'Ca thu ngân', text: 'Tiền đầu ca, thu, chi, tiền cuối ca theo hệ thống và tiền đếm được của từng ca.', to: '/hoa-don', perm: 'shift.view' },
  { group: 'Doanh thu', name: 'Sổ phiếu thu, chi', text: 'Mọi phiếu thu, hoàn tiền theo ngày và hình thức, cả phiếu đã hủy.', to: '/hoa-don', perm: 'billing.payments' },
  { group: 'Doanh thu', name: 'Công nợ đối tác', text: 'Sổ nợ từng công ty, đại lý, OTA: ghi nợ, đã thu, còn nợ, hạn mức.', to: '/doi-tac', perm: 'partner.ledger' },
  { group: 'Nhà hàng', name: 'Món bán chạy và giá vốn', text: 'Số phần, tiền món, giá vốn nguyên liệu và tỷ lệ vốn trên giá bán của từng món.', to: '/bao-cao?tab=m', perm: 'report.view' },
  { group: 'Vận hành', name: 'Năng suất buồng phòng', text: 'Số phòng mỗi nhân viên đã dọn, trong đó phòng trả, số phút bình quân mỗi phòng.', to: '/bao-cao?tab=h', perm: 'report.view' },
  { group: 'Vận hành', name: 'Phiếu sửa chữa', text: 'Phiếu báo hỏng đang mở và đã xong, người sửa, chi phí.', to: '/sua-chua', perm: 'ticket.view' },
  { group: 'Kho', name: 'Nhập xuất tồn', text: 'Tồn đầu kỳ, nhập, xuất, tồn cuối kỳ và giá trị tồn theo từng mặt hàng, lọc theo kho.', to: '/bao-cao?tab=kho', perm: 'report.view' },
  { group: 'Kho', name: 'Tồn kho và sổ kho', text: 'Tồn hiện tại, hàng dưới mức tối thiểu, mọi phiếu nhập xuất của từng kho.', to: '/kho', perm: 'stock.view' },
  { group: 'Kho', name: 'Đơn mua hàng', text: 'Đơn mua theo trạng thái chờ duyệt, chờ nhận, đã nhận.', to: '/mua-hang', perm: 'purchase.view' },
  { group: 'Quản trị', name: 'Nhật ký thao tác', text: 'Ai làm gì, lúc nào, ở phân hệ nào, từ máy nào; cả lần đăng nhập và lần bị từ chối.', to: '/nhat-ky', perm: 'audit.view' },
]

/** Danh mục báo cáo: báo cáo chuẩn của hệ thống và báo cáo động tạo từ câu truy vấn. */
export default function ReportList() {
  const s = useSession(), [q, setQ] = useState(''), [kind, setKind] = useState<string>('all')
  const dyn = useGet<any[]>(s.can('dynreport.view') ? '/dyn-reports' : null).data ?? []
  const match = (x: string) => !q || fold(x).includes(fold(q))
  const std = standard.filter(r => s.can(r.perm) && match(r.name + ' ' + r.text + ' ' + r.group))
  const dy = dyn.filter(r => r.isActive && match(r.name + ' ' + r.description + ' ' + r.group))
  const groups = [...new Set([...std.map(r => r.group), ...dy.map(r => r.group || 'Khác')])]
  return <Page title="Danh mục báo cáo" extra={<>{s.can('dynreport.design') && <Link to="/bao-cao-dong?new=1"><Button type="primary" icon={<PlusOutlined />}>Tạo báo cáo động</Button></Link>}</>}>
    <div className="bar"><Input.Search allowClear placeholder="Tìm báo cáo" onChange={e => setQ(e.target.value)} style={{ width: 300 }} /><Segmented value={kind} onChange={v => setKind(v as string)} options={[{ value: 'all', label: `Tất cả (${std.length + dy.length})` }, { value: 'std', label: `Báo cáo chuẩn (${std.length})` }, { value: 'dyn', label: `Báo cáo động (${dy.length})` }]} /></div>
    {groups.map(g => { const a = kind === 'dyn' ? [] : std.filter(r => r.group === g), b = kind === 'std' ? [] : dy.filter(r => (r.group || 'Khác') === g); return a.length + b.length > 0 && <Panel key={g} title={g}>
      <div className="wlist">{a.map(r => <Link key={r.name} to={r.to} className="rcard"><BarChartOutlined /> <b>{r.name}</b><small>{r.text}</small><small className="mute">Báo cáo chuẩn</small></Link>)}
        {b.map(r => <Link key={r.id} to={`/bao-cao-dong/${r.id}`} className="rcard"><CodeOutlined /> <b>{r.name}</b><small>{r.description}</small><small className="mute">Báo cáo động · {r.code}</small></Link>)}</div></Panel> })}
    {!groups.length && <Empty description="Không có báo cáo phù hợp" />}
  </Page>
}
