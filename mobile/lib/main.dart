import 'package:flutter/material.dart';
import 'package:flutter_localizations/flutter_localizations.dart';

import 'api.dart';
import 'lang.dart';
import 'screens/login.dart';
import 'screens/shell.dart';
import 'ui.dart';

void main() {
  WidgetsFlutterBinding.ensureInitialized();
  runApp(ResortApp(api: Api()..start()));
}

class ResortApp extends StatelessWidget {
  const ResortApp({super.key, required this.api});
  final Api api;

  ThemeData get _theme {
    const big = Size(64, 52);
    final shape = RoundedRectangleBorder(borderRadius: BorderRadius.circular(6));
    const label = TextStyle(fontFamily: 'BeVietnamPro', fontSize: 16, fontWeight: FontWeight.w600);
    return ThemeData(
      fontFamily: 'BeVietnamPro',
      colorScheme: ColorScheme.fromSeed(seedColor: sea, primary: ink, secondary: sea, error: rose, surface: Colors.white),
      scaffoldBackgroundColor: const Color(0xFFF4F8F9),
      appBarTheme: const AppBarTheme(backgroundColor: ink, foregroundColor: Colors.white, titleTextStyle: TextStyle(fontFamily: titleFont, fontSize: 21, fontWeight: FontWeight.w700, color: Colors.white)),
      navigationBarTheme: const NavigationBarThemeData(backgroundColor: Colors.white, indicatorColor: glaze),
      inputDecorationTheme: InputDecorationTheme(filled: true, fillColor: Colors.white, border: OutlineInputBorder(borderRadius: BorderRadius.circular(6))),
      filledButtonTheme: FilledButtonThemeData(style: FilledButton.styleFrom(minimumSize: big, shape: shape, textStyle: label)),
      outlinedButtonTheme: OutlinedButtonThemeData(style: OutlinedButton.styleFrom(minimumSize: big, shape: shape, textStyle: label, foregroundColor: ink)),
      snackBarTheme: const SnackBarThemeData(behavior: SnackBarBehavior.floating),
    );
  }

  @override
  Widget build(BuildContext context) => ApiScope(
        api: api,
        child: ListenableBuilder(
          listenable: api,
          builder: (context, _) => MaterialApp(
            title: 'ResortHub',
            debugShowCheckedModeBanner: false,
            theme: _theme,
            // Tiếng Anh kiểu Anh để lịch vẫn là ngày/tháng/năm.
            locale: lang == 'en' ? const Locale('en', 'GB') : const Locale('vi'),
            supportedLocales: const [Locale('vi'), Locale('en', 'GB')],
            localizationsDelegates: GlobalMaterialLocalizations.delegates,
            home: const Gate(),
          ),
        ),
      );
}

class Gate extends StatefulWidget {
  const Gate({super.key});
  @override
  State<Gate> createState() => _GateState();
}

class _GateState extends State<Gate> {
  bool _wasIn = false;
  @override
  Widget build(BuildContext context) {
    final api = ApiScope.of(context);
    // Hết phiên khi đang ở màn hình con: đóng hết để quay về đăng nhập.
    if (_wasIn && !api.signedIn) WidgetsBinding.instance.addPostFrameCallback((_) { if (context.mounted) Navigator.of(context).popUntil((r) => r.isFirst); });
    _wasIn = api.signedIn;
    if (!api.ready) return const Scaffold(body: Center(child: CircularProgressIndicator()));
    if (!api.signedIn) return const LoginScreen();
    if (api.user?['mustChangePassword'] == true) return const PasswordScreen(forced: true);
    // Đổi cơ sở hay ngôn ngữ thì dựng lại toàn bộ để tải lại số liệu.
    return Shell(key: ValueKey('${api.propertyId}-$lang'));
  }
}
