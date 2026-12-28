import 'dart:async';

import 'package:flutter/material.dart';
import 'package:image_picker/image_picker.dart';

import 'api.dart';
import 'lang.dart';

const ink = Color(0xFF12344D), sea = Color(0xFF2F8F83), glaze = Color(0xFFE3EFEC), mango = Color(0xFFF5B82E), rose = Color(0xFFB52E4F), slate = Color(0xFF6B7F8C), sky = Color(0xFFD5E4EF);
const titleFont = 'Bricolage';

/// Cho mọi màn hình truy cập [Api] và tự vẽ lại khi phiên thay đổi.
class ApiScope extends InheritedNotifier<Api> {
  const ApiScope({super.key, required Api api, required super.child}) : super(notifier: api);
  static Api of(BuildContext c) => c.dependOnInheritedWidgetOfExactType<ApiScope>()!.notifier!;
  static Api read(BuildContext c) => c.getInheritedWidgetOfExactType<ApiScope>()!.notifier!;
}

// ---------- Ngày, số ----------
String _2(int n) => n.toString().padLeft(2, '0');
String isoDate(DateTime d) => '${d.year}-${_2(d.month)}-${_2(d.day)}';

/// Mốc giờ có múi giờ được đổi sang giờ Việt Nam, vì mọi giờ hẹn là giờ tại cơ sở.
DateTime at(Object? v) {
  final d = DateTime.parse(v as String);
  return d.isUtc ? d.add(const Duration(hours: 7)) : d;
}

String dm(Object? v) {
  final d = v is DateTime ? v : at(v);
  return '${_2(d.day)}/${_2(d.month)}';
}

String date(Object? v) => v == null ? '' : '${dm(v)}/${(v is DateTime ? v : at(v)).year}';
String hm(Object? v) {
  final d = at(v);
  return '${_2(d.hour)}:${_2(d.minute)}';
}

String ago(Object? v) {
  final m = DateTime.now().difference(DateTime.parse(v as String)).inMinutes;
  return m < 60 ? '${m < 0 ? 0 : m} phút' : m < 1440 ? '${m ~/ 60} giờ ${m % 60} phút' : '${m ~/ 1440} ngày';
}

/// 1.234,5 trong tiếng Việt, 1,234.5 trong tiếng Anh; tối đa ba số lẻ.
String q(Object? v) {
  if (v == null) return '';
  final (group, decimal) = lang == 'en' ? (',', '.') : ('.', ',');
  final n = ((v as num) * 1000).round() / 1000;
  final parts = n.abs().toString().split('.');
  final whole = parts[0].replaceAllMapped(RegExp(r'\B(?=(\d{3})+(?!\d))'), (_) => group);
  final dec = parts.length > 1 && parts[1] != '0' ? '$decimal${parts[1]}' : '';
  return '${n < 0 ? '-' : ''}$whole$dec';
}

String money(Object? v) => q((v as num? ?? 0).round());
String dong(Object? v) => '${money(v)} đ';

/// Số tiền gọn cho ô tổng: 1,2 tỷ, 45 tr.
String short(num v) => v.abs() >= 1e9 ? '${q((v / 1e8).round() / 10)} tỷ' : v.abs() >= 1e6 ? '${q((v / 1e5).round() / 10)} tr' : money(v);

/// Đọc số tiền người dùng gõ, bỏ mọi dấu phân nhóm.
num parseMoney(String s) => num.tryParse(s.replaceAll(RegExp(r'[^\d]'), '')) ?? 0;

// ---------- Nhãn ----------
const roleNames = {'Admin': 'Quản trị chuỗi', 'Manager': 'Quản lý', 'FrontDesk': 'Lễ tân', 'Sales': 'Kinh doanh', 'HkLead': 'Tổ trưởng buồng', 'Housekeeper': 'Buồng phòng', 'Technician': 'Kỹ thuật', 'Waiter': 'Phục vụ', 'Cashier': 'Thu ngân nhà hàng', 'Kitchen': 'Bếp, bar', 'Spa': 'Dịch vụ', 'Storekeeper': 'Thủ kho', 'Accountant': 'Kế toán'};
const hkNames = {'Dirty': 'Bẩn', 'Cleaning': 'Đang dọn', 'Clean': 'Sạch', 'Inspected': 'Đã kiểm'};
const hkKinds = {'Checkout': 'Khách trả phòng', 'Stayover': 'Khách đang ở', 'Deep': 'Tổng vệ sinh', 'Turndown': 'Dọn buổi tối'};
const taskNames = {'Open': 'Chưa dọn', 'Doing': 'Đang dọn', 'Done': 'Chờ kiểm', 'Passed': 'Đạt'};
const ticketNames = {'Open': 'Chờ nhận', 'Doing': 'Đang sửa', 'Done': 'Đã xong', 'Cancelled': 'Đã hủy'};
const priorityNames = {'Low': 'Khi rảnh', 'Normal': 'Thường', 'High': 'Gấp'};
Map<String, String> get dishNames => {'Draft': t('Chưa gửi', 'Not sent'), 'Sent': t('Chờ làm', 'Queued'), 'Cooking': t('Đang làm', 'Cooking'), 'Ready': t('Sẵn sàng', 'Ready'), 'Served': t('Đã phục vụ', 'Served'), 'Voided': t('Đã hủy', 'Cancelled')};
Map<String, String> get bookingNames => {'Booked': t('Đã đặt', 'Booked'), 'Doing': t('Đang làm', 'In progress'), 'Done': t('Xong', 'Done'), 'Cancelled': t('Đã hủy', 'Cancelled'), 'NoShow': t('Không đến', 'Missed')};
Map<String, String> get requestNames => {'Open': t('Đã gửi', 'Sent'), 'Doing': t('Đang xử lý', 'In progress'), 'Done': t('Xong', 'Done'), 'Cancelled': t('Đã hủy', 'Cancelled')};

