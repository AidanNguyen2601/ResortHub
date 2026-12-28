import 'package:flutter/material.dart';

import '../ui.dart';

/// Việc dọn phòng: việc gấp và phòng có khách sắp đến lên trước.
class TasksPage extends StatefulWidget {
  const TasksPage({super.key});
  @override
  State<TasksPage> createState() => _TasksPageState();
}

class _TasksPageState extends State<TasksPage> {
  late bool mine = ApiScope.read(context).role == 'Housekeeper';

  @override
  Widget build(BuildContext context) {
    final api = ApiScope.of(context);
    final lead = api.can(['Manager', 'HkLead', 'FrontDesk']);
    return Loader(
      path: '/hk/tasks?mine=$mine',
      every: const Duration(seconds: 30),
      builder: (context, data, reload) {
        final list = [...(data as List).where((x) => x['status'] != 'Passed')];
        int rank(dynamic x) => (x['status'] == 'Doing' ? 0 : x['status'] == 'Done' ? 6 : 3) + (x['urgent'] == true ? 0 : x['arrival'] == true ? 1 : 2);
        list.sort((a, b) => rank(a).compareTo(rank(b)));
        Future<void> step(dynamic x, String k, String ok) async {
          if (await attempt(context, () => api.post('/hk/tasks/${x['id']}/$k'), ok)) await reload();
        }

        return Rows(empty: 'Không còn việc dọn phòng', children: [
          if (list.isNotEmpty || !mine)
            Padding(
              padding: const EdgeInsets.only(bottom: 10),
              child: SegmentedButton<bool>(showSelectedIcon: false, segments: const [ButtonSegment(value: true, label: Text('Của tôi, chưa giao')), ButtonSegment(value: false, label: Text('Tất cả'))], selected: {mine}, onSelectionChanged: (v) => setState(() => mine = v.first)),
            ),
          for (final x in list)
            Box(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text('${x['room']}', style: const TextStyle(fontFamily: titleFont, fontSize: 30, fontWeight: FontWeight.w700, color: ink)), Text('${hkKinds[x['kind']]}, ${x['type']}')])),
                  Tag(taskNames[x['status']] ?? '', x['status']),
                ]),
                const SizedBox(height: 6),
                Wrap(spacing: 6, runSpacing: 6, children: [if (x['urgent'] == true) const Tag('Gấp', 'High'), if (x['arrival'] == true) const Tag('Có khách đến hôm nay', 'Open')]),
                if ('${x['note']}'.isNotEmpty) Padding(padding: const EdgeInsets.only(top: 6), child: Text('${x['note']}')),
                Padding(padding: const EdgeInsets.symmetric(vertical: 6), child: Text('${x['user'] ?? 'Chưa giao cho ai'}${x['status'] == 'Doing' ? ', bắt đầu ${ago(x['startedAt'])} trước' : ''}', style: const TextStyle(color: slate))),
                if (x['status'] == 'Open') SizedBox(width: double.infinity, child: BusyButton('Bắt đầu dọn', () => step(x, 'start', 'Đã bắt đầu phòng ${x['room']}.'))),
                if (x['status'] == 'Doing')
                  Row(children: [
                    Expanded(child: BusyButton('Minibar', () async => go(context, MinibarPage(x['roomId'], '${x['room']}')), quiet: true)),
                    const SizedBox(width: 10),
                    Expanded(child: BusyButton('Dọn xong', () => step(x, 'done', 'Phòng ${x['room']} chờ kiểm.'))),
                  ]),
                if (x['status'] == 'Done' && lead)
                  Row(children: [
                    Expanded(child: BusyButton('Dọn lại', () => step(x, 'redo', 'Đã trả lại để dọn thêm.'), quiet: true)),
                    const SizedBox(width: 10),
                    Expanded(child: BusyButton('Đạt', () => step(x, 'pass', 'Phòng ${x['room']} đạt.'))),
                  ]),
              ]),
            ),
        ]);
      },
    );
  }
}

class MinibarPage extends StatefulWidget {
  const MinibarPage(this.roomId, this.room, {super.key});
  final int roomId;
  final String room;
  @override
  State<MinibarPage> createState() => _MinibarPageState();
}

