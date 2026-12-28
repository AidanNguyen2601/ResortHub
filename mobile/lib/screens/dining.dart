import 'package:flutter/material.dart';

import '../ui.dart';

/// Sơ đồ bàn của một điểm bán.
class FloorPage extends StatefulWidget {
  const FloorPage({super.key});
  @override
  State<FloorPage> createState() => _FloorPageState();
}

class _FloorPageState extends State<FloorPage> {
  int? outletId;

  Future<void> open(Map<String, dynamic> body, Future<void> Function() reload) async {
    dynamic r;
    if (await attempt(context, () async => r = await ApiScope.read(context).post('/orders', {'outletId': outletId, ...body})) && mounted) await go(context, OrderPage(r['id']));
    await reload();
  }

  Future<void> tapTable(dynamic table, List<dynamic> orders, Future<void> Function() reload) async {
    if (orders.length == 1) {
      await go(context, OrderPage(orders.first['id']));
      return reload();
    }
    final v = await showModalBottomSheet<Object>(
      context: context,
      showDragHandle: true,
      isScrollControlled: true,
      builder: (c) => SafeArea(
        child: Padding(
          padding: const EdgeInsets.fromLTRB(18, 0, 18, 18),
          child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Heading('Bàn ${table['name']}'),
            for (final o in orders) Padding(padding: const EdgeInsets.only(bottom: 8), child: OutlinedButton(onPressed: () => Navigator.pop(c, o), child: Text('${o['code']}, ${dong(o['gross'])}'))),
            const Padding(padding: EdgeInsets.symmetric(vertical: 8), child: Text('Mở phiếu mới, bao nhiêu khách?')),
            Wrap(spacing: 8, runSpacing: 8, children: [for (var n = 1; n <= 12; n++) SizedBox(width: 68, child: OutlinedButton(onPressed: () => Navigator.pop(c, n), child: Text('$n')))]),
          ]),
        ),
      ),
    );
    if (v == null || !mounted) return;
    if (v is int) return open({'kind': 'DineIn', 'tableId': table['id'], 'covers': v}, reload);
    await go(context, OrderPage((v as Map)['id']));
    await reload();
  }

  Future<void> roomService(Future<void> Function() reload) async {
    final stay = await go<dynamic>(context, const PickRoom());
    if (stay != null && mounted) await open({'kind': 'RoomService', 'stayId': stay['id'], 'covers': 1}, reload);
  }

  @override
  Widget build(BuildContext context) => Loader(
        path: '/outlets',
        builder: (context, data, _) {
          final outlets = [...(data as List).where((o) => o['isActive'] == true)];
          if (outlets.isEmpty) return const Rows(children: [], empty: 'Chưa có điểm bán. Quản lý thêm ở trang web.');
          final outlet = outlets.firstWhere((o) => o['id'] == outletId, orElse: () => outlets.first);
          outletId = outlet['id'];
          final tables = [...(outlet['tables'] as List).where((x) => x['isActive'] == true)];
          final zones = <String>{for (final x in tables) '${x['zone']}'};
          return Loader(
            path: '/orders?open=true&outletId=$outletId&size=100',
            every: const Duration(seconds: 15),
            builder: (context, page, reload) {
              final orders = page['items'] as List;
              final loose = [...orders.where((o) => o['tableId'] == null)];
              return Rows(children: [
                if (outlets.length > 1) SingleChildScrollView(scrollDirection: Axis.horizontal, child: SegmentedButton<int>(showSelectedIcon: false, segments: [for (final o in outlets) ButtonSegment(value: o['id'] as int, label: Text('${o['name']}'))], selected: {outletId!}, onSelectionChanged: (v) => setState(() => outletId = v.first))),
                const SizedBox(height: 10),
                Row(children: [Expanded(child: OutlinedButton(onPressed: () => roomService(reload), child: const Text('Phục vụ phòng'))), const SizedBox(width: 10), Expanded(child: OutlinedButton(onPressed: () => open({'kind': 'Takeaway'}, reload), child: const Text('Mang đi')))]),
                if (loose.isNotEmpty) ...[
                  const Heading('Phục vụ phòng, mang đi'),
                  _grid([for (final o in loose) _tile(o['room'] != null ? 'Phòng ${o['room']}' : 'Mang đi', [o], '', () async { await go(context, OrderPage(o['id'])); await reload(); })]),
                ],
                for (final z in zones) ...[
                  Heading(z.isEmpty ? 'Bàn' : z),
                  _grid([
                    for (final x in tables.where((x) => '${x['zone']}' == z))
                      () {
                        final mine = [...orders.where((o) => o['tableId'] == x['id'])];
                        return _tile('${x['name']}', mine, '${x['seats']} ghế, trống', () => tapTable(x, mine, reload));
                      }(),
                  ]),
                ],
              ]);
            },
          );
        },
      );

  Widget _grid(List<Widget> children) => GridView(
        gridDelegate: const SliverGridDelegateWithMaxCrossAxisExtent(maxCrossAxisExtent: 150, mainAxisExtent: 104, mainAxisSpacing: 8, crossAxisSpacing: 8),
        shrinkWrap: true,
        physics: const NeverScrollableScrollPhysics(),
        children: children,
      );

  Widget _tile(String name, List<dynamic> orders, String empty, VoidCallback onTap) {
    final ready = orders.fold<num>(0, (a, o) => a + (o['ready'] as num));
    final sum = orders.fold<num>(0, (a, o) => a + (o['gross'] as num) * (1 - (o['discountPercent'] as num) / 100));
    return Material(
      color: ready > 0 ? tint('Open').$1 : orders.isEmpty ? Colors.white : tint('Ready').$1,
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(6), side: const BorderSide(color: Color(0xFFD3DEE2))),
      child: InkWell(
        onTap: onTap,
        child: Padding(
          padding: const EdgeInsets.all(9),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(name, maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(fontFamily: titleFont, fontSize: 19, fontWeight: FontWeight.w700, color: ink)),
            if (orders.isEmpty) Text(empty, style: const TextStyle(fontSize: 13, color: slate)) else ...[Text(ago(orders.first['openedAt']), maxLines: 1, style: const TextStyle(fontSize: 13)), Text(money(sum), style: const TextStyle(fontWeight: FontWeight.w600)), if (ready > 0) Text('${q(ready)} món xong', maxLines: 1, style: const TextStyle(fontSize: 13, fontWeight: FontWeight.w600))],
          ]),
        ),
      ),
    );
  }
}