/// Yêu cầu lưu bằng tiếng Việt để nhân viên đọc được, khách thấy theo ngôn ngữ của mình.
const requestKinds = {'Thêm khăn': 'More towels', 'Dọn phòng': 'Clean my room', 'Báo thức': 'Wake-up call', 'Hành lý': 'Help with luggage', 'Đồ dùng trong phòng': 'Room supplies', 'Trả phòng muộn': 'Late check-out', 'Khác': 'Something else'};
String requestKind(Object? k) => lang == 'en' ? requestKinds[k] ?? '$k' : '$k';

/// Màu nền và chữ của nhãn trạng thái; luôn đi cùng chữ.
(Color, Color) tint(String s) => switch (s) {
      'Dirty' || 'Open' || 'Sent' || 'Done' || 'Hold' => (const Color(0xFFFCE9B8), const Color(0xFF5C4300)),
      'Cleaning' || 'Doing' || 'Cooking' || 'Booked' || 'Confirmed' => (sky, ink),
      'Inspected' || 'Passed' || 'Ready' || 'Clean' || 'InHouse' => (const Color(0xFFCFE8E2), const Color(0xFF0F4F46)),
      'High' || 'NoShow' => (const Color(0xFFF7D6DE), const Color(0xFF7D1833)),
      _ => (const Color(0xFFE7ECEE), const Color(0xFF42535E)),
    };

class Tag extends StatelessWidget {
  const Tag(this.text, this.state, {super.key});
  final String text, state;
  @override
  Widget build(BuildContext context) {
    final (bg, fg) = tint(state);
    return Container(padding: const EdgeInsets.symmetric(horizontal: 9, vertical: 4), decoration: BoxDecoration(color: bg, borderRadius: BorderRadius.circular(4)), child: Text(text, style: TextStyle(color: fg, fontSize: 13, fontWeight: FontWeight.w600)));
  }
}

// ---------- Thao tác ----------
void toast(BuildContext c, String text) => ScaffoldMessenger.of(c)
  ..hideCurrentSnackBar()
  ..showSnackBar(SnackBar(content: Text(text)));

/// Chạy một thao tác, báo kết quả; trả về true nếu thành công.
Future<bool> attempt(BuildContext c, Future<void> Function() action, [String? ok]) async {
  try {
    await action();
    if (ok != null && c.mounted) toast(c, ok);
    return true;
  } on ApiException catch (e) {
    if (c.mounted) toast(c, e.message);
    return false;
  }
}

Future<bool> confirm(BuildContext c, String title, String text, String action) async =>
    await showDialog<bool>(
      context: c,
      builder: (d) => AlertDialog(title: Text(title), content: Text(text), actions: [
        TextButton(onPressed: () => Navigator.pop(d, false), child: Text(t('Quay lại', 'Back'))),
        TextButton(onPressed: () => Navigator.pop(d, true), child: Text(action, style: const TextStyle(fontWeight: FontWeight.w700))),
      ]),
    ) ??
    false;

/// Hỏi một dòng chữ; null khi quay lại.
Future<String?> ask(BuildContext c, String title, String label, String action, {bool money = false, String first = ''}) async {
  final text = TextEditingController(text: first);
  final r = await showDialog<String>(
    context: c,
    builder: (d) => AlertDialog(title: Text(title), content: TextField(controller: text, autofocus: true, keyboardType: money ? TextInputType.number : TextInputType.text, decoration: InputDecoration(labelText: label, suffixText: money ? 'đ' : null)), actions: [
      TextButton(onPressed: () => Navigator.pop(d), child: Text(t('Quay lại', 'Back'))),
      TextButton(onPressed: () => Navigator.pop(d, text.text.trim()), child: Text(action, style: const TextStyle(fontWeight: FontWeight.w700))),
    ]),
  );
  return r;
}

