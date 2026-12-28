import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:qr_flutter/qr_flutter.dart';

import '../lang.dart';
import '../ui.dart';

Map<String, String> get _resNames => {'Hold': t('Giữ chỗ, chờ cọc', 'Held, awaiting deposit'), 'Confirmed': t('Đã xác nhận', 'Confirmed'), 'InHouse': t('Đang ở', 'Checked in'), 'CheckedOut': t('Đã trả phòng', 'Checked out'), 'Cancelled': t('Đã hủy', 'Cancelled'), 'NoShow': t('Không đến', 'Missed')};

/// Kỳ nghỉ: phòng, giờ nhận trả, việc cần làm trước khi đến và yêu cầu trong lúc ở.
class StayPage extends StatelessWidget {
  const StayPage({super.key});

  @override
  Widget build(BuildContext context) => Loader(
        path: '/guest/me',
        every: const Duration(seconds: 60),
        builder: (context, x, reload) {
          final p = x['property'], r = x['r'];
          final stays = [...(r['stays'] as List).where((s) => s['status'] != 'Cancelled')];
          final living = stays.any((s) => s['status'] == 'InHouse');
          final dep = x['deposit'];
          return Rows(children: [
            Container(
              padding: const EdgeInsets.all(20),
              decoration: BoxDecoration(color: ink, borderRadius: BorderRadius.circular(6)),
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text('${p['name']}', style: const TextStyle(fontFamily: titleFont, fontSize: 28, fontWeight: FontWeight.w700, color: Colors.white)),
                Text('${p['address']}', style: const TextStyle(color: Color(0xFFC9D8E3))),
                const SizedBox(height: 18),
                Row(children: [
                  for (final (label, day, time) in [(t('Nhận phòng', 'Check-in'), r['arrival'], p['checkIn']), (t('Trả phòng', 'Check-out'), r['departure'], p['checkOut'])])
                    Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text(label, style: const TextStyle(color: Color(0xFFC9D8E3))), Text(date(day), style: const TextStyle(color: Colors.white, fontSize: 19, fontWeight: FontWeight.w700)), Text('$time'.substring(0, 5), style: const TextStyle(color: Colors.white))])),
                ]),
              ]),
            ),
            const SizedBox(height: 12),
            Box(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Row(children: [Expanded(child: Text(t('Đơn ${r['code']}', 'Booking ${r['code']}'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 16))), Tag(_resNames[r['status']] ?? '', r['status'])]),
                for (final s in stays) Line(pick(s, 'type'), s['room'] != null && s['status'] != 'Booked' ? t('Phòng ${s['room']}', 'Room ${s['room']}') : '', note: '${pick(s, 'plan')}, ${t('${s['adults']} người lớn', '${s['adults']} adults')}${(s['children'] as num) > 0 ? t(', ${s['children']} trẻ em', ', ${s['children']} children') : ''}'),
              ]),
            ),
            if (dep != null)
              Box(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Heading(t('Chuyển cọc để giữ phòng', 'Pay the deposit to keep your room')),
                  Center(child: QrImageView(data: '${dep['qr']}', size: 210, semanticsLabel: t('Mã VietQR chuyển cọc', 'VietQR code for the deposit'))),
                  Line(t('Số tiền', 'Amount'), dong(dep['amount']), bold: true),
                  Line(t('Tài khoản', 'Account'), '${dep['bankAccount']}', note: '${dep['bankHolder']}'),
                  Line(t('Nội dung', 'Reference'), '${dep['content']}'),
                  Row(children: [
                    Expanded(child: BusyButton(t('Chép số tài khoản', 'Copy account'), () async { await Clipboard.setData(ClipboardData(text: '${dep['bankAccount']}')); if (context.mounted) toast(context, t('Đã chép.', 'Copied.')); }, quiet: true)),
                    const SizedBox(width: 10),
                    Expanded(child: BusyButton(t('Tôi đã chuyển', 'I have paid'), r['claimedAt'] != null ? null : () async { if (await attempt(context, () => ApiScope.read(context).post('/public/bookings/${r['code']}/claim?key=${x['secret']}'), t('Đã báo lễ tân.', 'The front desk has been told.'))) await reload(); })),
                  ]),
                  if (r['claimedAt'] != null) Padding(padding: const EdgeInsets.only(top: 8), child: Text(t('Lễ tân đang kiểm tra tiền về và sẽ xác nhận đơn.', 'The front desk is checking the transfer and will confirm your booking.'))),
                ]),
              ),
            for (final s in stays.where((s) => s['status'] == 'Booked' && r['status'] == 'Confirmed'))
              Box(
                child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                  Text(t('Khai báo trước để nhận phòng nhanh', 'Register now, check in faster'), style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w700)),
                  Text(t('${(s['guests'] as List).length} trên ${(s['adults'] as num) + (s['children'] as num)} khách đã khai báo.', '${(s['guests'] as List).length} of ${(s['adults'] as num) + (s['children'] as num)} guests registered.'), style: const TextStyle(color: slate)),
                  const SizedBox(height: 10),
                  BusyButton(t('Khai báo khách ở', 'Register guests'), () async { if (await go<bool>(context, PartyPage(s)) == true) await reload(); }),
                ]),
              ),
            if (living) const GuestRequests(),
            if (living || r['status'] == 'CheckedOut') Box(child: Row(children: [Expanded(child: Text(t('Kỳ nghỉ thế nào?', 'How is your stay?'), style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w600))), OutlinedButton(onPressed: () => go(context, const FeedbackPage()), child: Text(t('Đánh giá', 'Review')))])),
            Box(child: Column(children: [Line(t('Lễ tân', 'Front desk'), '${p['phone']}'), Line('Email', '${p['email']}')])),
          ]);
        },
      );
}

