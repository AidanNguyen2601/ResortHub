import 'package:flutter/material.dart';

import '../ui.dart';

/// Tình hình trong ngày; lễ tân nhận phòng ngay tại đây.
class TodayPage extends StatelessWidget {
  const TodayPage({super.key});
  @override
  Widget build(BuildContext context) {
    final api = ApiScope.of(context);
    final desk = api.can(['Manager', 'FrontDesk']);
    return Loader(
      path: '/dashboard',
      every: const Duration(seconds: 60),
      builder: (context, x, reload) {
        final w = x['waiting'];
        final tonight = (x['forecast'] as List).isEmpty ? 0 : x['forecast'][0]['sold'] as num;
        final today = (x['today'] as List).fold<num>(0, (a, r) => a + (r['amount'] as num));
        return Rows(children: [
          Text('${api.property['name'] ?? ''}, ngày ${date(x['date'])}', style: const TextStyle(color: slate, fontSize: 15)),
          if ((x['behind'] as num) > 0) Padding(padding: const EdgeInsets.only(top: 8), child: Tag('Chưa chốt ngày ${date(x['date'])}', 'Open')),
          const SizedBox(height: 10),
          Pairs([
            Figure(x['rooms'] == 0 ? '0%' : '${q((1000 * tonight / (x['rooms'] as num)).round() / 10)}%', 'công suất đêm nay, $tonight/${x['rooms']} phòng'),
            Figure('${x['inHouse']}', 'phòng đang ở, ${x['guests']} khách'),
            Figure('${(x['arrivals'] as List).length}', 'chờ nhận phòng, đã nhận ${x['arrived']}'),
            Figure('${(x['departures'] as List).length}', 'chờ trả phòng, đã trả ${x['departed']}'),
          ]),
          Box(
            child: Column(children: [
              if (api.can(['Manager', 'Accountant'])) Line('Doanh thu đã ghi hôm nay', dong(today), bold: true),
              for (final (label, k) in [('Khách báo đã chuyển cọc', 'claims'), ('Yêu cầu của khách', 'requests'), ('Phiếu sửa chữa', 'tickets'), ('Đơn mua chờ duyệt', 'purchases'), ('Mặt hàng dưới mức tối thiểu', 'lowStock')])
                if ((w[k] as num) > 0) Line(label, '${w[k]}'),
            ]),
          ),
          Heading('Khách đến (${(x['arrivals'] as List).length})'),
          for (final a in x['arrivals'])
            Box(
              child: Row(children: [
                Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text('${a['guest']}${a['vip'] == true ? ', VIP' : ''}', style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w600)), Text('${a['room'] ?? 'Chưa xếp phòng'}, ${a['type']}, đi ${dm(a['departure'])}', style: TextStyle(color: a['room'] == null ? rose : slate))])),
                if (desk && a['room'] != null)
                  SizedBox(width: 128, child: BusyButton('Nhận phòng', () async {
                    if (await confirm(context, 'Nhận phòng ${a['room']} cho ${a['guest']}?', 'Kiểm tra giấy tờ của khách trước.', 'Nhận phòng') && context.mounted && await attempt(context, () => api.post('/stays/${a['id']}/check-in'), 'Đã nhận phòng ${a['room']}.')) await reload();
                  })),
              ]),
            ),
          Heading('Khách đi (${(x['departures'] as List).length})'),
          for (final a in x['departures']) Box(child: Line('${a['room']}  ${a['guest']}', dong(a['balance']), note: (a['balance'] as num) > 0 ? 'Còn phải thu, trả phòng tại quầy' : 'Đã đủ tiền', color: (a['balance'] as num) > 0 ? rose : null)),
        ]);
      },
    );
  }
}

/// Doanh thu theo ngày và bộ phận; quản trị chuỗi xem thêm so sánh cơ sở.
class RevenuePage extends StatefulWidget {
  const RevenuePage({super.key});
  @override
  State<RevenuePage> createState() => _RevenuePageState();
}

