# SuperMarket Mini

SuperMarket Mini là một hệ thống quản lý siêu thị bán hàng đơn giản, bao gồm frontend web và backend API cho các chức năng như đăng nhập, quản lý sản phẩm, tồn kho, khách hàng, nhà cung cấp, hóa đơn, bán hàng POS, báo cáo và phân quyền người dùng.

## 1. Tổng quan

- Frontend: HTML, CSS, JavaScript (giao diện web tĩnh)
- Backend: ASP.NET Core Web API (.NET 8)
- Cơ sở dữ liệu: SQL Server
- Xác thực: JWT
- Tài liệu API: Swagger / OpenAPI

## 2. Tính năng chính

- Đăng nhập và phân quyền người dùng
- Quản lý danh mục, sản phẩm, nhà cung cấp, khách hàng
- Quản lý kho và tồn kho
- Chức năng bán hàng POS
- Quản lý hóa đơn và đơn đặt hàng
- Nhật ký hoạt động và báo cáo
- QR code / barcode liên quan đến sản phẩm và kho

## 3. Cấu trúc thư mục

```text
Maketweb/
├── frontend/                                  # Giao diện người dùng
│   ├── assets/                                # Tài nguyên chung của UI
│   │   ├── css/                               # File stylesheet: main.css, dashboard.css, pos.css
│   │   └── js/                                # File JS chung cho frontend
│   ├── js/                                    # Logic frontend theo module
│   │   ├── api/                               # Gọi API backend
│   │   ├── components/                        # Header, sidebar, các component UI
│   │   ├── core/                              # Cấu hình chung, auth, routing logic
│   │   ├── pages/                             # Logic cho từng chức năng: users, products, inventory, invoices,...
│   │   └── utils.js                           # Hàm tiện ích chung
│   ├── pages/                                 # Các trang HTML theo module
│   │   ├── categories/                        # Trang danh mục
│   │   ├── customers/                         # Trang khách hàng
│   │   ├── inventory/                         # Trang kho
│   │   ├── invoices/                          # Trang hóa đơn
│   │   ├── pos/                               # Trang bán hàng POS
│   │   ├── products/                          # Trang sản phẩm
│   │   ├── purchase-orders/                   # Trang đơn đặt hàng
│   │   ├── reports/                           # Trang báo cáo
│   │   ├── settings/                          # Trang cài đặt
│   │   ├── shifts/                            # Trang ca làm việc
│   │   ├── suppliers/                         # Trang nhà cung cấp
│   │   └── users/                             # Trang người dùng
│   ├── index.html                             # Trang đăng nhập
│   ├── dashboard.html                         # Trang dashboard chính
│   ├── dashboard-content.html                 # Nội dung dashboard
│   └── register.html                          # Trang đăng ký
│
└── SuperMarketWeb/                            # Backend ASP.NET Core
    └── SuperMarketMini/                       # Project chính
        ├── Controllers/                       # API controllers cho từng module
        ├── Data/                              # DbContext, database initializer, seed data
        ├── DTOs/                              # DTOs dùng cho request/response API
        ├── Models/                            # Entity models tương ứng database
        ├── Services/                          # Service layer chứa logic nghiệp vụ
        ├── Attributes/                        # Custom attributes cho auth/authorization
        ├── Properties/                        # Cấu hình chạy ứng dụng
        ├── appsettings.json                   # Cấu hình chung
        ├── appsettings.Development.json       # Cấu hình môi trường dev
        ├── Program.cs                         # Khởi tạo ứng dụng ASP.NET Core
        └── SuperMarketMini.csproj             # File project .NET
``` 

## 4. Backend: Cấu trúc và luồng hoạt động

Dự án backend nằm trong thư mục [SuperMarketWeb/SuperMarketMini](SuperMarketWeb/SuperMarketMini) và được xây dựng bằng ASP.NET Core Web API trên .NET 8.

### 4.1 Cấu trúc backend chi tiết