/// Khai báo giấy tờ của khách ở chung phòng.
class PartyPage extends StatefulWidget {
  const PartyPage(this.stay, {super.key});
  final dynamic stay;
  @override
  State<PartyPage> createState() => _PartyPageState();
}

class _PartyPageState extends State<PartyPage> {
  late final int size = ((widget.stay['adults'] as num) + (widget.stay['children'] as num)).toInt();
  late final people = [for (var i = 0; i < size; i++) _Person(i < (widget.stay['guests'] as List).length ? widget.stay['guests'][i]['guest'] : null)];

  Future<void> save() async {
    final list = [for (final p in people) if (p.name.text.trim().isNotEmpty) p.body];
    if (list.isEmpty || people.first.name.text.trim().isEmpty) return toast(context, t('Nhập họ tên người đặt phòng.', 'Enter the name of the main guest.'));
    if (await attempt(context, () => ApiScope.read(context).post('/guest/party', {'stayId': widget.stay['id'], 'guests': list}), t('Đã gửi khai báo.', 'Registration sent.')) && mounted) Navigator.pop(context, true);
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text(t('Khai báo khách ở', 'Register guests'))),
        body: Rows(children: [
          Text(t('Nhập đúng như trên giấy tờ. Khách sạn dùng để khai báo lưu trú theo quy định, và vẫn cần xem giấy tờ gốc khi nhận phòng.', 'Enter details as shown on your ID. The hotel needs them for the required residence registration and will still check the original at arrival.')),
          for (var i = 0; i < size; i++) ...[
            Heading(i == 0 ? t('Khách chính', 'Main guest') : t('Khách ${i + 1}', 'Guest ${i + 1}')),
            TextField(controller: people[i].name, textCapitalization: TextCapitalization.words, decoration: InputDecoration(labelText: t('Họ tên', 'Full name'))),
            const SizedBox(height: 10),
            Row(children: [
              Expanded(child: DropdownMenu<String>(initialSelection: people[i].type, expandedInsets: EdgeInsets.zero, label: Text(t('Giấy tờ', 'ID type')), dropdownMenuEntries: [const DropdownMenuEntry(value: 'CCCD', label: 'CCCD'), DropdownMenuEntry(value: 'Hộ chiếu', label: t('Hộ chiếu', 'Passport'))], onSelected: (v) => people[i].type = v ?? 'CCCD')),
              const SizedBox(width: 10),
              Expanded(child: TextField(controller: people[i].number, textCapitalization: TextCapitalization.characters, autocorrect: false, decoration: InputDecoration(labelText: t('Số giấy tờ', 'ID number'), hintText: people[i].masked))),
            ]),
            const SizedBox(height: 10),
            Row(children: [
              Expanded(child: OutlinedButton(onPressed: () async { final d = await showDatePicker(context: context, initialDate: people[i].birth ?? DateTime(1990), firstDate: DateTime(1910), lastDate: DateTime.now()); if (d != null) setState(() => people[i].birth = d); }, child: Text(people[i].birth == null ? t('Ngày sinh', 'Date of birth') : date(people[i].birth)))),
              const SizedBox(width: 10),
              Expanded(child: TextField(controller: people[i].nation, textCapitalization: TextCapitalization.words, decoration: InputDecoration(labelText: t('Quốc tịch', 'Nationality')))),
            ]),
          ],
          const SizedBox(height: 18),
          BusyButton(t('Gửi khai báo', 'Send registration'), save),
        ]),
      );
}