class _RevenuePageState extends State<RevenuePage> {
  int days = 7;
  static const kinds = {'Room': 'Tiền phòng', 'Food': 'Món ăn', 'Beverage': 'Đồ uống', 'Minibar': 'Minibar', 'Spa': 'Spa', 'Pool': 'Hồ bơi', 'Tour': 'Tour', 'Transport': 'Đưa đón', 'Laundry': 'Giặt ủi', 'Event': 'Sự kiện', 'Fee': 'Phụ thu', 'Damage': 'Bồi thường', 'Other': 'Khác', 'Discount': 'Giảm giá'};

  @override
  Widget build(BuildContext context) {
    final to = DateTime.now(), from = to.subtract(Duration(days: days - 1));
    final span = 'from=${isoDate(from)}&to=${isoDate(to)}';
    return Loader(
      path: '/reports/chain?$span',
      builder: (context, chain, _) => Loader(
        path: '/reports/revenue?$span',
        builder: (context, x, _) {
          final list = x['days'] as List;
          num of(dynamic r) => (r['room'] as num) + (r['food'] as num) + (r['other'] as num);
          final top = list.fold<num>(1, (a, r) => of(r) > a ? of(r) : a);
          num sum(String k) => (x['kinds'] as List).fold<num>(0, (a, r) => a + (r[k] as num));
          return Rows(children: [
            SegmentedButton<int>(showSelectedIcon: false, segments: const [ButtonSegment(value: 7, label: Text('7 ngày')), ButtonSegment(value: 30, label: Text('30 ngày')), ButtonSegment(value: 90, label: Text('90 ngày'))], selected: {days}, onSelectionChanged: (v) => setState(() => days = v.first)),
            const SizedBox(height: 12),
            Pairs([Figure(short(sum('gross')), 'gồm thuế, phí phục vụ'), Figure(short(sum('net')), 'trước thuế, phí')]),
            if (list.isNotEmpty)
              Box(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text('Cao nhất ${short(top)} trong một ngày', style: const TextStyle(color: slate)),
                  const SizedBox(height: 10),
                  Semantics(
                    label: 'Doanh thu từng ngày: ${[for (final r in list) '${dm(r['date'])} ${short(of(r))}'].join(', ')}',
                    child: SizedBox(height: 130, child: Row(crossAxisAlignment: CrossAxisAlignment.end, children: [for (final r in list) Expanded(child: Tooltip(message: '${dm(r['date'])}: ${short(of(r))}', triggerMode: TooltipTriggerMode.tap, child: Container(height: 4 + 124 * (of(r) < 0 ? 0 : of(r) / top), margin: const EdgeInsets.symmetric(horizontal: 1), decoration: BoxDecoration(color: of(r) == top ? sea : const Color(0xFF82BAB0), borderRadius: const BorderRadius.vertical(top: Radius.circular(2))))))])),
                  ),
                  const SizedBox(height: 4),
                  Row(mainAxisAlignment: MainAxisAlignment.spaceBetween, children: [Text(dm(list.first['date']), style: const TextStyle(color: slate, fontSize: 13)), Text(dm(list.last['date']), style: const TextStyle(color: slate, fontSize: 13))]),
                ]),
              ),
            const Heading('Theo bộ phận'),
            Box(child: Column(children: [for (final r in x['kinds']) Line(kinds[r['kind']] ?? '${r['kind']}', money(r['gross']))])),
            const Heading('Các cơ sở'),
            for (final p in chain as List)
              Box(
                child: Column(children: [
                  Line('${p['name']}', short((p['room'] as num) + (p['food'] as num) + (p['other'] as num)), bold: true, note: '${p['city']}'),
                  Line('Công suất', '${q(p['occupancy']['total']['percent'])}%'),
                  Line('Giá bình quân mỗi đêm', dong(p['occupancy']['total']['adr'])),
                ]),
              ),
            const Text('Doanh thu từng cơ sở chưa gồm thuế và phí phục vụ.', style: TextStyle(color: slate)),
          ]);
        },
      ),
    );
  }
}