Future<T?> go<T>(BuildContext c, Widget page) => Navigator.push<T>(c, MaterialPageRoute(builder: (_) => page));

// ---------- Tải dữ liệu ----------
/// Tải dữ liệu, hiển thị chờ và lỗi, kéo để làm mới. Đổi [path] thì tải lại.
class Loader extends StatefulWidget {
  const Loader({super.key, required this.path, required this.builder, this.every});
  final String path;

  /// Tự tải lại sau mỗi khoảng này.
  final Duration? every;
  final Widget Function(BuildContext context, dynamic data, Future<void> Function() reload) builder;
  @override
  State<Loader> createState() => _LoaderState();
}

class _LoaderState extends State<Loader> {
  dynamic data;
  String? error;
  bool loaded = false;
  Timer? timer;

  @override
  void initState() {
    super.initState();
    load();
    if (widget.every != null) timer = Timer.periodic(widget.every!, (_) => load());
  }

  @override
  void dispose() {
    timer?.cancel();
    super.dispose();
  }

  @override
  void didUpdateWidget(Loader old) {
    super.didUpdateWidget(old);
    if (old.path != widget.path) {
      loaded = false;
      data = null;
      load();
    }
  }

  Future<void> load() async {
    final path = widget.path;
    try {
      final d = await ApiScope.read(context).get(path);
      if (mounted && path == widget.path) {
        setState(() {
          data = d;
          error = null;
          loaded = true;
        });
      }
    } on ApiException catch (e) {
      if (mounted && path == widget.path) {
        setState(() {
          error = e.message;
          loaded = true;
        });
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    if (!loaded) return const Center(child: Padding(padding: EdgeInsets.all(32), child: CircularProgressIndicator()));
    if (error != null && data == null) {
      return Center(
        child: Padding(
          padding: const EdgeInsets.all(24),
          child: Column(mainAxisSize: MainAxisSize.min, children: [Text(error!, textAlign: TextAlign.center), const SizedBox(height: 12), OutlinedButton(onPressed: load, child: Text(t('Tải lại', 'Try again')))]),
        ),
      );
    }
    final body = RefreshIndicator(onRefresh: load, child: widget.builder(context, data, load));
    if (error == null) return body;
    // Mất mạng: vẫn cho xem số liệu cũ nhưng nói rõ.
    return Column(children: [
      Container(width: double.infinity, color: rose, padding: const EdgeInsets.all(10), child: Text('$error ${t('Đang hiện số liệu cũ.', 'Showing the last data received.')}', style: const TextStyle(color: Colors.white))),
      Expanded(child: body),
    ]);
  }
}

// ---------- Khối giao diện ----------
/// Danh sách cuộn được, có dòng chữ khi trống.
class Rows extends StatelessWidget {
  const Rows({super.key, required this.children, this.empty = ''});
  final List<Widget> children;
  final String empty;
  @override
  Widget build(BuildContext context) => ListView(
        physics: const AlwaysScrollableScrollPhysics(),
        padding: const EdgeInsets.fromLTRB(14, 14, 14, 96),
        children: children.isEmpty ? [Padding(padding: const EdgeInsets.all(40), child: Text(empty, textAlign: TextAlign.center, style: const TextStyle(color: slate, fontSize: 16)))] : children,
      );
}

/// Khung trắng viền mảnh dùng chung.
class Box extends StatelessWidget {
  const Box({super.key, required this.child, this.onTap, this.color, this.padding = const EdgeInsets.all(14)});
  final Widget child;
  final VoidCallback? onTap;
  final Color? color;
  final EdgeInsets padding;
  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.only(bottom: 10),
        child: Material(
          color: color ?? Colors.white,
          shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(6), side: const BorderSide(color: Color(0xFFD3DEE2))),
          clipBehavior: Clip.antiAlias,
          child: InkWell(onTap: onTap, child: Padding(padding: padding, child: child)),
        ),
      );
}

class Heading extends StatelessWidget {
  const Heading(this.text, {super.key, this.trailing});
  final String text;
  final Widget? trailing;
  @override
  Widget build(BuildContext context) => Padding(padding: const EdgeInsets.fromLTRB(2, 12, 2, 8), child: Row(children: [Expanded(child: Text(text, style: const TextStyle(fontFamily: titleFont, fontSize: 19, fontWeight: FontWeight.w700, color: ink))), if (trailing != null) trailing!]));
}

