import { describe, expect, it } from 'vitest'
import { basePath, favMax, favShortcut, moveFav, removeFav, renameFav, toggleFav, visibleFavs, type Fav } from './fav'

const f = (to: string, name = to): Fav => ({ to, name })
const tos = (l: Fav[]) => l.map(x => x.to)

describe('ghim, bỏ ghim', () => {
  it('ghim trang chưa có, thêm vào cuối', () => {
    const l = toggleFav([f('/so-do')], '/chot-ngay', 'Chốt ngày')
    expect(l).toEqual([f('/so-do'), f('/chot-ngay', 'Chốt ngày')])
  })
  it('bấm lại trang đã ghim thì bỏ ghim', () => {
    expect(tos(toggleFav([f('/so-do'), f('/chot-ngay')], '/so-do', 'Sơ đồ phòng'))).toEqual(['/chot-ngay'])
  })
  it('cùng trang khác tab là hai trang yêu thích khác nhau', () => {
    const l = toggleFav(toggleFav([], '/bao-cao?tab=o', 'Công suất'), '/bao-cao?tab=huy', 'Hủy')
    expect(tos(l)).toEqual(['/bao-cao?tab=o', '/bao-cao?tab=huy'])
  })
  it('tên trống hoặc chỉ khoảng trắng thì dùng đường dẫn, tên được bỏ khoảng trắng hai đầu', () => {
    expect(toggleFav([], '/kho', '   ')[0].name).toBe('/kho')
    expect(toggleFav([], '/kho', '  Tồn kho ')[0].name).toBe('Tồn kho')
  })
  it(`đủ ${favMax} trang thì không ghim thêm, nhưng vẫn bỏ ghim được`, () => {
    const full = Array.from({ length: favMax }, (_, i) => f(`/trang-${i}`))
    expect(toggleFav(full, '/moi', 'Mới')).toHaveLength(favMax)
    expect(toggleFav(full, '/moi', 'Mới')).not.toContainEqual(f('/moi', 'Mới'))
    expect(toggleFav(full, '/trang-3', '')).toHaveLength(favMax - 1)
  })
  it('không làm đổi danh sách gốc', () => {
    const l = [f('/so-do')]
    toggleFav(l, '/kho', 'Kho'); removeFav(l, '/so-do'); moveFav([...l, f('/kho')], '/kho', '/so-do')
    expect(l).toEqual([f('/so-do')])
  })
})

describe('bỏ ghim, đổi tên', () => {
  it('bỏ đúng trang, trang không có thì giữ nguyên', () => {
    const l = [f('/a'), f('/b'), f('/c')]
    expect(tos(removeFav(l, '/b'))).toEqual(['/a', '/c'])
    expect(removeFav(l, '/x')).toEqual(l)
  })
  it('đổi tên, tên trống thì giữ tên cũ', () => {
    expect(renameFav([f('/a', 'Cũ')], '/a', ' Mới ')[0].name).toBe('Mới')
    expect(renameFav([f('/a', 'Cũ')], '/a', '  ')[0].name).toBe('Cũ')
  })
})

describe('kéo đổi thứ tự', () => {
  const l = [f('/a'), f('/b'), f('/c'), f('/d')]
  it('kéo xuống: thả vào chỗ của trang đích', () => expect(tos(moveFav(l, '/a', '/c'))).toEqual(['/b', '/a', '/c', '/d']))
  it('kéo lên đầu', () => expect(tos(moveFav(l, '/d', '/a'))).toEqual(['/d', '/a', '/b', '/c']))
  it('thả vào chính nó, hoặc trang không có, thì giữ nguyên', () => {
    expect(moveFav(l, '/b', '/b')).toEqual(l)
    expect(moveFav(l, '/x', '/b')).toEqual(l)
    expect(moveFav(l, '/b', '/x')).toEqual(l)
  })
})

describe('đường dẫn gốc', () => {
  it.each([['/dat-phong/12', '/dat-phong'], ['/bao-cao?tab=huy', '/bao-cao'], ['/bao-cao-dong/5?x=1', '/bao-cao-dong'], ['/', '/'], ['/?q=1', '/'], ['/so-do', '/so-do']])('%s thành %s', (a, b) => expect(basePath(a)).toBe(b))
})

