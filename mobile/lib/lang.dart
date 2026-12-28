/// Ngôn ngữ của phần dành cho khách. Màn hình nhân viên dùng tiếng Việt.
String lang = 'vi';

String t(String vi, String en) => lang == 'en' ? en : vi;

/// Lấy trường theo ngôn ngữ: name hoặc nameEn; thiếu bản tiếng Anh thì dùng tiếng Việt.
String pick(Map x, String key) {
  final en = x['${key}En'];
  return lang == 'en' && en is String && en.isNotEmpty ? en : '${x[key] ?? ''}';
}
