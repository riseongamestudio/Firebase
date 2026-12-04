# RiseOn Firebase

Bộ package Firebase của RiseOn cho Unity. Mỗi thư mục là một package UPM riêng,
cài và đánh version độc lập.

| Thư mục | Package | Nội dung |
|---|---|---|
| [Core](Core/README.md) | `com.riseon.firebase` | `FirebaseInit`: tự khởi động Firebase khi mở game, App Check, log level, kiểm tra Google Play services, giao lỗi cho một chỗ trong game. Trang cài đặt kiểm tra file cấu hình và chọn cách Editor truy cập Firebase console |

Dev cài [Remote Config](https://github.com/riseongamestudio/RemoteConfig) (`com.riseon.remoteconfig`, namespace `RiseOn.RemoteConfig`) khi cần khai báo, fetch và đồng bộ tham số.

## Phụ thuộc

Dev cài Odin Inspector từ Asset Store trước khi cài **mọi package** trong repo; Odin không có trên UPM.

| Package | Tự cài theo `package.json` | Tùy chọn |
|---|---|---|
| `com.riseon.firebase` | `com.google.firebase.app` 13.17.0, `com.riseon.utils` 4.0.1, `com.cysharp.unitask` 2.5.11 | `com.google.firebase.app-check` |

Scoped registry cần có:

| Registry | URL | Scope |
|---|---|---|
| RiseOn | `https://upm.riseongamestudio.com` | `com.riseon`, `com.google.firebase` |
| OpenUPM | `https://package.openupm.com` | `com.cysharp`, `com.google` |

## Phát hành

Người phát hành tạo tag có tiền tố tên package: `com.riseon.firebase/4.0.0`.

## Giấy phép

MIT, xem [LICENSE.md](LICENSE.md).