class PickRoom extends StatefulWidget {
  const PickRoom({super.key});
  @override
  State<PickRoom> createState() => _PickRoomState();
}

class _PickRoomState extends State<PickRoom> {
  String find = '';
  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('Chọn phòng')),
        body: Loader(
          path: '/stays/in-house',
          builder: (context, data, _) => Rows(children: [
            TextField(onChanged: (v) => setState(() => find = v.toLowerCase()), decoration: const InputDecoration(labelText: 'Số phòng hoặc tên khách')),
            const SizedBox(height: 12),
            for (final x in data as List)
              if ('${x['room']} ${x['guest']}'.toLowerCase().contains(find)) Box(onTap: () => Navigator.pop(context, x), child: Row(children: [SizedBox(width: 64, child: Text('${x['room']}', style: const TextStyle(fontFamily: titleFont, fontSize: 20, fontWeight: FontWeight.w700))), Expanded(child: Text('${x['guest']}'))])),
          ]),
        ),
      );
}

/// Phiếu gọi món.
class OrderPage extends StatelessWidget {
  const OrderPage(this.id, {super.key});
  final int id;

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('Phiếu gọi món')),
        body: Loader(
          path: '/orders/$id',
          every: const Duration(seconds: 20),
          builder: (context, o, reload) {
            final api = ApiScope.read(context);
            final lines = o['lines'] as List;
            final drafts = [...lines.where((l) => l['status'] == 'Draft')];
            final open = o['status'] == 'Open';
            Future<void> act(Future<void> Function() f, [String? ok]) async {
              if (await attempt(context, f, ok)) await reload();
            }

            return Rows(children: [
              Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text(o['table'] != null ? 'Bàn ${o['table']}' : o['room'] != null ? 'Phòng ${o['room']}' : 'Mang đi', style: const TextStyle(fontFamily: titleFont, fontSize: 28, fontWeight: FontWeight.w700, color: ink)), Text('${o['outlet']}, ${o['code']}, ${o['covers']} khách', style: const TextStyle(color: slate))])),
                Text(dong(o['total']), style: const TextStyle(fontFamily: titleFont, fontSize: 22, fontWeight: FontWeight.w700)),
              ]),
              if ('${o['note']}'.isNotEmpty) Padding(padding: const EdgeInsets.only(top: 6), child: Text('${o['note']}', style: const TextStyle(color: rose))),
              const SizedBox(height: 14),
              if (open)
                Row(children: [
                  Expanded(child: BusyButton('Thêm món', () async { await go(context, MenuPage(id, o['outletId'])); await reload(); }, quiet: drafts.isNotEmpty)),
                  if (drafts.isNotEmpty) ...[const SizedBox(width: 10), Expanded(child: BusyButton('Gửi bếp ${drafts.length} món', () => act(() => api.post('/orders/$id/send'), 'Đã gửi bếp.')))],
                ]),
              const SizedBox(height: 12),
              for (final l in lines.reversed)
                Box(
                  child: Row(children: [
                    Expanded(
                      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                        Text('${q(l['qty'])} × ${l['name']}', style: TextStyle(fontSize: 16, fontWeight: FontWeight.w600, decoration: l['status'] == 'Voided' ? TextDecoration.lineThrough : null)),
                        if ('${l['note']}'.isNotEmpty) Text('${l['note']}', style: const TextStyle(color: rose)),
                        const SizedBox(height: 5),
                        Row(children: [Tag(dishNames[l['status']] ?? '', l['status']), const SizedBox(width: 8), Text(money((l['qty'] as num) * (l['price'] as num)), style: const TextStyle(color: slate))]),
                      ]),
                    ),
                    if (l['status'] == 'Draft') ...[
                      IconButton(tooltip: 'Dặn bếp', icon: const Icon(Icons.edit_note), onPressed: () async {
                        final note = await ask(context, 'Dặn bếp: ${l['name']}', 'Ví dụ: ít cay, không hành', 'Lưu', first: '${l['note']}');
                        if (note != null && context.mounted) await act(() => api.post('/orders/$id/dishes/${l['id']}/qty?qty=${l['qty']}&note=${Uri.encodeQueryComponent(note)}'));
                      }),
                      Stepper2((l['qty'] as num).toInt(), (v) => act(() => api.post('/orders/$id/dishes/${l['id']}/qty?qty=$v'))),
                    ],
                    if (l['status'] == 'Ready' && open) FilledButton(onPressed: () => act(() => api.post('/kitchen/${l['id']}/Served')), child: const Text('Đã mang ra')),
                  ]),
                ),
              if (open && drafts.isEmpty && lines.any((l) => l['status'] != 'Voided')) ...[
                const SizedBox(height: 8),
                if (o['stayId'] != null)
                  BusyButton('Ghi vào hóa đơn phòng', () async {
                    if (await confirm(context, 'Ghi ${dong(o['total'])} vào hóa đơn phòng?', 'Phiếu sẽ đóng. Đưa khách ký xác nhận trước khi ghi.', 'Ghi vào phòng') && context.mounted && await attempt(context, () => api.post('/orders/$id/close', {'stayId': o['stayId']}), 'Đã ghi vào hóa đơn phòng.') && context.mounted) Navigator.pop(context);
                  }, quiet: true)
                else
                  const Text('Khách trả tiền: thu ngân tính tiền trên máy.', textAlign: TextAlign.center, style: TextStyle(color: slate)),
              ],
            ]);
          },
        ),
      );
}