class _Person {
  _Person(dynamic g)
      : id = g?['id'],
        name = TextEditingController(text: '${g?['fullName'] ?? ''}'),
        nation = TextEditingController(text: '${g?['nationality'] ?? (lang == 'en' ? '' : 'Việt Nam')}'),
        type = g?['idType'] == 'Hộ chiếu' || g == null && lang == 'en' ? 'Hộ chiếu' : 'CCCD',
        masked = '${g?['idNumber'] ?? ''}',
        birth = g?['birthDate'] == null ? null : DateTime.parse(g['birthDate']);
  final int? id;
  final TextEditingController name, nation;
  final number = TextEditingController();
  final String masked;
  String type;
  DateTime? birth;

  /// Số giấy tờ cũ chỉ hiện ba số cuối; để trống là giữ nguyên.
  Map<String, dynamic> get body => {'id': id, 'fullName': name.text.trim(), 'phone': null, 'nationality': nation.text.trim(), 'idType': type, 'idNumber': number.text.trim().isEmpty ? null : number.text.trim(), 'birthDate': birth == null ? null : isoDate(birth!)};
}

class GuestRequests extends StatefulWidget {
  const GuestRequests({super.key});
  @override
  State<GuestRequests> createState() => _GuestRequestsState();
}

class _GuestRequestsState extends State<GuestRequests> {
  List<dynamic> list = [];
  @override
  void initState() {
    super.initState();
    load();
  }

  Future<void> load() => attempt(context, () async {
        final r = await ApiScope.read(context).get('/guest/requests');
        if (mounted) setState(() => list = r);
      });

  Future<void> send(String kind) async {
    final text = await ask(context, requestKind(kind), t('Ghi thêm nếu cần, ví dụ giờ giấc, số lượng', 'Add details if needed, such as time or quantity'), t('Gửi', 'Send'));
    if (text == null || !mounted) return;
    if (await attempt(context, () => ApiScope.read(context).post('/guest/requests', {'kind': kind, 'text': text}), t('Đã gửi tới khách sạn.', 'Sent to the hotel.'))) await load();
  }

  @override
  Widget build(BuildContext context) => Box(
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text(t('Bạn cần gì?', 'What do you need?'), style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w700)),
          const SizedBox(height: 8),
          Wrap(spacing: 8, runSpacing: 4, children: [for (final k in requestKinds.keys) ActionChip(label: Text(requestKind(k)), onPressed: () => send(k))]),
          for (final x in list.take(5))
            Padding(padding: const EdgeInsets.only(top: 10), child: Row(children: [Expanded(child: Text('${requestKind(x['kind'])}${'${x['text']}'.isEmpty ? '' : ': ${x['text']}'}')), const SizedBox(width: 8), Tag(requestNames[x['status']] ?? '', x['status'] == 'Done' ? 'Passed' : x['status'])])),
        ]),
      );
}