class _MinibarPageState extends State<MinibarPage> {
  final used = <int, int>{};

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text('Minibar phòng ${widget.room}')),
        body: Loader(
          path: '/hk/minibar',
          builder: (context, data, _) {
            final list = data as List;
            final sum = list.fold<num>(0, (a, x) => a + (used[x['id']] ?? 0) * (x['price'] as num));
            return Rows(empty: 'Chưa có mặt hàng minibar', children: [
              const Padding(padding: EdgeInsets.only(bottom: 10), child: Text('Ghi số khách đã dùng.')),
              for (final x in list)
                Box(child: Row(children: [Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text('${x['name']}', style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w600)), Text(dong(x['price']), style: const TextStyle(color: slate))])), Stepper2(used[x['id']] ?? 0, (v) => setState(() => used[x['id']] = v))])),
              const SizedBox(height: 8),
              BusyButton(sum > 0 ? 'Ghi vào hóa đơn, ${dong(sum)}' : 'Ghi vào hóa đơn', sum == 0 ? null : () async {
                final body = [for (final e in used.entries) if (e.value > 0) {'itemId': e.key, 'qty': e.value}];
                if (await attempt(context, () => ApiScope.read(context).post('/hk/minibar/${widget.roomId}', body), 'Đã ghi vào hóa đơn phòng ${widget.room}.') && context.mounted) Navigator.pop(context);
              }),
            ]);
          },
        ),
      );
}

/// Tình trạng mọi phòng, chạm để ghi minibar, báo hỏng hoặc đổi trạng thái.
class RoomsPage extends StatelessWidget {
  const RoomsPage({super.key});

  Future<void> menu(BuildContext context, dynamic r, Future<void> Function() reload) async {
    final api = ApiScope.read(context);
    final lead = api.can(['Manager', 'FrontDesk', 'HkLead']);
    final chosen = await showModalBottomSheet<String>(
      context: context,
      showDragHandle: true,
      builder: (c) => SafeArea(
        child: Column(mainAxisSize: MainAxisSize.min, children: [
          ListTile(title: Text('Phòng ${r['number']}, ${r['type']}', style: const TextStyle(fontFamily: titleFont, fontSize: 20, fontWeight: FontWeight.w700)), subtitle: Text(r['stay'] == null ? 'Đang trống' : '${r['stay']['guest']}, đi ngày ${dm(r['stay']['departure'])}')),
          if (r['stay'] != null) ListTile(leading: const Icon(Icons.local_bar_outlined), title: const Text('Ghi minibar'), onTap: () => Navigator.pop(c, 'bar')),
          ListTile(leading: const Icon(Icons.build_outlined), title: const Text('Báo hỏng'), onTap: () => Navigator.pop(c, 'fix')),
          if (lead && ['Clean', 'Inspected'].contains(r['hk'])) ListTile(leading: const Icon(Icons.cleaning_services_outlined), title: const Text('Đổi thành bẩn'), onTap: () => Navigator.pop(c, 'Dirty')),
          if (lead && ['Dirty', 'Cleaning'].contains(r['hk'])) ListTile(leading: const Icon(Icons.check), title: const Text('Đổi thành sạch'), onTap: () => Navigator.pop(c, 'Clean')),
        ]),
      ),
    );
    if (chosen == null || !context.mounted) return;
    if (chosen == 'bar') {
      await go(context, MinibarPage(r['id'], '${r['number']}'));
    } else if (chosen == 'fix') {
      await go(context, ReportPage(room: r));
    } else if (await attempt(context, () => api.post('/rooms/${r['id']}/status?status=$chosen'), 'Đã đổi trạng thái phòng ${r['number']}.')) {
      await reload();
    }
  }