```text
SuperMarketWeb/SuperMarketMini/
├── Controllers/                     # Các API endpoint
│   ├── AuthController.cs           # Đăng nhập, xác thực, JWT
│   ├── UsersController.cs          # Quản lý người dùng
│   ├── ProductsController.cs       # CRUD sản phẩm
│   ├── CategoriesController.cs     # CRUD danh mục
│   ├── InventoryController.cs      # Quản lý kho và tồn kho
│   ├── InvoicesController.cs       # Quản lý hóa đơn
│   ├── POSController.cs            # Chức năng bán hàng POS
│   ├── PurchaseOrdersController.cs # Đơn đặt hàng
│   ├── SuppliersController.cs      # Quản lý nhà cung cấp
│   ├── CustomersController.cs      # Quản lý khách hàng
│   ├── ReportsController.cs        # Báo cáo
│   ├── ShiftsController.cs         # Ca làm việc
│   ├── AuditLogsController.cs      # Nhật ký hệ thống
│   └── PaymentAccountsController.cs
│
├── Services/                        # Logic nghiệp vụ
│   ├── JwtService.cs               # Tạo và validate JWT
│   ├── AuthService.cs              # Xử lý đăng nhập, phân quyền
│   ├── InventoryService.cs         # Cập nhật kho, tồn kho
│   ├── QRCodeService.cs            # Quản lý QR code
│   └── BarcodeValidator.cs         # Validate mã vạch
│
├── Models/                          # Các entity tương ứng bảng dữ liệu
│   ├── User.cs                     # Người dùng
│   ├── Product.cs                  # Sản phẩm
│   ├── Category.cs                 # Danh mục
│   ├── Inventory.cs                # Tồn kho
│   ├── Invoice.cs                  # Hóa đơn
│   ├── InvoiceItem.cs              # Chi tiết hóa đơn
│   ├── Supplier.cs                 # Nhà cung cấp
│   ├── Customer.cs                 # Khách hàng
│   └── AuditLog.cs                 # Nhật ký
│
├── DTOs/                            # Request/response model cho API
│   ├── Auth/                       # DTO cho xác thực
│   └── Inventory/                  # DTO cho kho
│
├── Data/                            # Database context và khởi tạo dữ liệu
│   ├── ApplicationDbContext.cs     # EF Core DbContext
│   └── DbInitializer.cs            # Seed dữ liệu ban đầu
│
├── Attributes/                      # Custom attribute xác thực phân quyền
│   ├── PermissionAuthorizeAttribute.cs
│   └── RoleAuthorizeAttribute.cs
│
├── Program.cs                       # Cấu hình DI, JWT, Swagger, CORS
├── appsettings.json                 # Cấu hình chung
├── appsettings.Development.json     # Cấu hình môi trường phát triển
└── SuperMarketMini.csproj           # File project .NET
```

### 4.2 Luồng xử lý request

1. Client gửi request từ frontend đến API endpoint trong Controllers.
2. Controller nhận request và gọi Service tương ứng để xử lý nghiệp vụ.
3. Service thao tác với Entity Framework Core thông qua DbContext.
4. Kết quả được trả về cho frontend dưới dạng JSON.

Ví dụ luồng đăng nhập:

- Frontend gọi endpoint `/api/Auth/login`
- `AuthController` nhận request
- `AuthService` xác thực username/password
- `JwtService` tạo access token JWT
- Frontend lưu token và dùng cho các request tiếp theo

### 4.3 Xác thực và phân quyền

Backend sử dụng JWT để xác thực người dùng.

- Token được tạo trong [SuperMarketWeb/SuperMarketMini/Services/JwtService.cs](SuperMarketWeb/SuperMarketMini/Services/JwtService.cs)
- Cấu hình JWT nằm trong [SuperMarketWeb/SuperMarketMini/Program.cs](SuperMarketWeb/SuperMarketMini/Program.cs)
- Các quyền/role được kiểm tra thông qua các attribute trong [SuperMarketWeb/SuperMarketMini/Attributes](SuperMarketWeb/SuperMarketMini/Attributes)

### 4.4 Database

Backend sử dụng Entity Framework Core với SQL Server.

- DbContext: [SuperMarketWeb/SuperMarketMini/Data/ApplicationDbContext.cs](SuperMarketWeb/SuperMarketMini/Data/ApplicationDbContext.cs)
- Khởi tạo dữ liệu mẫu: [SuperMarketWeb/SuperMarketMini/Data/DbInitializer.cs](SuperMarketWeb/SuperMarketMini/Data/DbInitializer.cs)
- Khi ứng dụng khởi động, database sẽ được tạo tự động nếu chưa tồn tại.

### 4.5 API documentation

API được tích hợp Swagger/OpenAPI.

- Khi chạy backend, truy cập: http://localhost:5071/swagger
- Swagger giúp bạn test trực tiếp các endpoint mà không cần Postman.

## 5. Yêu cầu hệ thống

- .NET SDK 8.0+
- SQL Server (khuyến nghị SQL Server Express)
- Visual Studio 2022 hoặc VS Code
- Trình duyệt hiện đại

## 6. Cài đặt và chạy dự án

### 6.1 Backend

1. Mở terminal tại thư mục:

```bash
cd SuperMarketWeb/SuperMarketMini
```

2. Khôi phục package:

```bash
dotnet restore
```

3. Kiểm tra cấu hình kết nối cơ sở dữ liệu trong:

- [SuperMarketWeb/SuperMarketMini/appsettings.json](SuperMarketWeb/SuperMarketMini/appsettings.json)
- [SuperMarketWeb/SuperMarketMini/appsettings.Development.json](SuperMarketWeb/SuperMarketMini/appsettings.Development.json)

Mặc định dự án đang dùng:

```json
"DefaultConnection": "Server=.\\SQLEXPRESS;Database=SupermarketDB;Trusted_Connection=True;TrustServerCertificate=True;"
```

Nếu máy bạn dùng SQL Server instance khác, hãy sửa chuỗi kết nối phù hợp.

4. Chạy backend:

```bash
dotnet run
```