class FeedbackPage extends StatefulWidget {
  const FeedbackPage({super.key});
  @override
  State<FeedbackPage> createState() => _FeedbackPageState();
}

class _FeedbackPageState extends State<FeedbackPage> {
  final score = {'room': 5, 'service': 5, 'food': 5}, comment = TextEditingController();
  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text(t('Đánh giá', 'Review'))),
        body: Rows(children: [
          for (final (k, name) in [('room', t('Phòng', 'Room')), ('service', t('Phục vụ', 'Service')), ('food', t('Ăn uống', 'Food'))])
            Box(child: Row(children: [Expanded(child: Text(name, style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w600))), for (var i = 1; i <= 5; i++) IconButton(visualDensity: VisualDensity.compact, tooltip: '$i/5', onPressed: () => setState(() => score[k] = i), icon: Icon(i <= score[k]! ? Icons.star : Icons.star_border, color: mango, size: 30))])),
          TextField(controller: comment, minLines: 3, maxLines: 6, decoration: InputDecoration(labelText: t('Điều bạn thích hoặc muốn thay đổi', 'What you liked or would change'))),
          const SizedBox(height: 14),
          BusyButton(t('Gửi đánh giá', 'Send review'), () async {
            if (await attempt(context, () => ApiScope.read(context).post('/guest/feedback', {...score, 'comment': comment.text}), t('Cảm ơn bạn đã đánh giá.', 'Thank you for your review.')) && context.mounted) Navigator.pop(context);
          }),
        ]),
      );
}

// ---------- Gọi món ----------
class GuestDining extends StatelessWidget {
  const GuestDining({super.key});
  @override
  Widget build(BuildContext context) => Loader(
        path: '/guest/outlets',
        builder: (context, outlets, _) => Loader(
          path: '/guest/orders',
          every: const Duration(seconds: 20),
          builder: (context, orders, reload) {
            final open = [...(orders as List).where((o) => o['status'] == 'Open')];
            return Rows(children: [
              if (open.isNotEmpty) Heading(t('Món đang chờ', 'On the way')),
              for (final o in open) Box(child: Column(children: [for (final l in o['lines']) Padding(padding: const EdgeInsets.symmetric(vertical: 4), child: Row(children: [Expanded(child: Text('${q(l['qty'])} × ${l['name']}')), Tag(dishNames[l['status']] ?? '', l['status'])]))])),
              Heading(t('Nhà hàng', 'Restaurants')),
              for (final o in outlets as List)
                Box(
                  child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                    Text(pick(o, 'name'), style: const TextStyle(fontFamily: titleFont, fontSize: 21, fontWeight: FontWeight.w700, color: ink)),
                    Text(pick(o, 'intro')),
                    Text(t('Mở cửa ${'${o['open']}'.substring(0, 5)} đến ${'${o['close']}'.substring(0, 5)}', 'Open ${'${o['open']}'.substring(0, 5)} to ${'${o['close']}'.substring(0, 5)}'), style: const TextStyle(color: slate)),
                    const SizedBox(height: 10),
                    Row(children: [
                      Expanded(child: BusyButton(t('Gọi về phòng', 'Order to room'), () async { if (await go<bool>(context, GuestMenu(o)) == true) await reload(); })),
                      if (o['takesBookings'] == true) ...[const SizedBox(width: 10), Expanded(child: BusyButton(t('Đặt bàn', 'Book a table'), () async => go(context, TablePage(o)), quiet: true))],
                    ]),
                  ]),
                ),
            ]);
          },
        ),
      );
}

class GuestMenu extends StatefulWidget {
  const GuestMenu(this.outlet, {super.key});
  final dynamic outlet;
  @override
  State<GuestMenu> createState() => _GuestMenuState();
}

class _GuestMenuState extends State<GuestMenu> {
  final basket = <int, int>{}, note = TextEditingController();
  num total = 0;