/// Một dòng nhãn và giá trị, giá trị canh phải.
class Line extends StatelessWidget {
  const Line(this.label, this.value, {super.key, this.bold = false, this.note = '', this.color});
  final String label, value, note;
  final bool bold;
  final Color? color;
  @override
  Widget build(BuildContext context) {
    final style = TextStyle(fontSize: bold ? 17 : 15, fontWeight: bold ? FontWeight.w700 : FontWeight.w400, color: color);
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 5),
      child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text(label, style: style), if (note.isNotEmpty) Text(note, style: const TextStyle(color: slate, fontSize: 13))])),
        const SizedBox(width: 12),
        Flexible(child: Text(value, textAlign: TextAlign.right, style: style.copyWith(fontFeatures: const [FontFeature.tabularFigures()]))),
      ]),
    );
  }
}

/// Ô số lớn kèm chú thích.
class Figure extends StatelessWidget {
  const Figure(this.value, this.label, {super.key, this.color = ink});
  final String value, label;
  final Color color;
  @override
  Widget build(BuildContext context) => Box(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [FittedBox(child: Text(value, style: TextStyle(fontFamily: titleFont, fontSize: 28, fontWeight: FontWeight.w700, color: color))), Text(label, style: const TextStyle(color: slate, fontSize: 13.5))]));
}

/// Các ô xếp hai cột.
class Pairs extends StatelessWidget {
  const Pairs(this.children, {super.key});
  final List<Widget> children;
  @override
  Widget build(BuildContext context) => Column(children: [
        for (var i = 0; i < children.length; i += 2)
          IntrinsicHeight(child: Row(crossAxisAlignment: CrossAxisAlignment.stretch, children: [Expanded(child: children[i]), const SizedBox(width: 10), Expanded(child: i + 1 < children.length ? children[i + 1] : const SizedBox())])),
      ]);
}

/// Nút tăng giảm số lượng.
class Stepper2 extends StatelessWidget {
  const Stepper2(this.value, this.onChanged, {super.key, this.min = 0, this.max = 99});
  final int value, min, max;
  final ValueChanged<int> onChanged;
  @override
  Widget build(BuildContext context) => Row(mainAxisSize: MainAxisSize.min, children: [
        IconButton.outlined(tooltip: t('Bớt', 'Less'), onPressed: value > min ? () => onChanged(value - 1) : null, icon: const Icon(Icons.remove)),
        SizedBox(width: 38, child: Text('$value', textAlign: TextAlign.center, style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w700))),
        IconButton.outlined(tooltip: t('Thêm', 'More'), onPressed: value < max ? () => onChanged(value + 1) : null, icon: const Icon(Icons.add)),
      ]);
}

/// Nút tự khóa khi đang xử lý để không gửi hai lần.
class BusyButton extends StatefulWidget {
  const BusyButton(this.label, this.onPressed, {super.key, this.quiet = false});
  final String label;
  final Future<void> Function()? onPressed;
  final bool quiet;
  @override
  State<BusyButton> createState() => _BusyButtonState();
}

class _BusyButtonState extends State<BusyButton> {
  bool busy = false;
  Future<void> _run() async {
    setState(() => busy = true);
    try {
      await widget.onPressed!();
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final on = busy || widget.onPressed == null ? null : _run;
    final child = busy ? const SizedBox.square(dimension: 20, child: CircularProgressIndicator(strokeWidth: 2)) : Text(widget.label, textAlign: TextAlign.center);
    return widget.quiet ? OutlinedButton(onPressed: on, child: child) : FilledButton(onPressed: on, child: child);
  }
}

/// Tệp đính kèm của một đối tượng; chụp thêm ảnh nếu được phép.
class Attachments extends StatefulWidget {
  const Attachments(this.owner, {super.key, this.canAdd = true});
  final String owner;
  final bool canAdd;
  @override
  State<Attachments> createState() => _AttachmentsState();
}

class _AttachmentsState extends State<Attachments> {
  List<dynamic> files = [];
  @override
  void initState() {
    super.initState();
    load();
  }

  Future<void> load() async {
    try {
      final r = await ApiScope.read(context).get('/files?owner=${widget.owner}');
      if (mounted) setState(() => files = r as List);
    } on ApiException {
      // Phần phụ, không chặn màn hình chính.
    }
  }

  Future<void> shoot() async {
    final x = await ImagePicker().pickImage(source: ImageSource.camera, maxWidth: 1600, imageQuality: 85);
    if (x == null || !mounted) return;
    if (await attempt(context, () => ApiScope.read(context).upload(widget.owner, x.path), 'Đã thêm ảnh.')) await load();
  }

  @override
  Widget build(BuildContext context) => Wrap(spacing: 8, runSpacing: 4, children: [
        for (final f in files) ActionChip(avatar: const Icon(Icons.image_outlined, size: 18), label: Text('${f['name']}', overflow: TextOverflow.ellipsis), onPressed: () => attempt(context, () => ApiScope.read(context).openFile(f))),
        if (widget.canAdd) ActionChip(avatar: const Icon(Icons.photo_camera_outlined, size: 18), label: const Text('Chụp ảnh'), onPressed: shoot),
      ]);
}
