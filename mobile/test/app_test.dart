import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:resorthub/api.dart';
import 'package:resorthub/lang.dart';
import 'package:resorthub/main.dart';
import 'package:resorthub/screens/shell.dart';
import 'package:resorthub/ui.dart';

final sent = <http.Request>[];

const stay = {
  'property': {'name': 'Vịnh Lam Resort', 'address': 'Phú Quốc', 'phone': '0297 3000 000', 'email': 'a@b.example', 'checkIn': '14:00:00', 'checkOut': '12:00:00'},
  'secret': 'x',
  'deposit': null,
  'r': {
    'code': 'ABC234', 'status': 'InHouse', 'arrival': '2026-12-24', 'departure': '2026-12-26', 'claimedAt': null, 'charged': 3000000, 'unposted': 0, 'paid': 1000000,
    'guest': {'fullName': 'Trần An', 'phone': '0900000001'},
    'stays': [{'id': 5, 'status': 'InHouse', 'type': 'Phòng Biển', 'typeEn': 'Sea Room', 'plan': 'Kèm bữa sáng', 'planEn': 'Bed and breakfast', 'room': '201', 'adults': 2, 'children': 0, 'guests': []}],
    'folios': [{'code': 'HD-1', 'charged': 3000000, 'lines': [{'text': 'Phòng 201', 'amount': 3000000, 'date': '2026-12-24', 'voidedAt': null}], 'payments': [{'kind': 'Deposit', 'amount': 1000000, 'date': '2026-12-20', 'voidedAt': null}]}],
  },
};

/// Máy chủ giả trả lời đủ cho các màn hình cần thử.
http.Client server(String role) => MockClient((r) async {
      sent.add(r);
      Object? body;
      switch ('${r.method} ${r.url.path}') {
        case 'POST /api/auth/login':
          if (jsonDecode(r.body)['password'] != 'dung') return http.Response.bytes(utf8.encode(jsonEncode({'message': 'Sai tên đăng nhập hoặc mật khẩu.'})), 400);
          body = {'token': 'nv'};
        case 'POST /api/public/guest-login':
          body = {'token': 'khach'};
        case 'GET /api/auth/me':
          body = {'user': {'id': 1, 'fullName': 'Lý Thị Hải', 'role': role, 'mustChangePassword': false}, 'propertyId': 2, 'today': '2026-12-25', 'properties': [{'id': 1, 'name': 'Vịnh Lam'}, {'id': 2, 'name': 'Đồi Sương'}]};
        case 'GET /api/hk/tasks':
          body = [{'id': 7, 'roomId': 3, 'room': '103', 'type': 'Phòng Vườn', 'kind': 'Checkout', 'status': 'Open', 'urgent': true, 'arrival': true, 'note': '', 'user': null, 'startedAt': null}];
        case 'GET /api/kitchen':
          body = [{'id': 9, 'orderId': 4, 'table': 'B07', 'room': null, 'note': '', 'name': 'Bò lúc lắc', 'qty': 2, 'remark': 'ít cay', 'status': 'Sent', 'sentAt': DateTime.now().toUtc().toIso8601String()}];
        case 'GET /api/guest/me':
          body = stay;
        case 'GET /api/guest/requests':
          body = [];
        default:
          body = null;
      }
      return http.Response.bytes(utf8.encode(jsonEncode(body)), 200);
    });

Future<Api> open(WidgetTester tester, String role) async {
  sent.clear();
  lang = 'vi';
  FlutterSecureStorage.setMockInitialValues({});
  final api = Api(client: server(role));
  await tester.pumpWidget(ResortApp(api: api));
  await api.start();
  await tester.pump();
  return api;
}

Future<void> settle(WidgetTester tester) async {
  for (var i = 0; i < 8; i++) {
    await tester.pump(const Duration(milliseconds: 120));
  }
}

/// Gỡ màn hình để dừng các bộ hẹn giờ tự tải lại.
Future<void> close(WidgetTester tester) => tester.pumpWidget(const SizedBox());