  void set(List<dynamic> menu, int id, int n) => setState(() {
        basket[id] = n;
        total = menu.fold<num>(0, (a, m) => a + (basket[m['id']] ?? 0) * (m['price'] as num));
      });

  Future<void> send() async {
    final dishes = [for (final e in basket.entries) if (e.value > 0) {'menuItemId': e.key, 'qty': e.value}];
    if (!await confirm(context, t('Gọi món ${dong(total)}?', 'Order for ${dong(total)}?'), t('Tiền món ghi vào hóa đơn phòng.', 'The total is added to your room bill.'), t('Gọi món', 'Order')) || !mounted) return;
    if (await attempt(context, () => ApiScope.read(context).post('/guest/orders', {'outletId': widget.outlet['id'], 'dishes': dishes, 'note': note.text}), t('Bếp đã nhận món.', 'The kitchen has your order.')) && mounted) Navigator.pop(context, true);
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text(pick(widget.outlet, 'name'))),
        body: Loader(
          path: '/guest/menu?outletId=${widget.outlet['id']}',
          builder: (context, data, _) {
            final menu = data as List;
            final groups = <String>{for (final m in menu) pick(m, 'category')};
            return Rows(empty: t('Chưa có món', 'No dishes yet'), children: [
              for (final g in groups) ...[
                Heading(g),
                for (final m in menu.where((m) => pick(m, 'category') == g))
                  Box(
                    child: Row(children: [
                      Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text(pick(m, 'name'), style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w600)), if (pick(m, 'description').isNotEmpty) Text(pick(m, 'description'), style: const TextStyle(color: slate, fontSize: 14)), Text(dong(m['price']), style: const TextStyle(fontWeight: FontWeight.w600))])),
                      Stepper2(basket[m['id']] ?? 0, (n) => set(menu, m['id'], n), max: 20),
                    ]),
                  ),
              ],
              const SizedBox(height: 8),
              TextField(controller: note, decoration: InputDecoration(labelText: t('Dặn bếp, dị ứng nếu có', 'Notes for the kitchen, any allergies'))),
            ]);
          },
        ),
        bottomNavigationBar: total == 0 ? null : SafeArea(child: Padding(padding: const EdgeInsets.all(12), child: BusyButton(t('Gọi món, ${dong(total)}', 'Order, ${dong(total)}'), send))),
      );
}

class TablePage extends StatefulWidget {
  const TablePage(this.outlet, {super.key});
  final dynamic outlet;
  @override
  State<TablePage> createState() => _TablePageState();
}

class _TablePageState extends State<TablePage> {
  DateTime day = DateTime.now().add(const Duration(days: 1));
  TimeOfDay time = const TimeOfDay(hour: 19, minute: 0);
  int covers = 2;
  final note = TextEditingController();

  Future<void> save() async {
    final g = ApiScope.read(context).stay!['r']['guest'];
    String two(int n) => n.toString().padLeft(2, '0');
    if (await attempt(context, () => ApiScope.read(context).post('/guest/tables', {'outletId': widget.outlet['id'], 'at': '${isoDate(day)}T${two(time.hour)}:${two(time.minute)}:00+07:00', 'name': g['fullName'], 'phone': g['phone'], 'covers': covers, 'note': note.text}), t('Đã đặt bàn.', 'Your table is booked.')) && mounted) Navigator.pop(context);
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text(t('Đặt bàn', 'Book a table'))),
        body: Rows(children: [
          Text(pick(widget.outlet, 'name'), style: const TextStyle(fontFamily: titleFont, fontSize: 22, fontWeight: FontWeight.w700)),
          const SizedBox(height: 12),
          Row(children: [
            Expanded(child: OutlinedButton(onPressed: () async { final d = await showDatePicker(context: context, initialDate: day, firstDate: DateTime.now(), lastDate: DateTime.now().add(const Duration(days: 60))); if (d != null) setState(() => day = d); }, child: Text(date(day)))),
            const SizedBox(width: 10),
            Expanded(child: OutlinedButton(onPressed: () async { final v = await showTimePicker(context: context, initialTime: time); if (v != null) setState(() => time = v); }, child: Text(time.format(context)))),
          ]),
          const SizedBox(height: 12),
          Row(children: [Expanded(child: Text(t('Số khách', 'Guests'), style: const TextStyle(fontSize: 16))), Stepper2(covers, (v) => setState(() => covers = v), min: 1, max: 30)]),
          const SizedBox(height: 12),
          TextField(controller: note, decoration: InputDecoration(labelText: t('Ghi chú', 'Notes'))),
          const SizedBox(height: 16),
          BusyButton(t('Đặt bàn', 'Book a table'), save),
        ]),
      );
}