/// Chạm món để thêm vào phiếu.
class MenuPage extends StatefulWidget {
  const MenuPage(this.orderId, this.outletId, {super.key});
  final int orderId, outletId;
  @override
  State<MenuPage> createState() => _MenuPageState();
}

class _MenuPageState extends State<MenuPage> {
  final chosen = <int, int>{};
  String find = '';

  @override
  Widget build(BuildContext context) {
    final count = chosen.values.fold(0, (a, b) => a + b);
    return Scaffold(
      appBar: AppBar(title: const Text('Chọn món')),
      body: Loader(
        path: '/menu-categories',
        builder: (context, cats, _) => Loader(
          path: '/menu?outletId=${widget.outletId}',
          builder: (context, data, _) => Rows(children: [
            TextField(onChanged: (v) => setState(() => find = v.toLowerCase()), decoration: const InputDecoration(labelText: 'Tìm món')),
            for (final c in cats as List)
              ...() {
                final list = [...(data as List).where((m) => m['categoryId'] == c['id'] && '${m['name']}'.toLowerCase().contains(find))];
                return [
                  if (list.isNotEmpty) Heading('${c['name']}'),
                  for (final m in list)
                    Box(
                      onTap: m['available'] == true ? () => setState(() => chosen[m['id']] = (chosen[m['id']] ?? 0) + 1) : null,
                      child: Row(children: [
                        Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text('${m['name']}', style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w600)), Text(m['available'] == true ? dong(m['price']) : 'Hết món', style: TextStyle(color: m['available'] == true ? slate : rose))])),
                        if ((chosen[m['id']] ?? 0) > 0) Stepper2(chosen[m['id']]!, (v) => setState(() => chosen[m['id']] = v)),
                      ]),
                    ),
                ];
              }(),
          ]),
        ),
      ),
      bottomNavigationBar: count == 0
          ? null
          : SafeArea(
              child: Padding(
                padding: const EdgeInsets.all(12),
                child: BusyButton('Thêm $count món vào phiếu', () async {
                  final body = [for (final e in chosen.entries) if (e.value > 0) {'menuItemId': e.key, 'qty': e.value}];
                  if (await attempt(context, () => ApiScope.read(context).post('/orders/${widget.orderId}/dishes', body)) && context.mounted) Navigator.pop(context);
                }),
              ),
            ),
    );
  }
}

