# SuperMarket Mini - Dự án Quản lý Siêu thị Mini

Dự án Website **SuperMarket Mini**! Đây là một dự án quản lý siêu thị đơn giản, làm quen với cách xây dựng và kết nối giữa giao diện Web (Frontend) và hệ thống xử lý dữ liệu bên dưới (Backend API).

---

## 1. Giới thiệu dự án

Dự án này giúp quản lý các hoạt động cơ bản hàng ngày của một siêu thị mini, bao gồm các tính năng chính:
* **Đăng nhập và phân quyền:** Đăng nhập hệ thống và phân chia chức năng theo các vai trò như Quản trị viên (Admin), Quản lý kho, Nhân viên bán hàng.
* **Quản lý thông tin:** Thêm, sửa, xóa sản phẩm, danh mục hàng hóa, nhà cung cấp và thông tin khách hàng.
* **Quản lý kho:** Theo dõi số lượng hàng hóa còn lại trong kho (tồn kho).
* **Bán hàng tại quầy (POS):** Giao diện tính tiền nhanh, tạo hóa đơn và thanh toán qua mã QR.
* **Lịch sử & Báo cáo:** Xem nhật ký hoạt động hệ thống và xem báo cáo doanh thu bán hàng.

---

## 2. Công nghệ sử dụng

Để dự án chạy được, chúng ta sử dụng các công nghệ rất phổ biến và dễ tiếp cận:
* **Giao diện (Frontend):** Sử dụng các file HTML, CSS và JavaScript thuần (không sử dụng các thư viện hay framework phức tạp như React/Angular), giúp bạn dễ dàng đọc hiểu và chỉnh sửa giao diện nhanh chóng.
* **Hệ thống xử lý (Backend):** Sử dụng ngôn ngữ C# trên nền tảng .NET 8 (ASP.NET Core Web API). Đây là nơi nhận dữ liệu, thực hiện các tính toán logic và trả kết quả về cho giao diện.
* **Cơ sở dữ liệu (Database):** Sử dụng SQL Server để lưu trữ toàn bộ thông tin của siêu thị (thông tin sản phẩm, tài khoản khách hàng, hóa đơn...).

---

## 3. Cấu trúc thư mục dự án

Dự án được chia làm 2 phần riêng biệt như sau:

```text
Maketweb/
├── frontend/                                  # Phần giao diện hiển thị cho người dùng
│   ├── index.html                             # Trang đăng nhập (chạy đầu tiên khi mở web)
│   ├── dashboard.html                         # Trang quản lý chính sau khi đăng nhập thành công
│   ├── pages/                                 # Chứa giao diện các trang chức năng (sản phẩm, hóa đơn, kho...)
│   ├── js/                                    # Mã xử lý gửi/nhận dữ liệu từ giao diện lên Backend
│   └── assets/                                # Các file trang trí giao diện (hình ảnh, màu sắc, font chữ)
│
└── SuperMarketWeb/                            # Phần xử lý dữ liệu bên dưới (Backend C#)
    └── SuperMarketMini/                       # Thư mục chính chứa mã nguồn
        ├── Controllers/                       # Nơi định nghĩa các cổng kết nối API (cổng đăng nhập, lấy danh sách sản phẩm...)
        ├── Services/                          # Nơi thực hiện các tính toán logic và xử lý nghiệp vụ
        ├── Models/                            # Cấu trúc của các bảng dữ liệu (Bảng Sản phẩm, Bảng Hóa đơn...)
        ├── Data/                              # Nơi kết nối và tự động khởi tạo dữ liệu mẫu ban đầu
        ├── appsettings.json                   # File cấu hình của dự án (chứa địa chỉ kết nối Database SQL Server)
        └── SuperMarketMini.sln                # File chạy dự án bằng Visual Studio
```

---

## 4. Hướng dẫn cài đặt và chạy dự án (Từng bước chi tiết)

### Bước 1: Chuẩn bị công cụ trên máy tính
Hãy đảm bảo máy tính của bạn đã cài sẵn các công cụ sau:
1. **.NET SDK 8.0** hoặc phiên bản mới hơn.
2. **SQL Server** (khuyến nghị dùng phiên bản miễn phí SQL Server Express).
3. Phần mềm viết code: **Visual Studio 2022** hoặc **VS Code**.

---

### Bước 2: Chạy phần xử lý Backend
1. Mở cửa sổ dòng lệnh (Terminal hoặc Command Prompt) tại thư mục `SuperMarketWeb/SuperMarketMini`.
2. Kiểm tra thông tin kết nối cơ sở dữ liệu trong file `appsettings.json` tại dòng:
   ```json
   "DefaultConnection": "Server=.\\SQLEXPRESS;Database=SupermarketDB;Trusted_Connection=True;TrustServerCertificate=True;"
   ```
   *Lưu ý:* Nếu SQL Server trên máy bạn có tên khác (ví dụ dùng LocalDB hoặc phiên bản SQL Server khác), hãy sửa lại cụm `Server=.\\SQLEXPRESS` cho đúng tên máy chủ của bạn.
3. Chạy lệnh sau để tải các thư viện cần thiết và khởi động hệ thống Backend:
   ```bash
   dotnet run
   ```