// ---------- Dịch vụ ----------
class GuestServices extends StatelessWidget {
  const GuestServices({super.key});
  @override
  Widget build(BuildContext context) => Loader(
        path: '/guest/services',
        builder: (context, services, _) => Loader(
          path: '/guest/bookings',
          builder: (context, mine, reload) => Rows(children: [
            if ((mine as List).isNotEmpty) Heading(t('Lịch của bạn', 'Your bookings')),
            for (final b in mine)
              Box(
                child: Row(children: [
                  Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text(pick(b, 'service'), style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w600)), Text('${hm(b['start'])} ${date(b['start'])}, ${dong(b['amount'])}', style: const TextStyle(color: slate)), const SizedBox(height: 4), Tag(bookingNames[b['status']] ?? '', b['status'] == 'Done' ? 'Passed' : b['status'])])),
                  if (b['status'] == 'Booked' && DateTime.parse(b['start']).isAfter(DateTime.now().add(const Duration(hours: 2))))
                    TextButton(onPressed: () async {
                      if (await confirm(context, t('Hủy lịch này?', 'Cancel this booking?'), pick(b, 'service'), t('Hủy lịch', 'Cancel booking')) && context.mounted && await attempt(context, () => ApiScope.read(context).post('/guest/bookings/${b['id']}/cancel'), t('Đã hủy.', 'Cancelled.'))) await reload();
                    }, child: Text(t('Hủy lịch', 'Cancel'), style: const TextStyle(color: rose))),
                ]),
              ),
            Heading(t('Spa, hồ bơi, tour', 'Spa, pool, tours')),
            for (final s in services as List)
              Box(
                child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                  Text(pick(s, 'name'), style: const TextStyle(fontFamily: titleFont, fontSize: 20, fontWeight: FontWeight.w700, color: ink)),
                  Text(pick(s, 'description')),
                  Text('${dong(s['price'])}, ${(s['minutes'] as num) < 120 ? t('${s['minutes']} phút', '${s['minutes']} min') : t('${q((s['minutes'] as num) / 60)} giờ', '${q((s['minutes'] as num) / 60)} hours')}', style: const TextStyle(fontWeight: FontWeight.w600)),
                  const SizedBox(height: 10),
                  BusyButton(t('Đặt giờ', 'Choose a time'), () async { if (await go<bool>(context, SlotPage(s)) == true) await reload(); }, quiet: true),
                ]),
              ),
          ]),
        ),
      );
}

class SlotPage extends StatefulWidget {
  const SlotPage(this.service, {super.key});
  final dynamic service;
  @override
  State<SlotPage> createState() => _SlotPageState();
}

class _SlotPageState extends State<SlotPage> {
  DateTime day = DateTime.now();
  int adults = 1, children = 0;
  String? start;