  @override
  Widget build(BuildContext context) => Loader(
        path: '/rooms',
        every: const Duration(seconds: 30),
        builder: (context, data, reload) {
          final list = [...(data as List).where((r) => r['isActive'] == true)];
          final zones = <String>{for (final r in list) '${r['zone']}'};
          int n(String s) => list.where((r) => r['hk'] == s).length;
          return Rows(children: [
            Wrap(spacing: 8, runSpacing: 8, children: [for (final e in hkNames.entries) Tag('${e.value}: ${n(e.key)}', e.key)]),
            for (final z in zones) ...[
              Heading(z.isEmpty ? 'Phòng' : z),
              GridView(
                gridDelegate: const SliverGridDelegateWithMaxCrossAxisExtent(maxCrossAxisExtent: 130, mainAxisExtent: 96, mainAxisSpacing: 8, crossAxisSpacing: 8),
                shrinkWrap: true,
                physics: const NeverScrollableScrollPhysics(),
                children: [
                  for (final r in list.where((r) => '${r['zone']}' == z))
                    Material(
                      color: r['hk'] == 'Inspected' ? Colors.white : tint(r['hk']).$1,
                      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(6), side: const BorderSide(color: Color(0xFFD3DEE2))),
                      child: InkWell(
                        onTap: () => menu(context, r, reload),
                        child: Padding(
                          padding: const EdgeInsets.all(9),
                          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                            Text('${r['number']}', style: const TextStyle(fontFamily: titleFont, fontSize: 20, fontWeight: FontWeight.w700, color: ink)),
                            Text(r['block'] != null ? 'Khóa' : hkNames[r['hk']] ?? '', style: const TextStyle(fontSize: 13), maxLines: 1),
                            Text(r['stay'] != null ? '${r['stay']['guest']}' : r['next'] != null ? 'Chờ ${r['next']['guest']}' : 'Trống', style: const TextStyle(fontSize: 13, color: Color(0xFF42535E)), maxLines: 1, overflow: TextOverflow.ellipsis),
                          ]),
                        ),
                      ),
                    ),
                ],
              ),
            ],
          ]);
        },
      );
}

class TicketsPage extends StatelessWidget {
  const TicketsPage({super.key, this.all = false});
  final bool all;

  @override
  Widget build(BuildContext context) {
    final api = ApiScope.of(context);
    final fix = api.can(['Manager', 'Technician']);
    return Loader(
      path: '/tickets?open=${!all}&size=100',
      every: const Duration(seconds: 60),
      builder: (context, data, reload) => Rows(empty: 'Không có phiếu nào', children: [
        BusyButton('Báo hỏng', () async {
          if (await go<bool>(context, const ReportPage()) == true) await reload();
        }, quiet: fix),
        const SizedBox(height: 12),
        if ((data['items'] as List).isEmpty) const Padding(padding: EdgeInsets.all(28), child: Text('Không có phiếu nào đang chờ', textAlign: TextAlign.center, style: TextStyle(color: slate, fontSize: 16))),
        for (final x in data['items'])
          Box(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Row(children: [Expanded(child: Text(x['room'] != null ? 'Phòng ${x['room']}' : '${x['place']}', style: const TextStyle(fontFamily: titleFont, fontSize: 20, fontWeight: FontWeight.w700, color: ink))), if (x['priority'] == 'High') const Tag('Gấp', 'High'), const SizedBox(width: 6), Tag(ticketNames[x['status']] ?? '', x['status'] == 'Done' ? 'Passed' : x['status'])]),
              const SizedBox(height: 4),
              Text('${x['title']}', style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w600)),
              if ('${x['text']}'.isNotEmpty) Text('${x['text']}'),
              if ('${x['result']}'.isNotEmpty) Text('Kết quả: ${x['result']}'),
              Padding(padding: const EdgeInsets.symmetric(vertical: 6), child: Text('${x['code']}, ${x['reporter'] ?? ''}, ${ago(x['at'])} trước${x['user'] != null ? '. Người sửa: ${x['user']}' : ''}', style: const TextStyle(color: slate, fontSize: 13.5))),
              Attachments('ticket:${x['id']}', key: ValueKey(x['id']), canAdd: ['Open', 'Doing'].contains(x['status'])),
              if (fix && x['status'] == 'Open') ...[const SizedBox(height: 8), SizedBox(width: double.infinity, child: BusyButton('Nhận sửa', () async { if (await attempt(context, () => api.post('/tickets/${x['id']}/status', {'status': 'Doing'}), 'Đã nhận việc.')) await reload(); }))],
              if (fix && x['status'] == 'Doing') ...[const SizedBox(height: 8), SizedBox(width: double.infinity, child: BusyButton('Sửa xong', () async { if (await go<bool>(context, FixedPage(x)) == true) await reload(); }))],
            ]),
          ),
      ]),
    );
  }
}