4. Khi chạy thành công, hệ thống sẽ tự động tạo cơ sở dữ liệu tên là `SupermarketDB` trên SQL Server của bạn và nạp sẵn một số dữ liệu mẫu (bạn không cần tạo bảng bằng tay).
5. Bạn có thể kiểm tra xem Backend đã hoạt động chưa bằng cách mở trình duyệt và truy cập:
   * **http://localhost:5071/swagger** (Đây là trang tài liệu hướng dẫn API, giúp bạn gọi thử các tính năng trực tiếp trên web mà không cần viết code).

---

### Bước 3: Chạy giao diện Frontend
Vì phần giao diện được xây dựng từ các file web tĩnh (HTML/JS), bạn có 3 cách để khởi động:

* **Cách 1: Sử dụng tiện ích Live Server trong VS Code (Khuyên dùng)**
  1. Mở thư mục `frontend` bằng công cụ **VS Code**.
  2. Bấm vào mục **Extensions** (biểu tượng hình vuông ở thanh bên trái), tìm và cài đặt extension tên là **Live Server**.
  3. Nhấn chuột phải vào file `index.html` chọn **Open with Live Server**.
  4. Hệ thống sẽ tự động mở trình duyệt và chạy trang đăng nhập tại địa chỉ dạng: `http://127.0.0.1:5500/index.html`.

* **Cách 2: Sử dụng dòng lệnh Python (Nếu máy đã cài sẵn Python)**
  1. Mở cửa sổ dòng lệnh tại thư mục `frontend`.
  2. Chạy lệnh:
     ```bash
     python -m http.server 3000
     ```
  3. Mở trình duyệt và truy cập: `http://localhost:3000/index.html`

* **Cách 3: Mở trực tiếp bằng trình duyệt**
  * Bạn chỉ cần nhấn đúp chuột vào file `frontend/index.html`. Trình duyệt của bạn sẽ tự động mở trang web lên. Tuy nhiên, cách này đôi khi có thể bị lỗi chặn bảo mật của trình duyệt khi gửi dữ liệu lên Backend, nên hãy ưu tiên sử dụng Cách 1 hoặc Cách 2.

---

## 5. Tài khoản dùng thử (Demo)

Khi màn hình đăng nhập hiển thị, bạn hãy nhập tài khoản mặc định sau để vào hệ thống:
* **Tên đăng nhập (Username):** `admin`
* **Mật khẩu (Password):** `Admin@123`

---

## 6. Hướng dẫn kiểm tra thử API trên Swagger (Dành cho các bạn mới)

Trang Swagger hiển thị các cổng kết nối dữ liệu (API) của hệ thống. Để gọi thử các API yêu cầu quyền đăng nhập bảo mật, bạn làm theo các bước sau:

1. Tìm đến mục **Auth** trên trang Swagger, nhấn vào API `/api/Auth/login` (dùng để đăng nhập).
2. Nhấn nút **Try it out** ở góc phải, điền thông tin đăng nhập mẫu (`admin` và `Admin@123`) rồi nhấn nút **Execute** (Chạy).
3. Kéo xuống phần kết quả bên dưới (Response), tìm và sao chép (copy) đoạn mã ký tự dài trong phần `"token": "..."` (lưu ý không copy dấu ngoặc kép).
4. Kéo màn hình lên phía trên cùng bên phải, nhấn vào nút **Authorize** (biểu tượng hình chiếc khóa).
5. Nhập vào ô trống chữ `Bearer ` (có một dấu cách ở cuối) rồi dán đoạn mã token bạn vừa copy vào. Ví dụ: `Bearer eyJhbGciOiJIUzI1NiIsIn...`
6. Nhấn nút **Authorize** rồi nhấn **Close** để đóng cửa sổ. Bây giờ bạn đã có quyền bấm gọi thử tất cả các API khác trên trang Swagger!

---

## 7. Các lỗi thường gặp và cách khắc phục

* **Lỗi: Không kết nối được cơ sở dữ liệu (Database Connection Error)**
  * *Biểu hiện:* Chương trình Backend tắt ngay sau khi chạy lệnh `dotnet run`, hoặc báo lỗi đỏ liên quan đến SQL Server.
  * *Cách sửa:* Hãy chắc chắn rằng dịch vụ SQL Server (SQLEXPRESS) đang được bật trên máy tính của bạn. Mở file `appsettings.json` và kiểm tra lại dòng kết nối `DefaultConnection`. Nếu bạn cài SQL Server bản mặc định LocalDB của Microsoft, hãy thử sửa thành:
    `"Server=(localdb)\\mssqllocaldb;Database=SupermarketDB;Trusted_Connection=True;TrustServerCertificate=True;"`
* **Lỗi: Không tải được dữ liệu trên trang Web (Lỗi CORS)**
  * *Biểu hiện:* Đăng nhập thành công nhưng vào Dashboard không hiển thị thông tin sản phẩm, nhấn phím F12 thấy báo lỗi đỏ ghi là "CORS".
  * *Cách sửa:* Đảm bảo Backend đang được khởi động ổn định ở cổng `http://localhost:5071`. Bạn có thể kiểm tra cổng này trong file `frontend/js/core/config.js` tại dòng `API_BASE_URL`.

Chúc các bạn học tập và chạy thử dự án thành công!