/// Món chờ làm của bếp hoặc bar; với phục vụ chỉ hiện món đã xong để mang ra.
class KitchenPage extends StatefulWidget {
  const KitchenPage({super.key, this.readyOnly = false});
  final bool readyOnly;
  @override
  State<KitchenPage> createState() => _KitchenPageState();
}

class _KitchenPageState extends State<KitchenPage> {
  String station = 'Kitchen';

  @override
  Widget build(BuildContext context) => Loader(
        path: widget.readyOnly ? '/kitchen' : '/kitchen?station=$station',
        every: const Duration(seconds: 8),
        builder: (context, data, reload) {
          final slips = <int, List<dynamic>>{};
          for (final l in data as List) {
            if (!widget.readyOnly || l['status'] == 'Ready') slips.putIfAbsent(l['orderId'], () => []).add(l);
          }
          const next = {'Sent': 'Cooking', 'Cooking': 'Ready', 'Ready': 'Served'}, word = {'Sent': 'Bắt đầu', 'Cooking': 'Xong', 'Ready': 'Mang ra'};
          return Rows(children: [
            if (!widget.readyOnly) Padding(padding: const EdgeInsets.only(bottom: 12), child: SegmentedButton<String>(showSelectedIcon: false, segments: const [ButtonSegment(value: 'Kitchen', label: Text('Bếp')), ButtonSegment(value: 'Bar', label: Text('Quầy bar'))], selected: {station}, onSelectionChanged: (v) => setState(() => station = v.first))),
            if (slips.isEmpty) Padding(padding: const EdgeInsets.all(32), child: Text(widget.readyOnly ? 'Chưa có món nào chờ mang ra' : 'Không có món đang chờ', textAlign: TextAlign.center, style: const TextStyle(color: slate, fontSize: 16))),
            for (final s in slips.values)
              Box(
                padding: EdgeInsets.zero,
                child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                  Container(
                    color: DateTime.now().difference(DateTime.parse(s.first['sentAt'])).inMinutes >= 25 ? rose : ink,
                    padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 10),
                    child: Row(children: [Expanded(child: Text(s.first['table'] != null ? 'Bàn ${s.first['table']}' : s.first['room'] != null ? 'Phòng ${s.first['room']}' : 'Mang đi', style: const TextStyle(color: Colors.white, fontFamily: titleFont, fontSize: 20, fontWeight: FontWeight.w700))), Text(ago(s.first['sentAt']), style: const TextStyle(color: Colors.white, fontWeight: FontWeight.w600))]),
                  ),
                  if ('${s.first['note']}'.isNotEmpty) Padding(padding: const EdgeInsets.fromLTRB(14, 10, 14, 0), child: Text('${s.first['note']}', style: const TextStyle(color: rose))),
                  for (final l in s)
                    Padding(
                      padding: const EdgeInsets.fromLTRB(14, 8, 8, 8),
                      child: Row(children: [
                        Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text('${q(l['qty'])}  ${l['name']}', style: const TextStyle(fontSize: 17, fontWeight: FontWeight.w600)), if ('${l['remark']}'.isNotEmpty) Text('${l['remark']}', style: const TextStyle(color: rose, fontWeight: FontWeight.w600))])),
                        const SizedBox(width: 8),
                        SizedBox(width: 118, child: BusyButton(word[l['status']] ?? '', () async { if (await attempt(context, () => ApiScope.read(context).post('/kitchen/${l['id']}/${next[l['status']]}'))) await reload(); }, quiet: l['status'] == 'Sent')),
                      ]),
                    ),
                ]),
              ),
          ]);
        },
      );
}

/// Bếp báo hết món; món báo hết biến mất ở mọi nơi gọi món.
class SoldOutPage extends StatelessWidget {
  const SoldOutPage({super.key});
  @override
  Widget build(BuildContext context) => Loader(
        path: '/menu?full=true',
        builder: (context, data, reload) {
          final list = [...(data as List).where((m) => m['isActive'] == true)]..sort((a, b) => (a['available'] == true ? 1 : 0) - (b['available'] == true ? 1 : 0));
          return Rows(empty: 'Chưa có món', children: [
            for (final m in list)
              Box(
                padding: EdgeInsets.zero,
                child: SwitchListTile(title: Text('${m['name']}'), subtitle: Text(m['available'] == true ? 'Đang bán' : 'Đang báo hết', style: TextStyle(color: m['available'] == true ? slate : rose)), value: m['available'] == true, onChanged: (v) async { if (await attempt(context, () => ApiScope.read(context).post('/menu/${m['id']}/available?on=$v'), v ? 'Đã mở bán lại.' : 'Đã báo hết món.')) await reload(); }),
              ),
          ]);
        },
      );
}