Sau khi chạy, API sẽ mở tại:

- http://localhost:5071
- Swagger UI: http://localhost:5071/swagger

### 6.2 Frontend

Frontend là các file tĩnh nên bạn có thể mở trực tiếp file index bằng trình duyệt, hoặc chạy một máy chủ tĩnh.

Ví dụ dùng Python:

```bash
cd frontend
python -m http.server 3000
```

Sau đó mở:

- http://localhost:3000/index.html

Hoặc mở trực tiếp file:

```text
frontend/index.html
```

> Lưu ý: frontend đang gọi API backend tại `http://localhost:5071/api` như được cấu hình trong [frontend/js/core/config.js](frontend/js/core/config.js).

## 7. Tài khoản demo

Theo giao diện đăng nhập, dự án có tài khoản demo như sau:

- Admin: `admin / Admin@123`

## 8. API và Swagger

Sau khi backend chạy, bạn có thể xem và test API qua Swagger tại:

- http://localhost:5071/swagger

## 9. Ghi chú

- Dự án hiện đang dùng cơ chế tạo database tự động khi khởi động backend.
- Nếu gặp lỗi kết nối SQL Server, hãy kiểm tra lại SQL Server Express, instance tên `SQLEXPRESS` hoặc chỉnh sửa chuỗi kết nối trong file cấu hình.
- Nếu cần, bạn có thể mở project bằng Visual Studio và chạy solution [SuperMarketWeb/SuperMarketMini.sln](SuperMarketWeb/SuperMarketMini.sln).

## 10. Khởi động nhanh

Nếu bạn muốn chạy nhanh:

```bash
cd SuperMarketWeb/SuperMarketMini
dotnet run
```

Mở thêm một terminal:

```bash
cd frontend
python -m http.server 3000
```

Sau đó truy cập:

- Frontend: http://localhost:3000/index.html
- Backend API: http://localhost:5071
- Swagger: http://localhost:5071/swagger

- .NET SDK 8.0+
- SQL Server (khuyến nghị SQL Server Express)
- Visual Studio 2022 hoặc VS Code
- Trình duyệt hiện đại

## 5. Cài đặt và chạy dự án

### 5.1 Backend

1. Mở terminal tại thư mục:

```bash
cd SuperMarketWeb/SuperMarketMini
```

2. Khôi phục package:

```bash
dotnet restore
```

3. Kiểm tra cấu hình kết nối cơ sở dữ liệu trong:

- [SuperMarketWeb/SuperMarketMini/appsettings.json](SuperMarketWeb/SuperMarketMini/appsettings.json)
- [SuperMarketWeb/SuperMarketMini/appsettings.Development.json](SuperMarketWeb/SuperMarketMini/appsettings.Development.json)

Mặc định dự án đang dùng:

```json
"DefaultConnection": "Server=.\\SQLEXPRESS;Database=SupermarketDB;Trusted_Connection=True;TrustServerCertificate=True;"
```

Nếu máy bạn dùng SQL Server instance khác, hãy sửa chuỗi kết nối phù hợp.

4. Chạy backend:

```bash
dotnet run
```

Sau khi chạy, API sẽ mở tại:

- http://localhost:5071
- Swagger UI: http://localhost:5071/swagger

### 5.2 Frontend

Frontend là các file tĩnh nên bạn có thể mở trực tiếp file index bằng trình duyệt, hoặc chạy một máy chủ tĩnh.

Ví dụ dùng Python:

```bash
cd frontend
python -m http.server 3000
```

Sau đó mở:

- http://localhost:3000/index.html

Hoặc mở trực tiếp file:

```text
frontend/index.html
```

> Lưu ý: frontend đang gọi API backend tại `http://localhost:5071/api` như được cấu hình trong [frontend/js/core/config.js](frontend/js/core/config.js).

## 6. Tài khoản demo

Theo giao diện đăng nhập, dự án có tài khoản demo như sau:

- Admin: `admin / Admin@123`

## 7. API và Swagger

Sau khi backend chạy, bạn có thể xem và test API qua Swagger tại:

- http://localhost:5071/swagger

## 8. Ghi chú

- Dự án hiện đang dùng cơ chế tạo database tự động khi khởi động backend.
- Nếu gặp lỗi kết nối SQL Server, hãy kiểm tra lại SQL Server Express, instance tên `SQLEXPRESS` hoặc chỉnh sửa chuỗi kết nối trong file cấu hình.
- Nếu cần, bạn có thể mở project bằng Visual Studio và chạy solution [SuperMarketWeb/SuperMarketMini.sln](SuperMarketWeb/SuperMarketMini.sln).

## 9. Khởi động nhanh

Nếu bạn muốn chạy nhanh:

```bash
cd SuperMarketWeb/SuperMarketMini
dotnet run
```

Mở thêm một terminal:

```bash
cd frontend
python -m http.server 3000
```

Sau đó truy cập:

- Frontend: http://localhost:3000/index.html
- Backend API: http://localhost:5071
- Swagger: http://localhost:5071/swagger