  num get total => adults * (widget.service['price'] as num) + children * (widget.service['childPrice'] as num);

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text(pick(widget.service, 'name'))),
        body: Loader(
          path: '/guest/services/${widget.service['id']}/slots?date=${isoDate(day)}',
          builder: (context, data, _) {
            final slots = data as List;
            return Rows(children: [
              SizedBox(
                height: 64,
                child: ListView(scrollDirection: Axis.horizontal, children: [
                  for (var i = 0; i < 14; i++)
                    () {
                      final d = DateTime.now().add(Duration(days: i)), on = isoDate(d) == isoDate(day);
                      return Padding(padding: const EdgeInsets.only(right: 8), child: ChoiceChip(selected: on, showCheckmark: false, label: Text(i == 0 ? t('Hôm nay', 'Today') : dm(d)), onSelected: (_) => setState(() { day = d; start = null; })));
                    }(),
                ]),
              ),
              Row(children: [Expanded(child: Text(t('Người lớn', 'Adults'), style: const TextStyle(fontSize: 16))), Stepper2(adults, (v) => setState(() => adults = v), min: 1, max: 20)]),
              Row(children: [Expanded(child: Text(t('Trẻ em', 'Children'), style: const TextStyle(fontSize: 16))), Stepper2(children, (v) => setState(() => children = v), max: 20)]),
              const SizedBox(height: 14),
              if (slots.isEmpty) Text(t('Ngày này không còn giờ trống. Chọn ngày khác.', 'No times left on this day. Choose another day.')),
              Wrap(spacing: 8, runSpacing: 4, children: [for (final s in slots) ChoiceChip(selected: start == s['start'], showCheckmark: false, label: Text(hm(s['start'])), onSelected: (s['left'] as num) >= adults + children ? (_) => setState(() => start = s['start']) : null)]),
              const SizedBox(height: 18),
              BusyButton(t('Đặt, ${dong(total)}', 'Book, ${dong(total)}'), start == null ? null : () async {
                if (await attempt(context, () => ApiScope.read(context).post('/guest/bookings', {'serviceId': widget.service['id'], 'start': start, 'adults': adults, 'children': children}), t('Đã đặt. Tiền ghi vào hóa đơn sau khi dùng.', 'Booked. The charge is added after your visit.')) && context.mounted) Navigator.pop(context, true);
              }),
            ]);
          },
        ),
      );
}

// ---------- Hóa đơn ----------
class GuestBill extends StatelessWidget {
  const GuestBill({super.key});
  @override
  Widget build(BuildContext context) => Loader(
        path: '/guest/me',
        builder: (context, x, _) {
          final r = x['r'];
          final due = (r['charged'] as num) + (r['unposted'] as num) - (r['paid'] as num);
          return Rows(children: [
            Pairs([Figure(dong(r['paid']), t('đã trả', 'paid')), Figure(dong(due > 0 ? due : 0), t('còn phải trả khi rời đi', 'due at check-out'))]),
            for (final f in r['folios'])
              Box(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text(t('Hóa đơn ${f['code']}', 'Bill ${f['code']}'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
                  if ((f['lines'] as List).isEmpty && (f['payments'] as List).isEmpty) Text(t('Chưa có chi phí nào.', 'No charges yet.'), style: const TextStyle(color: slate)),
                  for (final l in f['lines']) if (l['voidedAt'] == null) Line('${l['text']}', money(l['amount']), note: dm(l['date'])),
                  for (final p in f['payments']) if (p['voidedAt'] == null) Line(p['kind'] == 'Refund' ? t('Hoàn tiền', 'Refund') : p['kind'] == 'Deposit' ? t('Tiền cọc', 'Deposit') : t('Thanh toán', 'Payment'), money(-(p['amount'] as num)), note: dm(p['date']), color: sea),
                  const Divider(),
                  Line(t('Chi phí đã ghi', 'Charges so far'), dong(f['charged']), bold: true),
                ]),
              ),
            if ((r['unposted'] as num) > 0) Text(t('Tiền phòng các đêm chưa ở: ${dong(r['unposted'])}.', 'Room charges for nights to come: ${dong(r['unposted'])}.')),
            const SizedBox(height: 6),
            Text(t('Giá đã gồm phí phục vụ và thuế. Thanh toán tại quầy lễ tân khi trả phòng.', 'Prices include service charge and tax. Please pay at the front desk when you check out.'), style: const TextStyle(color: slate)),
          ]);
        },
      );
}