describe('ẩn trang không còn quyền xem', () => {
  // Các mục menu giống thật: đường dẫn và quyền xem.
  const items = [{ to: '/' }, { to: '/dat-phong', perm: ['booking.view'] }, { to: '/bao-cao', perm: ['report.view'] }, { to: '/bao-cao-dong', perm: ['dynreport.view'] }, { to: '/nhat-ky', perm: ['audit.view'] }, { to: '/danh-muc-bao-cao', perm: ['report.view', 'dynreport.view'] }, { to: '/huong-dan' }]
  const as = (...grants: string[]) => (...keys: string[]) => keys.some(k => grants.includes(k))
  const all = [f('/'), f('/dat-phong/12'), f('/bao-cao?tab=huy'), f('/bao-cao-dong/3'), f('/nhat-ky'), f('/danh-muc-bao-cao'), f('/huong-dan')]

  it('quản trị thấy hết', () => expect(visibleFavs(all, items, () => true)).toEqual(all))
  it('người không có quyền nào chỉ thấy các trang không cần quyền', () => expect(tos(visibleFavs(all, items, as()))).toEqual(['/', '/huong-dan']))
  it('trang chi tiết và tab theo quyền của trang gốc', () => expect(tos(visibleFavs(all, items, as('booking.view', 'report.view')))).toEqual(['/', '/dat-phong/12', '/bao-cao?tab=huy', '/danh-muc-bao-cao', '/huong-dan']))
  it('báo cáo động theo quyền báo cáo động, không nhầm với báo cáo chuẩn có đường dẫn gần giống', () => {
    expect(tos(visibleFavs(all, items, as('dynreport.view')))).toEqual(['/', '/bao-cao-dong/3', '/danh-muc-bao-cao', '/huong-dan'])
    expect(tos(visibleFavs(all, items, as('report.view')))).not.toContain('/bao-cao-dong/3')
  })
  it('mục có nhiều quyền: có một trong các quyền là thấy', () => expect(tos(visibleFavs([f('/danh-muc-bao-cao')], items, as('dynreport.view')))).toEqual(['/danh-muc-bao-cao']))
  it('chỉ ẩn, không làm mất thứ tự các trang còn lại', () => expect(tos(visibleFavs([f('/nhat-ky'), f('/'), f('/dat-phong')], items, as('booking.view')))).toEqual(['/', '/dat-phong']))
  it('trang con không có trong menu theo quyền của mục cha gần nhất', () => {
    const menu = [{ to: '/su-kien', perm: ['event.view'] }]
    expect(visibleFavs([f('/su-kien/5/lenh-phuc-vu')], menu, as())).toEqual([])
    expect(tos(visibleFavs([f('/su-kien/5/lenh-phuc-vu')], menu, as('event.view')))).toEqual(['/su-kien/5/lenh-phuc-vu'])
  })
  it('mục cha chỉ khớp theo ranh giới dấu /: /bao-cao không áp quyền lên /bao-cao-dong', () => {
    const menu = [{ to: '/bao-cao', perm: ['report.view'] }]
    expect(tos(visibleFavs([f('/bao-cao-dong')], menu, as()))).toEqual(['/bao-cao-dong'])
  })
})

describe('phím Alt + 1 … 9', () => {
  const l = [f('/so-do'), f('/chot-ngay'), f('/bao-cao?tab=huy')]
  const key = (code: string, more: Partial<{ altKey: boolean; ctrlKey: boolean; metaKey: boolean }> = {}) => ({ altKey: true, code, ...more })
  it('Alt + số mở trang ở vị trí đó, kể cả phím số bên phải bàn phím', () => {
    expect(favShortcut(key('Digit1'), l)).toBe('/so-do')
    expect(favShortcut(key('Digit3'), l)).toBe('/bao-cao?tab=huy')
    expect(favShortcut(key('Numpad2'), l)).toBe('/chot-ngay')
  })
  it('vị trí chưa có trang, phím 0, hoặc không phải phím số thì không làm gì', () => {
    expect(favShortcut(key('Digit4'), l)).toBeNull()
    expect(favShortcut(key('Digit0'), l)).toBeNull()
    expect(favShortcut(key('KeyT'), l)).toBeNull()
  })
  it('phải có Alt, và không kèm Ctrl (Ctrl + Alt là AltGr trên một số bàn phím) hay Cmd', () => {
    expect(favShortcut(key('Digit1', { altKey: false }), l)).toBeNull()
    expect(favShortcut(key('Digit1', { ctrlKey: true }), l)).toBeNull()
    expect(favShortcut(key('Digit1', { metaKey: true }), l)).toBeNull()
  })
})
