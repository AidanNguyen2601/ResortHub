import 'package:flutter/material.dart';

import '../lang.dart';
import '../ui.dart';

class LoginScreen extends StatefulWidget {
  const LoginScreen({super.key});
  @override
  State<LoginScreen> createState() => _LoginScreenState();
}

class _LoginScreenState extends State<LoginScreen> {
  bool guest = true;
  late final server = TextEditingController(text: ApiScope.read(context).server);
  final a = TextEditingController(), b = TextEditingController();

  Future<void> enter() async {
    final api = ApiScope.read(context);
    if (a.text.trim().isEmpty || b.text.isEmpty) {
      toast(context, guest ? t('Nhập mã đặt phòng và số điện thoại.', 'Enter your booking code and phone number.') : 'Nhập tên đăng nhập và mật khẩu.');
      return;
    }
    await attempt(context, () => guest ? api.guestLogin(server.text, a.text.trim().toUpperCase(), b.text.trim()) : api.login(server.text, a.text.trim(), b.text));
  }

  void change(bool g) => setState(() {
        guest = g;
        a.clear();
        b.clear();
      });

  @override
  Widget build(BuildContext context) {
    final api = ApiScope.of(context);
    return Scaffold(
      backgroundColor: ink,
      body: SafeArea(
        child: Center(
          child: SingleChildScrollView(
            padding: const EdgeInsets.all(20),
            child: ConstrainedBox(
              constraints: const BoxConstraints(maxWidth: 440),
              child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                Row(children: [
                  const Expanded(child: Text('ResortHub', style: TextStyle(fontFamily: titleFont, fontSize: 36, fontWeight: FontWeight.w700, color: Colors.white))),
                  if (guest) TextButton(onPressed: () => api.setLang(lang == 'en' ? 'vi' : 'en'), child: Text(lang == 'en' ? 'Tiếng Việt' : 'English', style: const TextStyle(color: Colors.white))),
                ]),
                const SizedBox(height: 16),
                Box(
                  padding: const EdgeInsets.all(18),
                  child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                    SegmentedButton<bool>(segments: [ButtonSegment(value: true, label: Text(t('Khách lưu trú', 'Guest'))), ButtonSegment(value: false, label: Text(t('Nhân viên', 'Staff')))], selected: {guest}, showSelectedIcon: false, onSelectionChanged: (v) => change(v.first)),
                    const SizedBox(height: 18),
                    TextField(key: const Key('a'), controller: a, textCapitalization: guest ? TextCapitalization.characters : TextCapitalization.none, autocorrect: false, decoration: InputDecoration(labelText: guest ? t('Mã đặt phòng', 'Booking code') : 'Tên đăng nhập')),
                    const SizedBox(height: 12),
                    TextField(key: const Key('b'), controller: b, obscureText: !guest, keyboardType: guest ? TextInputType.phone : null, onSubmitted: (_) => enter(), decoration: InputDecoration(labelText: guest ? t('Số điện thoại khi đặt', 'Phone number used to book') : 'Mật khẩu')),
                    const SizedBox(height: 16),
                    BusyButton(guest ? t('Xem kỳ nghỉ', 'Open my stay') : 'Đăng nhập', enter),
                    ExpansionTile(tilePadding: EdgeInsets.zero, shape: const Border(), title: Text(t('Địa chỉ máy chủ', 'Server address'), style: const TextStyle(fontSize: 14, color: slate)), children: [Padding(padding: const EdgeInsets.only(top: 8, bottom: 4), child: TextField(controller: server, keyboardType: TextInputType.url, autocorrect: false, decoration: InputDecoration(labelText: t('Địa chỉ', 'Address'))))]),
                  ]),
                ),
              ]),
            ),
          ),
        ),
      ),
    );
  }
}

class PasswordScreen extends StatefulWidget {
  const PasswordScreen({super.key, this.forced = false});
  final bool forced;
  @override
  State<PasswordScreen> createState() => _PasswordScreenState();
}

class _PasswordScreenState extends State<PasswordScreen> {
  final now = TextEditingController(), next = TextEditingController(), again = TextEditingController();

  Future<void> save() async {
    if (next.text.length < 8) return toast(context, 'Mật khẩu mới cần ít nhất 8 ký tự.');
    if (next.text != again.text) return toast(context, 'Hai lần nhập chưa giống nhau.');
    if (await attempt(context, () => ApiScope.read(context).changePassword(now.text, next.text), 'Đã đổi mật khẩu.') && mounted && !widget.forced) Navigator.pop(context);
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('Đổi mật khẩu'), actions: [if (widget.forced) TextButton(onPressed: ApiScope.read(context).logout, child: const Text('Đăng xuất', style: TextStyle(color: Colors.white)))]),
        body: Rows(children: [
          if (widget.forced) const Padding(padding: EdgeInsets.only(bottom: 12), child: Text('Tài khoản mới cấp cần đổi mật khẩu trước khi dùng.')),
          for (final (label, c) in [('Mật khẩu hiện tại', now), ('Mật khẩu mới', next), ('Nhập lại mật khẩu mới', again)]) Padding(padding: const EdgeInsets.only(bottom: 12), child: TextField(controller: c, obscureText: true, decoration: InputDecoration(labelText: label))),
          BusyButton('Đổi mật khẩu', save),
        ]),
      );
}
