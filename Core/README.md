# RiseOn.Firebase

Khởi động Firebase cho cả game: áp cài đặt của project (App Check, log level),
kiểm tra Google Play services, tạo app mặc định. Pack tự chạy trước khi scene đầu
load, game không phải gọi gì. Package nào dùng Firebase thì
`await FirebaseInit.WaitUntilCompleteAsync()`.

Package `com.riseon.firebase`, namespace `RiseOn.Firebase`. Chạy trên Android, iOS
và trong Editor. Dev vẫn build được desktop/WebGL khi cài pack; Firebase báo
unsupported lúc khởi tạo, xem [Nền tảng khác](#nền-tảng-khác).

## Mục lục

- [Yêu cầu](#yêu-cầu)
- [Cài đặt](#cài-đặt)
- [Luồng](#luồng)
- [Dùng trong game](#dùng-trong-game)
- [Khi khởi động lỗi](#khi-khởi-động-lỗi)
- [Nền tảng khác](#nền-tảng-khác)
- [Cài đặt của project](#cài-đặt-của-project)
- [App Check](#app-check)
- [Truy cập console](#truy-cập-console)
- [Tổng quan](#tổng-quan)
- [Hướng dẫn nhanh](#hướng-dẫn-nhanh)
- [Thành phần](#thành-phần)
- [Lịch sử thay đổi](#lịch-sử-thay-đổi)
- [Giấy phép](#giấy-phép)

## Yêu cầu

| Phụ thuộc | Cách có | Dùng cho |
|---|---|---|
| Unity 6000.3 | | Bản đang dùng để phát triển |
| [Odin Inspector](https://odininspector.com) | Cài tay từ Asset Store | Các mục của trang cài đặt |
| `com.google.firebase.app` 13.17.0 | Tự cài theo `package.json`, từ registry RiseOn | Firebase SDK |
| `com.riseon.utils` 4.2.0 | Tự cài theo `package.json` | Các mục của trang cài đặt |
| `com.cysharp.unitask` 2.5.11 | Tự cài theo `package.json`, từ OpenUPM | Các hàm `async` |
| `com.google.firebase.app-check` | Registry RiseOn, cài khi dùng App Check (trang cài đặt có nút cài) | [App Check](#app-check) |
| `google-services.json`, `GoogleService-Info.plist` | Firebase console, Project settings > Your apps; đặt ở bất kỳ đâu trong `Assets` | Firebase biết project nào |
| [Firebase CLI](https://firebase.google.com/docs/cli) | `npm install -g firebase-tools` | Chỉ khi [truy cập console](#truy-cập-console) qua tài khoản Google |

"Tự cài" là Package Manager tự lấy theo version từ Unity Registry và các registry khai
trong manifest, cả khi cài pack bằng git URL. Odin không có trên UPM nên phải cài vào
project trước. Thiếu Odin thì project báo một lỗi từ `RiseOn.Firebase.Requirements`.

## Cài đặt

**Registry RiseOn** (khuyên dùng): thêm registry RiseOn với scope `com.riseon`,
`com.google.firebase`, và OpenUPM với scope `com.cysharp`, `com.google`, vào
`Packages/manifest.json`, rồi thêm package. Mục nào project đã có thì bỏ qua;
registry nào khai scope cụ thể hơn được ưu tiên, nên các gói `com.google.firebase`
lấy từ registry RiseOn dù OpenUPM khai `com.google`.

<!-- riseon:self-install -->
```json
{
  "scopedRegistries": [
    {
      "name": "RiseOn",
      "url": "https://upm.riseongamestudio.com",
      "scopes": ["com.riseon", "com.google.firebase"]
    },
    {
      "name": "OpenUPM",
      "url": "https://package.openupm.com",
      "scopes": ["com.cysharp", "com.google"]
    }
  ],
  "dependencies": {
    "com.riseon.firebase": "4.0.1"
  }
}
```
<!-- /riseon:self-install -->

**Git URL**: phụ thuộc vẫn lấy theo version từ registry, nên manifest cần đủ các
registry như ví dụ trên, vì SDK Firebase chỉ có trên registry RiseOn. Rồi
*Package Manager → + → Add package from git URL*:

```
https://github.com/riseongamestudio/Firebase.git?path=/Core
```

**Thư mục local**: `"com.riseon.firebase": "file:D:/path/to/Firebase/Core"`.

## Tổng quan

Dev cài Core để khởi động app Firebase mặc định, áp App Check và nhận lỗi khởi động tại một nơi trong game. Module Firebase chờ `FirebaseInit.WaitUntilCompleteAsync()` trước khi gọi SDK.

## Luồng

1. Trước khi scene đầu load, pack đọc cài đặt của project, đặt log level và
   App Check. App Check phải đặt trước mọi lệnh Firebase khác, nên chỉ pack
   làm việc này.
2. `FirebaseApp.CheckAndFixDependenciesAsync`: trên Android, kiểm tra Google
   Play services và hỏi người chơi cập nhật hoặc bật nếu module nào cần.
3. Tạo app mặc định từ file cấu hình, rồi hoàn thành task mà các bên đang chờ.

Bước nào lỗi thì luồng dừng lại chờ game cho thử lại, xem
[Khi khởi động lỗi](#khi-khởi-động-lỗi). Thử lại thì chạy lại từ bước 2, hoặc
từ bước 1 nếu chính bước 1 lỗi. Bản build không gặp lỗi thiếu file cấu hình hay
file làm cho app khác: build dừng trước khi ra bản. Play mode trong Editor không có
bước chặn đó; trang cài đặt báo đỏ lỗi này ở đầu trang.

## Hướng dẫn nhanh

<a id="dùng-trong-game"></a>

```csharp
using RiseOn.Firebase;

// Bên nào dùng Firebase thì chờ; xong rồi thì trả về ngay.
await FirebaseInit.WaitUntilCompleteAsync();
```

| API | Ý nghĩa |
|---|---|
| `WaitUntilCompleteAsync()` | Hoàn thành trên thread của Unity khi app mặc định của Firebase đã sẵn sàng; trên [nền tảng khác](#nền-tảng-khác) thì hoàn thành ngay mà không có app. Không bao giờ lỗi |
| `WaitUntilFirstAttemptFinishedAsync()` | Adapter chờ lần thử đầu kết thúc bằng thành công, lỗi hoặc unsupported; nhiều bên cùng chờ được, không lấy mất kết quả của game và không reset khi retry. API này không xác nhận Firebase sẵn sàng; SDK chưa trả lời thì task tiếp tục chờ |
| `IsSupported` | Firebase có chạy trên nền tảng này không: có trên Android, iOS và trong Editor |

Adapter cần giữ thứ tự khởi động trước Consent đăng ký
`FirebaseInit.WaitUntilFirstAttemptFinishedAsync` làm gate trước request. Khi lần
khởi tạo Firebase đầu trả lỗi rõ ràng, Consent được tiếp tục; game vẫn nhận
`FirebaseInitFailed`, còn Analytics.Firebase và Remote Config tiếp tục chờ readiness.
Dev gọi SDK kiểm `IsSupported` rồi chờ `WaitUntilCompleteAsync()`; dev không dùng
milestone này để gọi SDK. Mỗi launch, kể cả Play mode tắt domain reload, tạo
milestone mới.

## Khi khởi động lỗi

Game đã dùng Firebase thì không chạy tiếp khi thiếu nó: lỗi thì mọi bên đang chờ
`WaitUntilCompleteAsync()` đứng yên tới khi một lần thử lại thành công. Đúng một chỗ
trong game (thường là màn boot) lấy kết quả ra và cho thử lại:

```csharp
var result = await FirebaseInit.PopResultAsync();
while (result is FirebaseInitFailed failed) {
    // Báo người chơi cập nhật hoặc bật Google Play services, rồi kiểm tra lại.
    await updatePopup.ShowAsync();
    result = await failed.RetryAsync();
}
```

| API | Ý nghĩa |
|---|---|
| `PopResultAsync()` | Kết quả của lần chạy hiện tại: `FirebaseInitSucceeded`, `FirebaseInitFailed`, hoặc `FirebaseInitUnsupported` trên [nền tảng khác](#nền-tảng-khác). Mỗi lần chạy chỉ lấy ra được một lần; gọi lần thứ hai thì ném `InvalidOperationException`, để một lỗi không tới hai chỗ xử lý |
| `FirebaseInitFailed.Error` | `FirebaseInitException`; message ghi bước nào lỗi, và kết quả kiểm tra Google Play services khi kết quả đó khác `Available`; `InnerException` là lỗi gốc nếu có |
| `FirebaseInitFailed.RetryAsync()` | Kiểm tra lại (lại hỏi người chơi sửa Google Play services), trả kết quả mới cho chính bên gọi |

Mỗi `FirebaseInitFailed` chỉ thử lại được một lần. Game không lấy kết quả ra
thì mọi thứ dùng Firebase chờ mãi, lỗi chỉ hiện trong log.

Google Play services chỉ làm hỏng bước này khi game có module Firebase cần nó: với app,
Remote Config và App Check, một máy Android không có Google Play services (emulator AOSP
Android 15) vẫn ra `Available` và fetch được Remote Config. Bảng module nào cần Google
Play services nằm ở trang [Dependencies of Firebase Android SDKs on Google Play
services](https://firebase.google.com/docs/android/android-play-services). Lỗi lặp lại ở
mọi lần thử mà máy có Google Play services thì là lỗi của game (file cấu hình, module
Firebase): xem log `FirebaseInit` và `FirebaseInitFailed.Error`. Máy không có Google
Play services mà game dùng module cần nó thì game dừng ở màn boot trên máy đó; game phải
chạy được trên những máy như vậy thì chọn module theo bảng ở trang Firebase nói trên.

## Nền tảng khác

Dev build desktop/WebGL và các target ngoài Android/iOS vẫn giữ pack trong project;
prebuild bỏ qua file cấu hình mobile, vị trí asset cài đặt và SDK App Check trên các
target này. Editor vẫn dùng SDK desktop để thử tính năng trong Play mode.

Game chạy trên target unsupported nhận đúng một log lỗi từ Firebase lúc khởi tạo,
`FirebaseInitUnsupported` và cả hai task chờ hoàn thành; pack không đọc cấu hình
mobile hoặc gọi SDK. Dev kiểm `FirebaseInit.IsSupported` trước khi gọi SDK;
`WaitUntilCompleteAsync()` trên unsupported không có nghĩa đã có app mặc định.
Trên Android/iOS, prebuild vẫn chặn cấu hình sai và thiếu SDK App Check khi đã bật.
Trong Editor hoặc runtime mobile, lỗi App Check trả `FirebaseInitFailed`, giải
milestone lần đầu và giữ readiness chờ đến khi retry thành công.

## Cài đặt của project

Mở bằng menu **RiseOn > Firebase > Settings**, hoặc Edit > Project Settings >
RiseOn > Firebase. Lần mở đầu tạo
`Assets/RiseOn/Resources/RiseOnFirebaseSettings.asset`; pack đọc asset đó lúc
chạy, project chưa có asset thì dùng giá trị mặc định. Inspector của asset chỉ có
nút mở trang này. Asset nằm ngoài thư mục `Resources` thì game không đọc được và
chạy với giá trị mặc định: trang báo lỗi kèm nút **Move it** chuyển asset về
`Assets/RiseOn/Resources/`, và build Android/iOS dừng.

Đầu trang là hai file cấu hình, mỗi file một ô như ô object của Unity kèm project
Firebase file trỏ tới: bấm thì Project window chỉ tới file, bấm đúp thì mở file. Trang
báo lỗi khi thiếu file (nút **Open Firebase** mở console, trang Project settings của
project khi file nền tảng kia đã cho biết project), có hơn một file cùng tên trong
`Assets` (Firebase SDK tự chọn một file theo luật riêng), package name hoặc bundle id
trong file khác Player Settings (nút **Player Settings** mở trang Player), hoặc hai file
trỏ hai project khác nhau. Lỗi của nền tảng nào thì build cho nền tảng đó dừng.

| Mục | Ý nghĩa |
|---|---|
| Log Level | Mức log của Firebase SDK, mặc định `Info` như chính SDK |
| App Check, iOS Provider, Debug in Dev Builds, Editor Debug Token | [App Check](#app-check) |
| Console access | [Truy cập console](#truy-cập-console) |

## App Check

App Check chứng thực rằng request tới Firebase đến từ bản game thật. Bật mục
App Check thì pack đặt provider trước mọi lệnh Firebase:

| Nơi chạy | Provider |
|---|---|
| Editor | Debug |
| Development Build, khi bật Debug in Dev Builds | Debug |
| Android | Play Integrity |
| iOS | App Attest hoặc DeviceCheck, theo iOS Provider |

Dev bật App Check mà chưa cài `com.google.firebase.app-check` thì build Android/iOS dừng; đầu trang
cài đặt báo lỗi kèm nút **Install**. Trong Play mode, game nhận `FirebaseInitFailed`
và các module chờ Firebase tiếp tục chờ. Dev cài SDK hoặc tắt App Check nếu game
không dùng, rồi gọi retry từ kết quả lỗi hoặc chạy lại Play mode.

Debug token đăng ký trong Firebase console, mục App Check > Apps > Manage debug
tokens:

- Android, iOS: lần chạy đầu của mỗi máy, SDK tự tạo token và in ra log (logcat
  tag `DebugAppCheckProvider`, console Xcode dòng `App Check debug token`).
- Editor: SDK desktop không tự tạo token. Tạo token trong console rồi dán vào ô
  Editor Debug Token của trang cài đặt; ô này lưu trong `UserSettings/` của từng
  người, không vào git và không vào bản build.

Chọn App Attest thì bản build iOS có sẵn entitlement
`com.apple.developer.devicecheck.appattest-environment` (`production`), và máy
dưới iOS 14 (chưa có App Attest) dùng DeviceCheck, như cách Firebase hướng dẫn.
Pack ghi entitlement này sau mọi plugin khác; plugin nào đã đặt giá trị khác thì
build dừng và báo tên file.

Chỉ bật Enforce trong Firebase console khi phần lớn người chơi đã lên bản có App
Check: bản cũ không gửi token sẽ bị từ chối. Play Integrity cần Google Play
services, nên khi đã Enforce thì máy Android không có Google Play services cũng bị
từ chối.

## Truy cập console

Công cụ Editor cần vào project trên Firebase console (như Pull và Push của
[Remote Config](https://github.com/riseongamestudio/RemoteConfig/blob/main/README.md#kéo-và-đẩy-với-firebase-console)) dùng cách
chọn ở ô **Access**, mục **Console access** cuối trang Firebase. Project là project
trong file cấu hình. Lựa chọn lưu trong `UserSettings/` của từng người nên
không vào git:

| Cách | Cần gì | Ghi chú |
|---|---|---|
| Firebase CLI | Firebase CLI đã cài và đăng nhập (nút **Sign in** mở terminal chạy `firebase login --reauth`; đã đăng nhập thì nút thành **Switch account**) | Dùng tài khoản Google của người làm |
| Service Account | File key JSON: Firebase console > Project settings > Service accounts > Generate new private key | Gọi thẳng REST API. Để file ngoài project: file này có quyền admin, trang cảnh báo khi file nằm trong project |

File key của service account thuộc project khác project trong file cấu hình thì
trang cảnh báo.

## Thành phần

| Thành phần | Dành cho |
|---|---|
| [FirebaseInit](Runtime/FirebaseInit.cs) | Module chờ Firebase và game xử lý retry |
| [Kết quả khởi động](Runtime/FirebaseInitResult.cs) | Game phân biệt thành công, lỗi và unsupported |
| [FirebaseSettings](Runtime/FirebaseSettings.cs) | Dev cấu hình App Check và log level |

## Lịch sử thay đổi

Xem [CHANGELOG.md](CHANGELOG.md).

## Giấy phép

MIT, xem [LICENSE.md](LICENSE.md).