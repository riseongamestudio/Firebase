# RiseOn Remote Config

Dev cấu hình pack tại **Project Settings > RiseOn > RemoteConfig** và cấu hình bước khởi động tại **RiseOn > Bootstrap**.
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
| Unity | 6000.7.0f1 | Dev cài qua Unity Hub | Dev mở và build project |
| Odin Inspector | Bản hỗ trợ Unity 6000.7 | Dev cài từ Asset Store | Dev dùng trang settings; thiếu Odin chỉ assembly Requirements báo lỗi |
| `com.riseon.firebase` | 8.0.0 | Package Manager tự lấy từ registry RiseOn | Dev chạy Firebase trước Remote Config |
| `com.google.firebase.remote-config` | 13.17.0 | Package Manager tự lấy từ registry RiseOn | Dev fetch, activate và nghe cập nhật native |
| `com.cysharp.unitask` | 2.5.11 | Package Manager tự lấy từ OpenUPM | Dev await API runtime của pack |
| `com.riseon.bootstrap` | 6.0.2 | Package Manager tự lấy từ registry RiseOn | Dev điều phối Boot và recovery |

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
  "dependencies": { "com.riseon.firebase.remoteconfig": "4.0.3" }
}
```
<!-- /riseon:self-install -->

Dev dùng source local bằng `"com.riseon.firebase.remoteconfig": "file:D:/path/to/RemoteConfig"`.
Dev cài qua Git URL vẫn khai đủ registry để Package Manager resolve dependency:

```text
https://github.com/riseongamestudio/RemoteConfig.git
```

## Tổng quan

Dev khai tham số có kiểu trong Project Settings > RiseOn > RemoteConfig và đọc qua RemoteKeys hoặc RemoteKey.Get<T>().
Dev để `RemoteConfigInit.Boot` được Bootstrap phát hiện; step mặc định chặn gameplay và khai prerequisite thật `Requires(FirebaseInit.Boot)`.
Dev chọn Editor simulation = Success để dùng default trong app, Failure để thử recovery, Native để fetch bằng SDK thật; Native yêu cầu Firebase cũng chọn Native.

## Hướng dẫn nhanh

1. Dev bấm Create settings, thêm tham số, điền Key/Type/Default/Live/Description.
2. Dev bấm Apply generated keys để sinh enum RemoteKey và property RemoteKeys.
3. Dev await outcome của RemoteConfigInit.Boot trước khi đọc key.

```csharp
using RiseOn.Bootstrap;
using RiseOn.RemoteConfig;