class FixedPage extends StatefulWidget {
  const FixedPage(this.ticket, {super.key});
  final dynamic ticket;
  @override
  State<FixedPage> createState() => _FixedPageState();
}

class _FixedPageState extends State<FixedPage> {
  final result = TextEditingController(), cost = TextEditingController();
  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text('Sửa xong ${widget.ticket['code']}')),
        body: Rows(children: [
          Text('${widget.ticket['title']}', style: const TextStyle(fontSize: 17, fontWeight: FontWeight.w600)),
          const SizedBox(height: 14),
          TextField(controller: result, maxLines: 4, minLines: 2, decoration: const InputDecoration(labelText: 'Đã làm gì')),
          const SizedBox(height: 12),
          TextField(controller: cost, keyboardType: TextInputType.number, decoration: const InputDecoration(labelText: 'Chi phí, nếu có', suffixText: 'đ')),
          const SizedBox(height: 16),
          BusyButton('Đóng phiếu', () async {
            if (await attempt(context, () => ApiScope.read(context).post('/tickets/${widget.ticket['id']}/status', {'status': 'Done', 'result': result.text, 'cost': parseMoney(cost.text)}), 'Đã đóng phiếu.') && context.mounted) Navigator.pop(context, true);
          }),
        ]),
      );
}

class ReportPage extends StatefulWidget {
  const ReportPage({super.key, this.room});
  final dynamic room;
  @override
  State<ReportPage> createState() => _ReportPageState();
}

class _ReportPageState extends State<ReportPage> {
  final title = TextEditingController(), place = TextEditingController(), text = TextEditingController();
  late int? roomId = widget.room?['id'];
  bool urgent = false;
  dynamic saved;

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('Báo hỏng')),
        body: Loader(
          path: '/rooms',
          builder: (context, data, _) => saved != null
              ? Rows(children: [
                  Heading('Đã báo kỹ thuật, phiếu ${saved['code']}'),
                  const Text('Chụp ảnh chỗ hỏng để người sửa mang đúng đồ.'),
                  const SizedBox(height: 12),
                  Attachments('ticket:${saved['id']}'),
                  const SizedBox(height: 20),
                  BusyButton('Xong', () async => Navigator.pop(context, true)),
                ])
              : Rows(children: [
                  TextField(controller: title, decoration: const InputDecoration(labelText: 'Hỏng gì')),
                  const SizedBox(height: 12),
                  DropdownMenu<int>(initialSelection: roomId, expandedInsets: EdgeInsets.zero, label: const Text('Phòng'), requestFocusOnTap: true, enableFilter: true, dropdownMenuEntries: [for (final r in data as List) DropdownMenuEntry(value: r['id'] as int, label: '${r['number']}')], onSelected: (v) => roomId = v),
                  const SizedBox(height: 12),
                  TextField(controller: place, decoration: const InputDecoration(labelText: 'Khu vực, vị trí')),
                  const SizedBox(height: 12),
                  TextField(controller: text, minLines: 2, maxLines: 4, decoration: const InputDecoration(labelText: 'Mô tả thêm')),
                  SwitchListTile(contentPadding: EdgeInsets.zero, title: const Text('Cần sửa gấp'), value: urgent, onChanged: (v) => setState(() => urgent = v)),
                  BusyButton('Gửi kỹ thuật', () async {
                    await attempt(context, () async {
                      final r = await ApiScope.read(context).post('/tickets', {'title': title.text, 'roomId': roomId, 'place': place.text, 'text': text.text, 'priority': urgent ? 'High' : 'Normal'});
                      if (mounted) setState(() => saved = r);
                    });
                  }),
                ]),
        ),
      );
}