void main() {
  test('số, ngày và giờ', () {
    lang = 'vi';
    expect(money(1234567), '1.234.567');
    expect(q(2.5), '2,5');
    expect(short(1250000000), '1,3 tỷ');
    expect(parseMoney('2.061.000'), 2061000);
    expect(hm('2026-12-24T16:30:00+00:00'), '23:30');
    expect(dm('2026-12-24T18:00:00+00:00'), '25/12');
    expect(date('2026-12-24'), '24/12/2026');
    lang = 'en';
    expect(money(1234567), '1,234,567');
    expect(pick({'name': 'Phòng Biển', 'nameEn': 'Sea Room'}, 'name'), 'Sea Room');
    expect(pick({'name': 'Phòng Biển', 'nameEn': ''}, 'name'), 'Phòng Biển');
    lang = 'vi';
  });

  test('mọi vai trò có từ 2 đến 5 mục', () {
    for (final r in roleNames.keys) {
      final api = Api(client: server(r))..user = {'role': r};
      expect(destinations(api).length, inInclusiveRange(2, 5), reason: r);
    }
    expect(destinations(Api(client: server(''))..guest = true).length, 4);
  });

  testWidgets('nhân viên đăng nhập, sai mật khẩu báo lỗi, đúng thì thấy việc và gửi kèm cơ sở', (tester) async {
    await open(tester, 'Housekeeper');
    await tester.tap(find.text('Nhân viên'));
    await tester.pump();
    await tester.enterText(find.byKey(const Key('a')), 'buong1');
    await tester.enterText(find.byKey(const Key('b')), 'sai');
    await tester.tap(find.text('Đăng nhập'));
    await settle(tester);
    expect(find.text('Sai tên đăng nhập hoặc mật khẩu.'), findsOneWidget);
    await tester.enterText(find.byKey(const Key('b')), 'dung');
    await tester.tap(find.text('Đăng nhập'));
    await settle(tester);
    expect(find.text('103'), findsOneWidget);
    expect(find.text('Có khách đến hôm nay'), findsOneWidget);
    await tester.tap(find.text('Bắt đầu dọn'));
    await settle(tester);
    final step = sent.firstWhere((r) => r.url.path == '/api/hk/tasks/7/start');
    expect(step.headers['Authorization'], 'Bearer nv');
    expect(step.headers['X-Property'], '2');
    await close(tester);
  });

  testWidgets('bếp thấy món, lời dặn và chuyển trạng thái', (tester) async {
    final api = await open(tester, 'Kitchen');
    await api.login('may:8210', 'bep', 'dung');
    await settle(tester);
    expect(api.server, 'http://may:8210');
    expect(find.text('Bàn B07'), findsOneWidget);
    expect(find.text('ít cay'), findsOneWidget);
    await tester.tap(find.text('Bắt đầu'));
    await settle(tester);
    expect(sent.any((r) => r.url.path == '/api/kitchen/9/Cooking'), isTrue);
    await close(tester);
  });

  testWidgets('khách vào bằng mã đơn, xem hóa đơn, đổi tiếng Anh', (tester) async {
    final api = await open(tester, '');
    await tester.enterText(find.byKey(const Key('a')), 'abc234');
    await tester.enterText(find.byKey(const Key('b')), '0900000001');
    await tester.tap(find.text('Xem kỳ nghỉ'));
    await settle(tester);
    expect(jsonDecode(sent.firstWhere((r) => r.url.path.endsWith('guest-login')).body)['code'], 'ABC234');
    expect(find.text('Phòng 201'), findsOneWidget);
    expect(sent.last.headers.containsKey('X-Property'), isFalse);
    await tester.tap(find.text('Hóa đơn'));
    await settle(tester);
    expect(find.text('2.000.000 đ'), findsOneWidget);
    await api.setLang('en');
    await settle(tester);
    expect(find.text('My stay'), findsWidgets);
    expect(find.text('Sea Room'), findsOneWidget);
    expect(sent.last.headers['X-Lang'], 'en');
    await close(tester);
  });
}