var result = await RemoteConfigInit.Boot.WhenReady();
if (result.Outcome is BootOutcome.Succeeded or BootOutcome.Degraded) {
    int coins = RemoteKeys.coins;
    RemoteKeys.coins.Changed += value => UpdateCoins(value);
}
```

Dev tạo key `coins` kiểu Int để dùng ví dụ này; key có kiểu sai nhận InvalidCastException và key đã xóa nhận KeyNotFoundException.
Dev đọc key trước ready nhận InvalidOperationException; dev await WaitUntilCompleteAsync trước Boot cũng nhận lỗi rõ.

## Cài đặt của project

Dev bấm Create settings để lưu `Assets/RiseOn/RemoteConfig/Resources/RiseOnRemoteConfigSettings.asset`.
Dev sửa Fetch, Boot, default và Live để lưu asset với Undo; thay đổi định nghĩa key cần Apply generated keys.
Dev bấm Apply generated keys để ghi `Assets/RiseOn/RemoteConfig/Generated/Keys.RiseOnRemoteConfigGenerator.additionalfile`; Unity recompiles enum và property.
Dev đổi tên key thì bấm Preview renames, kiểm danh sách scripts và bấm Refactor RemoteKey/RemoteKeys trước Apply generated keys.
Dev bấm Revert parameter edits để phục hồi snapshot tham số gồm default/Live; Fetch, Boot và scripts đã Refactor giữ nguyên.
Dev rời trang có key chưa Apply sẽ chọn Apply generated keys hoặc Discard parameter edits trong hộp Unapplied Remote Config keys.
Dev gặp tham số sai kiểu phải sửa trước Apply; khi có snapshot hợp lệ, dev vẫn có thể Discard parameter edits.
Dev thấy thông báo thiếu snapshot khi máy chưa giữ bản khớp file sinh; tool giữ edits thay vì hứa Discard dữ liệu không có bản phục hồi.
Dev sửa scripts đã Refactor qua source control nếu muốn hoàn tác; Undo asset không hoàn tác source refactor.
Dev xóa key đang dùng phải kiểm danh sách usages trước khi xác nhận.

## Luồng khi mở game

Dev dùng WaitForFetch khi gameplay cần giá trị mới: step đặt default/settings, fetch rồi activate trước khi ready.
Dev dùng NextLaunch để activate cache lần mở trước và fetch nền cho lần sau; lỗi fetch nền ghi cảnh báo và không giả thành fetch thành công.
Dev chọn timeout 3 giây, production interval 720 phút, development interval 0 theo mặc định hiện tại; xem [loading strategies](https://firebase.google.com/docs/remote-config/loading) và [hướng dẫn Unity](https://firebase.google.com/docs/remote-config/unity/get-started).
Dev bật Live cho tham số cần theo cập nhật; batch sai kiểu giữ toàn bộ giá trị trước đó và báo lỗi.

## Khi fetch lỗi

| Outcome | Dev xử lý |
|---|---|
| Succeeded | Dev dùng giá trị launch; Source phân biệt Editor simulation và Firebase SDK |
| Failed | Dev đọc Failure.Exception và code/phase trong report; người chơi chọn Retry hoặc Continue qua Bootstrap |
| Degraded | Dev biết người chơi đã chọn Continue với cache hợp lệ và default cho key thiếu/sai kiểu |
| NotApplicable | Dev dùng default trong app trên desktop/WebGL; mỗi pack ghi một lỗi lúc Boot và không gọi Firebase native |
| Skipped | Dev đọc lý do step bị tắt từ Bootstrap; không coi pack ready |

Dev sửa default không hợp lệ trước khi tiếp tục; Continue không che lỗi activate cache hoặc default sai kiểu.
Dev await WaitUntilCompleteAsync sau attempt thất bại nhận exception; sau Continue thành công dev đọc giá trị đã được chọn.
Dev build desktop/WebGL không bị prebuild mobile chặn; native readiness vẫn false dù các key giữ default.

## Kéo và đẩy với Firebase console

Dev chọn project và quyền Console access ở trang Firebase trước khi Pull/Push; công cụ chỉ truy cập khi dev bấm thao tác.
Dev dùng Pull để xem khác biệt và chọn tham số lấy từ console vào asset; sau đó Apply generated keys nếu định nghĩa key thay đổi.
Dev dùng Push để xem khác biệt và chọn tham số đăng lên console; xác nhận chỉ áp dụng template đã chọn.
Dev dùng Service Account để Validate mà không đăng và phát hiện ETag conflict; dev refresh khi có người đăng xen giữa.
Dev dùng CLI cần biết CLI đăng đè template mới nhất và không có bước Validate riêng.
Dev giữ key ngoài project và không commit credential.

## Thành phần

| API | Dev dùng cho |
|---|---|
| RemoteConfigInit.Boot | Dev await outcome; Bootstrap giữ dependency Firebase |
| RemoteKeys / RemoteKey | Dev truy cập key được sinh có kiểu |
| RemoteValue<T> | Dev đọc Value/DefaultValue và nghe Changed |
| RemoteConfigInit.IsReady / IsSimulated | Dev phân biệt ready và simulation |

Người bảo trì kiểm bản này cùng Core 8.0.0 và Bootstrap 6.0.2 từ registry RiseOn. Người viết test dùng assembly `RiseOn.Core.TestSupport` để bảo vệ file/meta và dọn folder do test tạo.

## Lịch sử thay đổi

Dev nâng cấp xem [CHANGELOG.md](CHANGELOG.md) và thực hiện các bước trong mục Unreleased.

## Profile khởi động

Dev cấu hình bật/tắt, chặn/nền, predecessor, weight, text, action lỗi và ngưỡng chậm trong **Project Settings > RiseOn > Bootstrap**, theo từng profile. Pack chỉ khai `CreateDefaults()` và dependency bắt buộc; settings nghiệp vụ vẫn thuộc pack này.

Auto mặc định kích hoạt boot một lần từ scene đầu tiên (scene chưa gán dùng Default). Dev muốn kích hoạt chủ động tắt Auto và gọi `BootSdk.Start(BootProfiles.Gameplay)` sau khi Apply profile keys; hàm trả ngay cùng `BootRun` khi gọi lại cùng profile. Dev `await BootSdk.Completed` để chờ bước chặn hoặc gọi `WhenReady()` trên BootStep tương ứng của pack để đọc kết quả bước. Chờ trước kích hoạt hoặc bước bị tắt báo lỗi rõ; profile khác sau kích hoạt bị từ chối. Dev đọc Snapshot/Report để xem cả bước nền.

## Giấy phép

Dev phân phối xem giấy phép MIT trong [LICENSE.md](LICENSE.md).