class LostPage extends StatelessWidget {
  const LostPage({super.key});
  @override
  Widget build(BuildContext context) => Loader(
        path: '/lost?size=100',
        builder: (context, data, reload) => Rows(children: [
          BusyButton('Ghi đồ nhặt được', () async {
            if (await go<bool>(context, const FoundPage()) == true) await reload();
          }),
          const SizedBox(height: 12),
          for (final x in data['items'])
            Box(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Row(children: [Expanded(child: Text('${x['name']}', style: const TextStyle(fontSize: 17, fontWeight: FontWeight.w700))), Tag(x['returnedAt'] == null ? 'Đang giữ' : 'Đã trả', x['returnedAt'] == null ? 'Open' : 'Passed')]),
                Text('Nhặt ở ${x['place']}, ${hm(x['foundAt'])} ${dm(x['foundAt'])}'),
                Text(x['returnedAt'] == null ? 'Để tại ${'${x['storage']}'.isEmpty ? 'chưa ghi' : x['storage']}' : 'Trả cho ${x['returnedTo']}', style: const TextStyle(color: slate)),
                const SizedBox(height: 6),
                Attachments('lost:${x['id']}', key: ValueKey(x['id']), canAdd: x['returnedAt'] == null),
              ]),
            ),
        ]),
      );
}

class FoundPage extends StatefulWidget {
  const FoundPage({super.key});
  @override
  State<FoundPage> createState() => _FoundPageState();
}

class _FoundPageState extends State<FoundPage> {
  final name = TextEditingController(), place = TextEditingController(), storage = TextEditingController();
  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('Đồ nhặt được')),
        body: Rows(children: [
          for (final (label, c) in [('Đồ vật', name), ('Nơi nhặt được', place), ('Đang giữ ở', storage)]) Padding(padding: const EdgeInsets.only(bottom: 12), child: TextField(controller: c, decoration: InputDecoration(labelText: label))),
          BusyButton('Lưu', () async {
            if (await attempt(context, () => ApiScope.read(context).post('/lost', {'name': name.text, 'place': place.text, 'storage': storage.text}), 'Đã ghi. Mở mục Thất lạc để chụp ảnh.') && context.mounted) Navigator.pop(context, true);
          }),
        ]),
      );
}

/// Yêu cầu khách gửi từ app hoặc lễ tân ghi hộ.
class RequestsPage extends StatelessWidget {
  const RequestsPage({super.key});
  @override
  Widget build(BuildContext context) => Loader(
        path: '/requests?open=true',
        every: const Duration(seconds: 20),
        builder: (context, data, reload) {
          Future<void> step(dynamic x, String s, String ok) async {
            if (await attempt(context, () => ApiScope.read(context).post('/requests/${x['id']}/$s'), ok)) await reload();
          }

          return Rows(empty: 'Không có yêu cầu nào đang chờ', children: [
            for (final x in (data as List).reversed)
              Box(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Row(children: [Expanded(child: Text('Phòng ${x['room']}', style: const TextStyle(fontFamily: titleFont, fontSize: 21, fontWeight: FontWeight.w700, color: ink))), Tag(x['status'] == 'Open' ? 'Mới' : 'Đang xử lý', x['status'])]),
                  const SizedBox(height: 4),
                  Text('${x['kind']}', style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w600)),
                  if ('${x['text']}'.isNotEmpty) Text('${x['text']}'),
                  Padding(padding: const EdgeInsets.symmetric(vertical: 6), child: Text('${x['guest']}, chờ ${ago(x['at'])}${x['user'] != null ? '. ${x['user']} đang làm' : ''}', style: const TextStyle(color: slate))),
                  Row(children: [
                    if (x['status'] == 'Open') ...[Expanded(child: BusyButton('Nhận làm', () => step(x, 'Doing', 'Đã nhận.'), quiet: true)), const SizedBox(width: 10)],
                    Expanded(child: BusyButton('Xong', () => step(x, 'Done', 'Đã xong.'))),
                  ]),
                ]),
              ),
          ]);
        },
      );
}