/// Việc cần quyết: tiền cọc khách báo đã chuyển và đơn mua chờ duyệt.
class ApprovalsPage extends StatelessWidget {
  const ApprovalsPage({super.key});
  @override
  Widget build(BuildContext context) {
    final api = ApiScope.of(context);
    final boss = api.can(['Manager']);
    return Loader(
      path: '/reservations?tab=claims&size=100',
      every: const Duration(seconds: 45),
      builder: (context, page, reload) => Rows(children: [
        const Heading('Đơn chờ cọc'),
        if ((page['items'] as List).isEmpty) const Text('Không có đơn nào chờ cọc.', style: TextStyle(color: slate)),
        for (final r in page['items'])
          Box(
            child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              Row(children: [Expanded(child: Text('${r['guest']}', style: const TextStyle(fontSize: 17, fontWeight: FontWeight.w700))), Tag(r['claimedAt'] != null ? 'Báo đã chuyển' : 'Giữ chỗ', r['claimedAt'] != null ? 'High' : 'Open')]),
              Text('${r['code']}, ${dm(r['arrival'])} đến ${dm(r['departure'])}, ${(r['rooms'] as List).length} phòng, ${r['channel']}'),
              Text(r['claimedAt'] != null ? 'Khách báo ${ago(r['claimedAt'])} trước' : r['holdUntil'] != null ? 'Giữ đến ${hm(r['holdUntil'])} ${dm(r['holdUntil'])}' : '', style: const TextStyle(color: slate)),
              Line('Cọc cần có', dong(r['depositDue']), bold: true),
              BusyButton('Tiền đã về, xác nhận đơn', () async {
                final v = await ask(context, 'Nhập số tiền đã vào tài khoản', 'Nội dung chuyển khoản RH ${r['code']}', 'Xác nhận', money: true, first: money(r['depositDue']));
                if (v == null || !context.mounted) return;
                if (await attempt(context, () => api.post('/reservations/${r['id']}/deposit', {'method': 'Transfer', 'amount': parseMoney(v), 'ref': 'Xác nhận trên app', 'kind': 'Deposit'}), 'Đã ghi cọc và xác nhận đơn ${r['code']}.')) await reload();
              }),
            ]),
          ),
        if (boss) const PurchaseApprovals(),
      ]),
    );
  }
}

class PurchaseApprovals extends StatefulWidget {
  const PurchaseApprovals({super.key});
  @override
  State<PurchaseApprovals> createState() => _PurchaseApprovalsState();
}

class _PurchaseApprovalsState extends State<PurchaseApprovals> {
  List<dynamic>? list;
  @override
  void initState() {
    super.initState();
    load();
  }

  Future<void> load() => attempt(context, () async {
        final r = await ApiScope.read(context).get('/purchases?status=Pending&size=100');
        if (mounted) setState(() => list = r['items']);
      });

  @override
  Widget build(BuildContext context) => Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        const Heading('Đơn mua chờ duyệt'),
        if (list?.isEmpty ?? false) const Text('Không có đơn mua nào chờ duyệt.', style: TextStyle(color: slate)),
        for (final x in list ?? [])
          Box(
            child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              Text('${x['supplier']}', style: const TextStyle(fontSize: 17, fontWeight: FontWeight.w700)),
              Text('${x['code']}, ${x['user']} lập, nhập ${x['warehouse']}', style: const TextStyle(color: slate)),
              if ('${x['note']}'.isNotEmpty) Text('${x['note']}'),
              for (final l in x['lines']) Line('${l['item']}', money((l['qty'] as num) * (l['price'] as num)), note: '${q(l['qty'])} ${l['unit']} × ${money(l['price'])}'),
              Line('Tổng', dong(x['total']), bold: true),
              BusyButton('Duyệt đơn', () async {
                if (await confirm(context, 'Duyệt ${dong(x['total'])}?', 'Đơn ${x['code']} của ${x['supplier']}.', 'Duyệt') && context.mounted && await attempt(context, () => ApiScope.read(context).post('/purchases/${x['id']}/approve'), 'Đã duyệt.')) await load();
              }),
            ]),
          ),
      ]);
}
