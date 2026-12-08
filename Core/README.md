# RiseOn Firebase

Dev cấu hình pack tại **Project Settings > RiseOn > Firebase** và cấu hình bước khởi động tại **RiseOn > Bootstrapper**.
Dev bấm **Create settings** để tạo asset; mở trang chỉ đọc trạng thái, không tạo asset.

## Mục lục

- [Yêu cầu](#yêu-cầu)
- [Cài đặt](#cài-đặt)
- [Tổng quan](#tổng-quan)
- [Hướng dẫn nhanh](#hướng-dẫn-nhanh)
- [Cài đặt của project](#cài-đặt-của-project)
- [Thành phần](#thành-phần)
- [Lịch sử thay đổi](#lịch-sử-thay-đổi)
- [Giấy phép](#giấy-phép)

## Yêu cầu

| Phụ thuộc | Version tối thiểu | Cách có | Dev dùng cho |
|---|---|---|---|
| Unity | 6000.3 | Dev cài qua Unity Hub | Dev mở và build project |
| Odin Inspector | Bản hỗ trợ Unity 6000.3 | Dev cài từ Asset Store | Dev dùng trang settings; thiếu Odin chỉ assembly Requirements báo lỗi |
| `com.google.firebase.app` | 13.17.0 | Package Manager tự lấy từ registry RiseOn | Dev khởi tạo app Firebase native |
| `com.riseon.utils` | 6.0.0 | Package Manager tự lấy từ registry RiseOn | Dev dùng controls và refactor trong Editor |
| `com.cysharp.unitask` | 2.5.11 | Package Manager tự lấy từ OpenUPM | Dev await API runtime của pack |
| `com.riseon.bootstrapper` | 4.0.0 | Package Manager tự lấy từ registry RiseOn | Dev điều phối Boot và recovery |

## Cài đặt

Dev cài Odin trước, rồi thêm các registry còn thiếu vào `Packages/manifest.json`.
Dev dùng scope rộng; scope `com.google.firebase` cụ thể hơn sẽ được ưu tiên so với `com.google`.

<!-- riseon:self-install -->
```json
{
  "scopedRegistries": [
    { "name": "RiseOn", "url": "https://upm.riseongamestudio.com", "scopes": ["com.riseon", "com.google.firebase"] },
    { "name": "OpenUPM", "url": "https://package.openupm.com", "scopes": ["com.cysharp", "com.google", "com.annulusgames"] }
  ],
  "dependencies": { "com.riseon.firebase": "6.0.0" }
}
```
<!-- /riseon:self-install -->

Dev dùng source local bằng `"com.riseon.firebase": "file:D:/path/to/Firebase/Core"`.
Dev cài qua Git URL vẫn khai đủ registry để Package Manager resolve dependency:

```text
https://github.com/riseongamestudio/Firebase.git?path=/Core
```

## Tổng quan

Dev để `FirebaseInit.Boot` được Bootstrapper phát hiện; step mặc định bật và chặn gameplay.
Tác giả adapter khai `Requires(FirebaseInit.Boot)`; native Firebase chỉ được dùng khi IsReady và không IsSimulated.
Dev chọn Editor simulation = Success để thử Boot không liên hệ Firebase; Failure để thử recovery, Native để dùng SDK thật với config của project.

## Hướng dẫn nhanh

```csharp
using RiseOn.Bootstrapper;
using RiseOn.Firebase;

var result = await FirebaseInit.Boot.WhenReady();
if (result.Outcome is BootOutcome.Succeeded && !FirebaseInit.IsSimulated) {
    await FirebaseInit.WaitUntilCompleteAsync();
    // Use a Firebase module here.
}
```

Dev đọc Failure.Domain/Code/Phase/Exception khi Failed; Bootstrapper cho người chơi Retry, không cung cấp Continue thiếu app Firebase.
Dev gọi WaitUntilCompleteAsync trước Boot nhận InvalidOperationException; attempt lỗi truyền FirebaseInitException thay vì chờ vô hạn.
Dev dùng WaitUntilFirstAttemptFinishedAsync sau khi Boot bắt đầu để quan sát lần đầu kết thúc; milestone này không chứng minh Firebase ready và không mở prerequisite.
Dev lấy lại `Boot.WhenReady()` sau Retry để quan sát attempt mới.

## Nền tảng khác

Dev build desktop/WebGL không bị validator cấu hình mobile chặn.
Dev chạy FirebaseInit.Boot trên player đó nhận NotApplicable, lý do hỗ trợ Android/iOS và đúng một log lỗi Firebase; IsReady là false, SDK native không được gọi.
Dev tắt step nhận Skipped từ Bootstrapper kèm lý do; adapter không coi bước bị tắt là native ready.

## Cài đặt của project

Dev bấm Create settings để lưu `Assets/RiseOn/Firebase/Resources/RiseOnFirebaseSettings.asset`.
Dev sửa settings để lưu ngay với Undo; trang không có buffer chờ Apply nên rời trang không cần hỏi.
Dev bấm Configure startup để sửa thứ tự, progress và recovery ở Bootstrapper.
Dev tải config Android/iOS từ Firebase console và đặt trong Assets; app ID phải khớp Player Settings, build Android/iOS báo lỗi rõ nếu thiếu hoặc xung đột.
Dev chọn Native khi thử với dịch vụ thật trong Editor; Success/Failure chỉ mô phỏng kết quả và không tạo app native.
Dev cấu hình Log level trước Boot; native step đặt App Check trước mọi Firebase call, kiểm Google Play services rồi tạo default app.

## App Check

Dev bật App Check khi cần, cài `com.google.firebase.app-check` cùng version 13.17.0 từ registry RiseOn và đăng ký app ở Firebase console.
Dev dùng App Attest trên iOS hoặc chọn DeviceCheck; App Attest dùng DeviceCheck trước iOS 14 theo SDK.
Dev dùng debug provider cho Development Build khi bật Debug in Dev Builds; Editor Native dùng debug provider và token riêng trong UserSettings.
Dev chỉ enforce App Check ở console khi build cấp token đã đến người chơi.
Dev giữ token và service account key ngoài repository và ngoài asset build.

## Truy cập console

Dev chọn Firebase CLI hoặc Service Account ở Console access khi dùng tool Pull/Push của Remote Config.
Dev cài `npm install -g firebase-tools` nếu chọn CLI, rồi bấm Sign in; dev bấm refresh để kiểm lại trạng thái.
Dev chọn key ngoài project nếu dùng Service Account; tool dùng quyền tài khoản đó để truy cập project.
Dev xem lỗi cấu hình/quyền trên trang Firebase và mở đúng nơi sửa qua nút tương ứng.

## Thành phần

| API | Dev dùng cho |
|---|---|
| FirebaseInit.Boot | Dev await outcome; tác giả adapter khai Requires |
| FirebaseInit.IsReady | Dev kiểm attempt đã sẵn sàng |
| FirebaseInit.IsSimulated | Dev phân biệt simulation với app Firebase native |
| FirebaseInit.IsSupported | Dev kiểm Editor/Android/iOS trước thao tác Firebase |
| FirebaseInit.WaitUntilCompleteAsync | Dev await attempt đã bắt đầu, nhận exception khi lỗi |

## Lịch sử thay đổi

Dev nâng cấp xem [CHANGELOG.md](CHANGELOG.md) và thực hiện các bước trong mục Unreleased.

## Profile khởi động

Dev cấu hình bật/tắt, chặn/nền, predecessor, weight, text, action lỗi và ngưỡng chậm trong **Project Settings > RiseOn > Bootstrapper**, theo từng profile. Pack chỉ khai `CreateDefaults()` và dependency bắt buộc; settings nghiệp vụ vẫn thuộc pack này.

Auto mặc định kích hoạt boot một lần từ scene đầu tiên (scene chưa gán dùng Default). Dev muốn kích hoạt chủ động tắt Auto và gọi `BootSdk.Start(BootProfiles.Gameplay)` sau khi Apply profile keys; hàm trả ngay cùng `BootRun` khi gọi lại cùng profile. Dev `await BootSdk.Completed` để chờ bước chặn hoặc gọi `WhenReady()` trên BootStep tương ứng của pack để đọc kết quả bước. Chờ trước kích hoạt hoặc bước bị tắt báo lỗi rõ; profile khác sau kích hoạt bị từ chối. Dev đọc Snapshot/Report để xem cả bước nền.

## Giấy phép

Dev phân phối xem giấy phép MIT trong [LICENSE.md](LICENSE.md).
