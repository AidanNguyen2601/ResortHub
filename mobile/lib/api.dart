import 'dart:convert';
import 'dart:io';

import 'package:flutter/foundation.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:http/http.dart' as http;
import 'package:open_filex/open_filex.dart';
import 'package:path_provider/path_provider.dart';

import 'lang.dart';

typedef Json = Map<String, dynamic>;

class ApiException implements Exception {
  final String message;

  final int? status;
  ApiException(this.message, [this.status]);
  @override
  String toString() => message;
}

/// Phiên đăng nhập và mọi lời gọi máy chủ.
class Api extends ChangeNotifier {
  Api({http.Client? client, FlutterSecureStorage? storage})
      : _http = client ?? http.Client(),
        _storage = storage ?? const FlutterSecureStorage();

  final http.Client _http;
  final FlutterSecureStorage _storage;

  /// Máy ảo Android truy cập máy tính qua 10.0.2.2; điện thoại thật dùng địa chỉ máy chủ.
  String server = 'http://10.0.2.2:8210';
  String? token;

  /// Nhân viên đang đăng nhập; null khi là khách.
  Json? user;

  /// Kỳ nghỉ của khách đang đăng nhập; null khi là nhân viên.
  Json? stay;
  bool guest = false;
  List<dynamic> properties = [];
  int? propertyId;
  bool ready = false;

  bool get signedIn => user != null || stay != null;
  Json get property => properties.firstWhere((p) => p['id'] == propertyId, orElse: () => <String, dynamic>{});

  String get role => user?['role'] ?? '';
  bool can(List<String> roles) => role == 'Admin' || roles.contains(role);

  Future<void> start() async {
    try {
      lang = await _storage.read(key: 'lang') == 'en' ? 'en' : 'vi';
      server = await _storage.read(key: 'server') ?? server;
      token = await _storage.read(key: 'token');
      guest = await _storage.read(key: 'mode') == 'guest';
      propertyId = int.tryParse(await _storage.read(key: 'property') ?? '');
      if (token != null) await loadMe();
    } catch (_) {
      // Không đọc được phiên cũ hoặc mất mạng: về màn hình đăng nhập.
      user = null;
    }
    ready = true;
    notifyListeners();
  }

  /// Đổi ngôn ngữ của điện thoại này, nhớ cho lần mở sau.
  Future<void> setLang(String v) async {
    lang = v;
    notifyListeners();
    await _storage.write(key: 'lang', value: v);
  }

  void _aim(String address) {
    var s = address.trim();
    if (!s.startsWith('http')) s = 'http://$s';
    server = s.replaceAll(RegExp(r'/+$'), '');
    propertyId = null;
    token = null;
  }

  Future<void> login(String address, String name, String password) async {
    _aim(address);
    final r = await post('/auth/login', {'userName': name, 'password': password});
    await _enter(r['token'], false);
  }

  /// Khách vào bằng mã đặt phòng và số điện thoại đã đặt.
  Future<void> guestLogin(String address, String code, String phone) async {
    _aim(address);
    final r = await post('/public/guest-login', {'code': code, 'phone': phone});
    await _enter(r['token'], true);
  }

  Future<void> _enter(String t, bool asGuest) async {
    guest = asGuest;
    await _keep(t);
    await _storage.write(key: 'mode', value: asGuest ? 'guest' : 'staff');
    await _storage.write(key: 'server', value: server);
    await loadMe();
  }

  Future<void> setProperty(int id) async {
    propertyId = id;
    await _storage.write(key: 'property', value: '$id');
    await loadMe();
  }

  Future<void> changePassword(String current, String next) async {
    final r = await post('/auth/change-password', {'current': current, 'new': next});
    await _keep(r['token']);
    await loadMe();
  }

  Future<void> _keep(String t) async {
    token = t;
    await _storage.write(key: 'token', value: t);
  }

  Future<void> loadMe() async {
    if (guest) {
      stay = await get('/guest/me');
    } else {
      final r = await get('/auth/me');
      properties = r['properties'];
      propertyId = r['propertyId'];
      user = r['user'];
    }
    notifyListeners();
  }

  Future<void> logout() async {
    token = null;
    user = null;
    stay = null;
    notifyListeners();
    await _storage.delete(key: 'token');
  }

  Map<String, String> get _auth => {if (token != null) 'Authorization': 'Bearer $token', if (lang == 'en') 'X-Lang': 'en', if (!guest && propertyId != null) 'X-Property': '$propertyId'};

  Future<dynamic> get(String path) => _send('GET', path);
  Future<dynamic> post(String path, [Object? body]) => _send('POST', path, body);
  Future<dynamic> put(String path, Object body) => _send('PUT', path, body);

  Future<dynamic> _send(String method, String path, [Object? body]) => _guard(() async {
        final req = http.Request(method, Uri.parse('$server/api$path'))..headers.addAll(_auth);
        if (body != null) {
          req.headers['Content-Type'] = 'application/json';
          req.body = jsonEncode(body);
        }
        return _http.send(req);
      });

  Future<void> upload(String owner, String filePath) => _guard(() async {
        final req = http.MultipartRequest('POST', Uri.parse('$server/api/files?owner=$owner'))..headers.addAll(_auth);
        req.files.add(await http.MultipartFile.fromPath('file', filePath));
        return _http.send(req);
      });

  Future<void> openFile(Json f) async {
    final http.Response res;
    try {
      res = await _http.get(Uri.parse('$server/api/files/${f['id']}'), headers: _auth);
    } catch (_) {
      throw ApiException(t('Không kết nối được máy chủ.', 'Cannot reach the server.'));
    }
    if (res.statusCode != 200) throw ApiException(t('Không tải được tệp.', 'The file could not be downloaded.'));
    final dir = await getTemporaryDirectory();
    final name = (f['name'] as String).replaceAll(RegExp(r'[\\/:*?"<>|]'), '_');
    final file = File('${dir.path}/$name');
    await file.writeAsBytes(res.bodyBytes);
    final r = await OpenFilex.open(file.path);
    if (r.type != ResultType.done) throw ApiException(t('Điện thoại chưa có ứng dụng mở loại tệp này.', 'No app on this phone opens this file type.'));
  }

  Future<dynamic> _guard(Future<http.StreamedResponse> Function() call) async {
    final http.Response res;
    final sent = token;
    try {
      res = await http.Response.fromStream(await call().timeout(const Duration(seconds: 60)));
    } catch (_) {
      throw ApiException(t('Không kết nối được máy chủ.', 'Cannot reach the server.'));
    }
    final text = utf8.decode(res.bodyBytes);
    dynamic data;
    try {
      data = text.isEmpty ? null : jsonDecode(text);
    } catch (_) {
      throw ApiException(t('Địa chỉ máy chủ chưa đúng.', 'The server address is not right.'));
    }
    if (res.statusCode < 300) return data;
    if (res.statusCode == 401 && sent != null && sent == token) await logout();
    throw ApiException(data is Map && data['message'] != null
        ? data['message']
        : res.statusCode == 401
            ? t('Phiên đăng nhập đã hết hạn.', 'You have been signed out.')
            : t('Có lỗi xảy ra, vui lòng thử lại.', 'Something went wrong. Please try again.'), res.statusCode);
  }
}
