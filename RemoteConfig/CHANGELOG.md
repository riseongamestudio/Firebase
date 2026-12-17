## 4.0.0

- Retarget Unity 6000.7.0f1 and the Firebase/Core/Bootstrap 8.0.0/6.0.2 line.
- Replace legacy Utils and Bootstrapper assembly references with Core and Bootstrap APIs; public RemoteConfigInit and generated key contracts remain unchanged.

# Lịch sử thay đổi

Mọi thay đổi đáng kể của `com.riseon.firebase.remoteconfig` được ghi ở đây. Định dạng theo
[Keep a Changelog](https://keepachangelog.com/vi/1.1.0/), đánh số theo
[Semantic Versioning](https://semver.org/lang/vi/).

## [Unreleased]

## [3.0.0] - 2026-12-08


### Thay đổi

- Dev cấu hình lịch boot theo profile của Bootstrapper 4.0.0; pack khai mặc định qua `CreateDefaults()` và giữ cấu hình nghiệp vụ riêng.
- Consumer nhận lỗi rõ khi chờ trước kích hoạt hoặc khi profile tắt step; dependency RiseOn khớp các version đã kiểm trong sandbox local.

## [2.0.2] - 2026-12-08

### Sửa

- Người bảo trì dùng Utils 6.0.0 cho helper test và điều phối rename dùng chung; không còn bản sao FileGuard hoặc compiler runner trong pack.


## [2.0.1] - 2026-12-07

### Thay đổi

- Developer cài Bootstrapper 3.0.1 và Utils 5.1.3 theo bảng README; Utils 5.1.3 chạy phân tích CodeRename của nút Apply key names trong thời hạn.
- Developer có Boot Failed kèm Retry thấy lỗi khởi động đúng một lần; người gọi `WaitUntilCompleteAsync` vẫn nhận exception.

## [2.0.0] - 2026-12-06

- Dev cấu hình Error title / Error message trong Bootstrapper cho lỗi Remote Config; báo cáo vẫn giữ lỗi SDK. Dev chỉnh Editor simulation trong mục Fetch; người bảo trì kiểm cùng Firebase Core 5.0.0.
- Dev tích hợp dùng `RemoteConfigInit.Boot` qua Bootstrapper; step mặc định bật, chặn gameplay và báo outcome theo contract BootResult.
- Dev bỏ lời gọi PopResultAsync và các callback Retry/Continue của result; dev xử lý recovery qua Bootstrapper và lấy task WhenReady mới sau Retry.
- Dev cài Bootstrapper tối thiểu 3.0.0 và Utils tối thiểu 5.1.1; dev gọi API trước Boot nhận lỗi rõ thay vì chờ ngầm.
- Dev tạo settings tại `Assets/RiseOn/RemoteConfig/Resources/`; dev chuyển asset cũ từ `Assets/RiseOn/Resources/` bằng Project window, giữ `.meta`, trước khi build mobile.
- Dev cài Firebase tối thiểu 5.0.0 cùng đợt; RemoteConfigInit.Boot khai Requires(FirebaseInit.Boot). Dev chọn simulation qua step; Native yêu cầu Firebase Native.
- Dev dùng Project/RiseOn/RemoteConfig và chuyển file key từ `Assets/RiseOn/RemoteConfig/` vào `Assets/RiseOn/RemoteConfig/Generated/`, giữ `.meta`, rồi Apply generated keys.
- Dev chọn Apply generated keys hoặc Discard parameter edits khi rời trang có key chưa Apply; Revert parameter edits phục hồi snapshot gồm default/Live, giữ Fetch/Boot và source đã Refactor.
- Dev dùng Continue qua Bootstrapper để chấp nhận cache/default với outcome Degraded; lỗi activate cache/default vẫn Failed. Desktop/WebGL giữ default, NotApplicable và một lỗi lúc Boot.


## [1.0.1] - 2026-12-05

### Sửa lỗi

- Dev build desktop/WebGL có thể giữ pack mà không cấu hình Firebase mobile. Game nhận `RemoteConfigInitUnsupported` và dùng default trong app; Remote Config ghi đúng một lỗi khởi tạo mỗi lần mở game, không fetch hoặc ghi lỗi lặp khi game đọc key.
- Dev nâng dependency Firebase Core tối thiểu lên 4.1.0 để build desktop/WebGL đi qua kiểm cấu hình mobile; Utils tối thiểu lên 4.2.0 để trang cài đặt dùng API CodeRename hiện hành. Dev giữ API và asset Remote Config hiện có; game trên mobile/Editor vẫn chờ Firebase ready, kể cả sau lần init lỗi.

## [1.0.0] - 2026-12-05

### Sửa lỗi

- Game nhận failure khi giá trị launch sai kiểu; gate chờ retry hoặc Continue. Batch live sai giữ các giá trị trước đó và log lỗi. Dev sửa default sai kiểu thay vì nhận giá trị thay thế; game chủ động Continue mới dùng default cho remote sai.
- Dev Pull được validate toàn bộ batch trước khi ghi asset; xung đột NUMBER phân số với Int được báo trong cửa sổ. Pull hợp lệ giữ ID/Live, hỗ trợ Undo và chờ dev Apply keys trên trang settings.
- Dev import/merge settings hoặc xóa keys không làm pack tự sinh file hay cấp ID. Dev xem cảnh báo trên trang và bấm Apply; build chặn keys lệch.

### Nâng cấp từ Firebase Remote Config

- Dev nâng `com.riseon.firebase.remoteconfig` từ repo RemoteConfig; đổi `using RiseOn.Firebase.RemoteConfig` thành `using RiseOn.RemoteConfig`, đổi tham chiếu assembly bằng tên tương ứng (kể cả `.Editor`); tham chiếu bằng GUID giữ nguyên. `RemoteKeys`, `RemoteKey`, `RemoteValue<T>`, `RemoteConfigInit` và tên các kiểu khác giữ nguyên.
- Dev mở **Project Settings > RiseOn > Remote Config** hoặc menu **RiseOn > Remote Config**; Firebase giữ cài đặt app, App Check và truy cập console dùng chung.
- Dev giữ asset settings cùng `.meta`: GUID script và tên resource không đổi. Dev cập nhật chuỗi kiểu có assembly/namespace cũ trong asset, prefab, scene hoặc cấu hình `SerializeReference` sang `RiseOn.RemoteConfig`; pack không cung cấp shim hay MovedFrom.
- Dev dùng Firebase Core 4.0.1 và Utils 4.1.0 từ registry. Người bảo trì dựng generator bằng SDK 8.0.408, lock NuGet và kiểm DLL khớp nguồn trên CI.

