# Lịch sử thay đổi

Mọi thay đổi đáng kể của `com.riseon.firebase` được ghi ở đây. Định dạng theo
[Keep a Changelog](https://keepachangelog.com/vi/1.1.0/), đánh số theo
[Semantic Versioning](https://semver.org/lang/vi/).

## [Unreleased]

## [6.0.0] - 2026-12-08


### Thay đổi

- Dev cấu hình lịch boot theo profile của Bootstrapper 4.0.0; pack khai mặc định qua `CreateDefaults()` và giữ cấu hình nghiệp vụ riêng.
- Consumer nhận lỗi rõ khi chờ trước kích hoạt hoặc khi profile tắt step; dependency RiseOn khớp các version đã kiểm trong sandbox local.

## [5.0.1] - 2026-12-07

### Thay đổi

- Developer cài Bootstrapper 3.0.1 và Utils 5.1.3 theo bảng README. Developer mở trang Firebase ở cửa sổ hẹp thấy nhãn Google account rút bằng dấu ba chấm kèm tooltip như nhãn Debug in Dev Builds và tên file cấu hình.
- Developer có Boot Failed kèm Retry thấy lỗi khởi động đúng một lần; người gọi `WaitUntilCompleteAsync` vẫn nhận exception.

## [5.0.0] - 2026-12-06

- Dev cấu hình Error title / Error message trong Bootstrapper cho lỗi Firebase; báo cáo vẫn giữ lỗi SDK. Dev chỉnh Editor simulation trong mục Startup.
- Dev tích hợp dùng `FirebaseInit.Boot` qua Bootstrapper; step mặc định bật, chặn gameplay và báo outcome theo contract BootResult.
- Dev bỏ lời gọi PopResultAsync và các callback Retry/Continue của result; dev xử lý recovery qua Bootstrapper và lấy task WhenReady mới sau Retry.
- Dev cài Bootstrapper tối thiểu 3.0.0 và Utils tối thiểu 5.1.1; dev gọi API trước Boot nhận lỗi rõ thay vì chờ ngầm.
- Dev tạo settings tại `Assets/RiseOn/Firebase/Resources/`; dev chuyển asset cũ từ `Assets/RiseOn/Resources/` bằng Project window, giữ `.meta`, trước khi build mobile.
- Dev chọn Editor simulation Success/Failure/Native; dev chỉ gọi Firebase native khi IsReady và không IsSimulated. Người chơi gặp startup lỗi chỉ Retry qua Bootstrapper.
- Dev quan sát WaitUntilFirstAttemptFinishedAsync sau Boot mà không coi milestone là ready; desktop/WebGL nhận NotApplicable và không gọi native.
- Dev bấm Create settings để tạo asset; dev sửa field lưu ngay với Undo, rời trang không có edits chờ Apply.


## [4.1.0] - 2026-12-05

### Thêm API

- Adapter dùng `FirebaseInit.WaitUntilFirstAttemptFinishedAsync()` để chờ lần thử đầu kết thúc bằng thành công, lỗi rõ ràng hoặc unsupported; nhiều observer cùng chờ được, không lấy kết quả của game và retry không reset milestone. Mỗi launch tạo milestone mới, kể cả khi tắt domain reload.
- Dev nâng adapter có gate trước Consent sang milestone mới; dev giữ `WaitUntilCompleteAsync()` cùng `IsSupported` cho mọi lệnh SDK Firebase. Lỗi vẫn trả `FirebaseInitFailed` cho owner và chờ `RetryAsync()` thành công để giải readiness; SDK chưa phản hồi thì cả hai task tiếp tục chờ.

### Sửa lỗi

- Dev build desktop/WebGL vẫn cài Firebase mà không cần cấu hình mobile hoặc App Check; runtime báo một lỗi khởi tạo, trả `FirebaseInitUnsupported` và không gọi SDK. Build Android/iOS tiếp tục chặn cấu hình sai.
- Dev nâng dependency tối thiểu Utils lên 4.2.0 để dùng cùng bản công cụ Editor local hiện tại.

## [4.0.1] - 2026-12-05

### Phụ thuộc và tài liệu

- Dev cài Utils 4.1.0 từ registry cùng các pack trong đợt phát hành.
- Dev chuyển Remote Config sang package mới `com.riseon.remoteconfig` 1.0.0; README trỏ hướng dẫn hiện tại.

## [4.0.0] - 2026-12-05

### Thay đổi phá API — 4.0.0

- Dev dùng Remote Config cài pack riêng `com.riseon.remoteconfig` 5.0.0 và namespace `RiseOn.RemoteConfig`; Core cấp quyền truy cập công cụ console cho assembly Editor mới. Assembly `RiseOn.Firebase.RemoteConfig.Editor` không còn được cấp quyền.
- Dev đọc README của repo RemoteConfig để nâng dependency, namespace và chuỗi kiểu trong asset. Trang Firebase giữ cấu hình khởi tạo app, App Check và truy cập console dùng chung.

## [3.0.3] - 2026-12-04

### Bảo trì

- Người bảo trì đọc helper giải mã RSA ngay trong `ReadRsaPem`; cách đọc DER và chuẩn hóa các thành phần khóa giữ nguyên.
- Dev nâng dependency tối thiểu `com.riseon.utils` lên 4.0.1 để dùng cùng API công cụ Editor hiện tại; code gọi Firebase không cần đổi.

## [3.0.2] - 2026-12-03

### Sửa lỗi

- Dev mở Project Settings > RiseOn > Firebase trong cửa sổ hẹp thấy tên file cấu hình thu bằng dấu “…”; rê chuột lên nhãn để đọc đủ tên file. Cột icon, ô giá trị và thao tác bấm/bấm đúp giữ nguyên.

## [3.0.1] - 2026-12-03

### Sửa lỗi

- Dev gặp file cấu hình Firebase trùng hoặc khác project dùng **Select files** để chọn các file liên quan; lỗi không đọc được có **Open file** để mở đúng file. Trang cài đặt giữ các lỗi ở đầu trang và build tiếp tục chặn cấu hình sai.
- Dev bật App Check khi thiếu SDK nhận `FirebaseInitFailed`; các module tiếp tục chờ Firebase. Hướng dẫn yêu cầu cài SDK hoặc chủ động tắt App Check nếu không dùng, rồi thử lại.

## [3.0.0] - 2026-12-03

### Đồng bộ chung

- Người dùng mở tài liệu package anh em qua liên kết GitHub đầy đủ khi đọc README trong tarball cài độc lập.

- Người bảo trì dùng launcher, checklist và workflow lint/release cùng revision UPM có kiểm SHA/digest. Dev chạy `python tools/riseon.py check` theo CONTRIBUTING; repo nguồn giữ tooling ngoài archive package.

- Người dùng tra repository nguồn từ metadata package và cài đúng version của manifest trong ví dụ README. Người bảo trì kiểm bytes C# trong worktree, Git blob và archive trước khi phát hành; version giữ nguyên tới bước phát hành.

### Đổi

- Dev chỉ build player Android hoặc iOS; prebuild dừng target khác. Khi nâng cấp,
  dev gỡ Firebase và các package phụ thuộc khỏi project cần build WebGL/desktop.
- Dev dùng Utils từ 3.0.0 để nhận helper Editor đã sửa; version package giữ nguyên
  tới bước phát hành.

### Sửa

- App Check bật mà thiếu SDK làm attempt thất bại, không đánh dấu configured và
  không mở gate `WaitUntilCompleteAsync`; dev cài SDK rồi retry.
- Dev thấy cảnh báo truy cập console ở đầu trang cùng nút Browse. Các ô phụ thuộc
  Access và App Check thụt một mức. Editor truy cập field bằng `nameof`, giữ key serialize.
- Helper một nơi gọi nằm trong static local function của caller.
- Source `.cs` của package giữ BOM, CRLF và không newline cuối trong Git/archive;
  `.gitattributes` ngăn Git đổi bytes khi dev add file.

## [2.0.0] - 2026-11-28

### Thêm

- WebGL và bản build desktop: game build được mà không phải gỡ pack. Lúc build, pack ghi
  một cảnh báo thay vì dừng build; lúc chạy `FirebaseInit` ghi một lỗi rồi hoàn thành ngay,
  `PopResultAsync()` trả `FirebaseInitUnsupported`. Xem mục Nền tảng khác của README.
- `FirebaseInit.IsSupported`: Firebase có chạy trên nền tảng này không.

### Đổi

- `WaitUntilCompleteAsync()` trả `UniTask`, không còn trả `FirebaseApp`: API của pack
  không dùng kiểu của SDK Firebase, nên code game gọi pack compile được cả trên WebGL,
  nơi không có SDK đó. Trên Android, iOS, cần app thì dùng `FirebaseApp.DefaultInstance`
  sau khi chờ.

### Bỏ

- `FirebaseInitException.Status`. Message của lỗi vẫn ghi kết quả kiểm tra Google Play
  services.

## [1.0.4] - 2026-11-27

### Đổi

- Trang settings, mục **Config files**: mỗi dòng mang tên file
  (`google-services.json`, `GoogleService-Info.plist`) và icon nền tảng của Unity trước
  ô, thay cho chữ Android, iOS.
- Phụ thuộc `com.riseon.utils` 2.1.0.

## [1.0.3] - 2026-11-26

### Đổi

- Trang settings: mỗi file cấu hình là một ô như ô object của Unity, kèm project Firebase
  file trỏ tới; bấm thì Project window chỉ tới file, bấm đúp thì mở file. Hộp báo thiếu
  file có nút **Open Firebase** mở console (trang Project settings của project khi file
  nền tảng kia đã cho biết project); hộp báo file cho app id khác có nút **Player
  Settings**.
- Hộp báo App Check thiếu package lên đầu trang cùng các lỗi khác, thay vì nằm trong mục
  App Check đang gập.
- Mục App Check gập mở và sửa được cả khi chưa bật, để điền thiết lập trước khi bật.
- Dòng Google account: trong cửa sổ hẹp, tên tài khoản cắt bằng "…" trên một dòng (rê
  chuột để xem đủ) thay vì tràn khỏi dòng.
- Phụ thuộc RiseOn lên bản phát hành cùng đợt: `com.riseon.utils` 2.0.0.

## [1.0.2] - 2026-11-20

### Đổi

- Cần Unity 6000.3, bản đang dùng để phát triển, thay cho 6000.0 chưa từng được thử:
  `package.json` ghi `unity`, nên Package Manager không cài pack vào project Unity cũ
  hơn.
- Phụ thuộc RiseOn lên bản phát hành cùng đợt: `com.riseon.utils` 1.0.18.

## [1.0.1] - 2026-11-20

### Sửa

- Project chưa có Odin Inspector: mọi assembly của pack dùng Odin được bỏ qua, và chỉ còn một lỗi
  nói pack cần Odin; trước đó project báo thêm hàng loạt lỗi compile khó hiểu.

## [1.0.0] - 2026-11-20

Bản đầu tiên.