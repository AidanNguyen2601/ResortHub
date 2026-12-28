import 'package:flutter/material.dart';

import '../api.dart';
import '../lang.dart';
import '../ui.dart';
import 'care.dart';
import 'dining.dart';
import 'guest.dart';
import 'login.dart';
import 'manager.dart';

typedef Dest = ({String name, IconData icon, Widget page});

/// Các mục ở thanh dưới theo vai trò; mỗi người chỉ thấy việc của mình.
List<Dest> destinations(Api api) {
  if (api.guest) {
    return [
      (name: t('Kỳ nghỉ', 'My stay'), icon: Icons.beach_access_outlined, page: const StayPage()),
      (name: t('Gọi món', 'Dining'), icon: Icons.restaurant_outlined, page: const GuestDining()),
      (name: t('Dịch vụ', 'Services'), icon: Icons.spa_outlined, page: const GuestServices()),
      (name: t('Hóa đơn', 'Bill'), icon: Icons.receipt_long_outlined, page: const GuestBill()),
    ];
  }
  const Dest tickets = (name: 'Báo hỏng', icon: Icons.build_outlined, page: TicketsPage());
  const Dest asks = (name: 'Khách cần', icon: Icons.notifications_none, page: RequestsPage());
  const Dest rooms = (name: 'Phòng', icon: Icons.meeting_room_outlined, page: RoomsPage());
  const Dest kitchen = (name: 'Bếp, bar', icon: Icons.soup_kitchen_outlined, page: KitchenPage());
  return switch (api.role) {
    'Housekeeper' || 'HkLead' => [(name: 'Dọn phòng', icon: Icons.cleaning_services_outlined, page: const TasksPage()), rooms, asks, tickets, (name: 'Thất lạc', icon: Icons.luggage_outlined, page: const LostPage())],
    'Technician' => [(name: 'Cần sửa', icon: Icons.build_outlined, page: const TicketsPage()), (name: 'Tất cả phiếu', icon: Icons.history, page: const TicketsPage(all: true))],
    'Waiter' || 'Cashier' => [(name: 'Bàn', icon: Icons.table_restaurant_outlined, page: const FloorPage()), (name: 'Mang ra', icon: Icons.room_service_outlined, page: const KitchenPage(readyOnly: true)), asks, tickets],
    'Kitchen' => [kitchen, (name: 'Hết món', icon: Icons.remove_shopping_cart_outlined, page: const SoldOutPage()), tickets],
    'FrontDesk' => [(name: 'Hôm nay', icon: Icons.today_outlined, page: const TodayPage()), rooms, asks, (name: 'Chờ cọc', icon: Icons.payments_outlined, page: const ApprovalsPage()), tickets],
    'Manager' || 'Admin' => [(name: 'Hôm nay', icon: Icons.today_outlined, page: const TodayPage()), rooms, (name: 'Doanh thu', icon: Icons.bar_chart, page: const RevenuePage()), (name: 'Chờ duyệt', icon: Icons.fact_check_outlined, page: const ApprovalsPage()), asks],
    'Accountant' => [(name: 'Hôm nay', icon: Icons.today_outlined, page: const TodayPage()), (name: 'Doanh thu', icon: Icons.bar_chart, page: const RevenuePage())],
    _ => [(name: 'Hôm nay', icon: Icons.today_outlined, page: const TodayPage()), tickets],
  };
}

class Shell extends StatefulWidget {
  const Shell({super.key});
  @override
  State<Shell> createState() => _ShellState();
}

class _ShellState extends State<Shell> {
  int tab = 0;

  @override
  Widget build(BuildContext context) {
    final api = ApiScope.of(context);
    final list = destinations(api);
    final i = tab < list.length ? tab : 0;
    return Scaffold(
      appBar: AppBar(
        title: Text(list[i].name),
        actions: [
          PopupMenuButton<String>(
            tooltip: t('Tài khoản', 'Account'),
            icon: const Icon(Icons.account_circle_outlined),
            onSelected: (v) => switch (v) {
              'lang' => api.setLang(lang == 'en' ? 'vi' : 'en'),
              'pw' => go(context, const PasswordScreen()),
              'out' => api.logout(),
              _ => api.setProperty(int.parse(v)),
            },
            itemBuilder: (_) => [
              if (api.guest) PopupMenuItem(value: 'lang', child: Text(lang == 'en' ? 'Tiếng Việt' : 'English')),
              if (!api.guest) ...[
                PopupMenuItem(enabled: false, child: Text('${api.user?['fullName']}\n${roleNames[api.role]}', style: const TextStyle(color: ink))),
                for (final p in api.properties) CheckedPopupMenuItem(value: '${p['id']}', checked: p['id'] == api.propertyId, child: Text('${p['name']}')),
                const PopupMenuItem(value: 'pw', child: Text('Đổi mật khẩu')),
              ],
              PopupMenuItem(value: 'out', child: Text(t('Đăng xuất', 'Sign out'))),
            ],
          ),
        ],
      ),
      body: list[i].page,
      bottomNavigationBar: NavigationBar(
        selectedIndex: i,
        onDestinationSelected: (v) => setState(() => tab = v),
        destinations: [for (final d in list) NavigationDestination(icon: Icon(d.icon), label: d.name)],
      ),
    );
  }
}
