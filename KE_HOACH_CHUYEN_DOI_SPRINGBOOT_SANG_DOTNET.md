# Kế hoạch chuyển backend Spring Boot sang ASP.NET Core

## 1. Mục tiêu và nguyên tắc chuyển đổi

Mục tiêu là thay backend trong `cinema_ticket_booking_backend_spring` bằng ASP.NET Core Web API trong `cinema_ticket_booking_backend_dotnet`, tiếp tục dùng frontend React và cơ sở dữ liệu MySQL hiện tại. Khi hoàn thành, frontend phải hoạt động với backend mới mà không cần thay đổi contract API ngoài các sửa lỗi đã được thống nhất trước.

Nguyên tắc:

- Chuyển tương đương hành vi (behavior parity), không dịch từng class Java sang C# một cách máy móc.
- Giữ tiền tố API `/api`, đường dẫn, HTTP method, query parameter, JSON property và status code mà frontend đang dùng.
- Dùng schema MySQL hiện tại làm nguồn sự thật ở giai đoạn đầu; không để EF Core tự ý thay đổi production schema.
- Chuyển theo từng lát dọc chức năng và kiểm thử song song Spring/.NET.
- Tách rõ API, nghiệp vụ và truy cập dữ liệu để dễ kiểm thử, nhưng tránh kiến trúc quá phức tạp cho quy mô dự án.

## 2. Hiện trạng đã khảo sát

### 2.1. Thành phần hệ thống

- `cinema_ticket_booking_frontend`: React + TypeScript + Vite, gọi API qua Axios.
- `cinema_ticket_booking_backend_spring`: Java 21, Spring Boot 3.2.5, Spring MVC, Spring Data JPA, Spring Security, JWT, BCrypt, MySQL và SpringDoc.
- `databases/cinema_booking.sql`: schema và dữ liệu mẫu MySQL 8.
- `cinema_ticket_booking_backend_dotnet`: ASP.NET Core Web API `net11.0`, hiện chỉ có template WeatherForecast/OpenAPI.

Backend Spring có 9 controller, 10 repository, 8 service implementation, 12 entity và các DTO cho auth, booking, showtime, room, user và admin.

### 2.2. Miền nghiệp vụ chính

- Tài khoản, role `ADMIN`/`CUSTOMER`, trạng thái tài khoản và đổi mật khẩu.
- Phim: danh sách, chi tiết, đang chiếu, sắp chiếu, tìm kiếm, lọc và CRUD.
- Rạp, phòng và ghế; ghế của phòng được tạo theo sơ đồ hàng/cột.
- Suất chiếu: lọc theo ngày/phim, kiểm tra trùng lịch phòng dựa trên thời lượng phim.
- Đặt vé: tính giá, giữ ghế, thanh toán giả lập, lịch sử và hủy booking.
- Voucher: loại `PERCENT` hoặc giảm số tiền cố định, giới hạn đơn tối thiểu, mức giảm tối đa, thời gian hiệu lực, số lượt dùng và claim theo user.
- Booking `PENDING` quá 2 phút chuyển thành `CANCELLED`; ghế được giải phóng theo trạng thái booking.
- Thống kê admin: doanh thu, vé và các dữ liệu tổng quan.

### 2.3. Các bảng cần ánh xạ

Ánh xạ đầy đủ các bảng: `roles`, `users`, `movies`, `cinemas`, `rooms`, `seats`, `showtimes`, `bookings`, `booking_details`, `payments`, `vouchers`, `user_vouchers`.

Ràng buộc quan trọng nhất khi chuyển:

- `booking_details` có unique key `(showtime_id, seat_id)`.
- Quan hệ booking–detail–showtime–seat phải được ghi trong cùng transaction.
- Tiền dùng `decimal`, tuyệt đối không dùng `double`.
- `release_date` dùng `DateOnly`; các timestamp nghiệp vụ dùng `DateTime` với quy ước timezone được chốt rõ.
- Enum/string hiện có phải serialize đúng giá trị như `NOW_SHOWING`, `COMING_SOON`, `ENDED`, `PENDING`, `PAID`, `CANCELLED`.

## 3. Các quyết định phải chốt trước khi triển khai

1. **Phiên bản .NET**: project hiện nhắm `net11.0`. Nếu mục tiêu ưu tiên ổn định dài hạn, dùng .NET 10 LTS; nếu môi trường triển khai đã chuẩn hóa .NET 11 và chấp nhận STS thì giữ `net11.0`. Không trộn SDK giữa máy dev/CI/server; thêm `global.json` sau khi chốt.
2. **Tên database**: `application.yaml` dùng `database_cinema`, trong khi dump tạo `cinema_booking`. Chọn một tên duy nhất; kế hoạch này đề xuất `cinema_booking` theo file SQL.
3. **Chiến lược schema**: giai đoạn parity dùng database-first/scaffold hoặc cấu hình Fluent API khớp schema. Chỉ tạo EF migration baseline sau khi model khớp hoàn toàn.
4. **Timezone**: dữ liệu hiện được hiểu là giờ Việt Nam. Chọn một trong hai: lưu UTC và chuyển ở biên API (khuyến nghị dài hạn), hoặc giữ local Vietnam time để tương thích tuyệt đối trong lần chuyển đầu. Không đổi ngầm khi migrate.
5. **Security parity hay security hardening**: Spring hiện cho public khá rộng (`/bookings/**`, `/rooms/**`, một số `/admin/vouchers/**` và admin bookings). Để so sánh parity, tái tạo hành vi trước; sau đó có phase riêng siết `[Authorize]`, không âm thầm làm frontend hỏng.
6. **JSON contract**: chốt camelCase, định dạng ngày giờ và cách biểu diễn enum bằng contract tests lấy từ response Spring thật.

## 4. Kiến trúc .NET đề xuất

Giữ solution gọn với bốn project:

```text
CinemaBooking.slnx
├── src/
│   ├── CinemaBooking.Api/             # Controllers, middleware, auth config, OpenAPI
│   ├── CinemaBooking.Application/     # DTO, interfaces, validation, use cases/services
│   ├── CinemaBooking.Domain/          # Entities, enums, quy tắc miền thuần C#
│   └── CinemaBooking.Infrastructure/  # EF Core, repositories, JWT, background jobs
└── tests/
    ├── CinemaBooking.UnitTests/
    └── CinemaBooking.IntegrationTests/
```

Với phạm vi đồ án nhỏ, có thể dùng ba project bằng cách gộp Domain vào Application. Không nên giữ toàn bộ controller/entity/DbContext trong một project API.

Thư viện dự kiến:

- `Pomelo.EntityFrameworkCore.MySql` cho MySQL/EF Core (chọn bản tương thích Target Framework).
- `Microsoft.AspNetCore.Authentication.JwtBearer` cho JWT Bearer.
- `BCrypt.Net-Next` để kiểm tra và tạo hash tương thích BCrypt hiện có.
- OpenAPI tích hợp ASP.NET Core; giữ Swagger UI.
- `FluentValidation.AspNetCore` là tùy chọn; DataAnnotations đủ nếu validation đơn giản.
- `Microsoft.AspNetCore.Mvc.Testing` + test framework (xUnit/NUnit) cho integration test.
- Không cần AutoMapper ở giai đoạn đầu; mapping tường minh giúp kiểm soát contract.

## 5. Bản đồ Spring Boot sang ASP.NET Core

| Spring Boot | ASP.NET Core |
|---|---|
| `@RestController`, `@RequestMapping` | `[ApiController]`, `[Route]`, `ControllerBase` |
| `@Service` | service interface/implementation đăng ký DI |
| Spring Data `JpaRepository` | `DbContext`, `DbSet<T>`, LINQ; repository chỉ khi thực sự có giá trị |
| JPA entity/annotation | POCO entity + EF Core Fluent API |
| `@Transactional` | `DbContext.Database.BeginTransactionAsync()`/execution strategy |
| Spring Security filter | JWT Bearer middleware |
| `@PreAuthorize`/route rules | `[Authorize]`, `[AllowAnonymous]`, role/policy |
| `PasswordEncoder` BCrypt | `BCrypt.Net.BCrypt` |
| `JwtUtils` | `IJwtTokenService` + `TokenValidationParameters` |
| `@ControllerAdvice`/runtime error | exception middleware + `ProblemDetails` hoặc compatibility error DTO |
| `@Scheduled` | `BackgroundService`/`PeriodicTimer` |
| `application.yaml` | `appsettings*.json`, environment variables, User Secrets |
| SpringDoc | ASP.NET OpenAPI/Swagger UI |

## 6. Contract API phải bảo toàn

Tất cả route bên dưới có tiền tố `/api`.

### Auth và user

- `POST /auth/register`
- `POST /auth/login`
- `GET /users/me`
- `PUT /users/me`
- `PUT /users/me/change-password`
- `GET /users/me/bookings?email=...`
- `GET /users/me/vouchers`

### Movies, cinemas, rooms, showtimes

- `GET /movies`, `GET /movies/{id}`
- `GET /movies/now-showing`, `GET /movies/coming-soon`
- `GET /movies/{movieId}/showtimes`
- `GET /movies/search`, `GET /movies/filter`
- Các route CRUD `/movies` hiện có cần giữ trong phase parity, sau đó thống nhất chỉ dùng `/admin/movies`.
- `GET /cinemas`, `GET /cinemas/{id}`
- `GET /rooms/allrooms`, `GET /rooms/cinema/{cinemaId}`, `GET /rooms/{id}` và CRUD rooms hiện có.
- `GET /showtimes`, `GET /showtimes/{id}`, `GET /showtimes/{id}/seats`.

### Booking và voucher

- `POST /bookings/calculate-price`
- `POST /bookings/hold`
- `POST /bookings/{id}/pay`
- `GET /bookings/{id}`
- `DELETE /bookings/{id}`
- `GET /vouchers/all`, `GET /vouchers`
- CRUD `/vouchers` và `POST /vouchers/claim`.

### Admin

- `GET /admin/stats`, `GET /admin/bookings`, `GET /admin/customers`, `GET /admin/users`
- `PUT/DELETE /admin/users/{id}`
- `PUT /admin/users/{id}/role`
- `PUT /admin/user/{id}/status` (giữ route số ít để tương thích, có thể deprecate sau)
- CRUD `/admin/showtimes`, `/admin/movies`, `/admin/rooms`, `/admin/cinemas`, `/admin/vouchers` theo controller hiện tại.

Với từng endpoint, tạo bảng contract chi tiết trước khi code: request body, query/path parameters, response JSON mẫu, status thành công, status lỗi, public/authorized/role. Thu response thật từ Spring bằng smoke test và dùng làm golden samples.

## 7. Kế hoạch triển khai theo giai đoạn

### Giai đoạn 0 — Đóng băng hành vi hiện tại

1. Chạy MySQL từ `databases/cinema_booking.sql` trên database test riêng.
2. Chạy backend Spring và frontend; ghi lại các luồng đang hoạt động.
3. Export OpenAPI và tạo collection HTTP/Postman cho toàn bộ endpoint.
4. Lưu JSON mẫu của các response quan trọng: login, movie, showtime seats, price, hold, pay, history và admin stats.
5. Ghi nhận lỗi hiện tại thay vì vô tình coi chúng là yêu cầu mới.

**Đầu ra:** API inventory, golden JSON, bộ smoke test và danh sách hành vi cần giữ/sửa.

### Giai đoạn 1 — Dựng solution và nền tảng API

1. Xóa WeatherForecast template sau khi solution mới build được.
2. Tạo project Application, Domain, Infrastructure và hai project test.
3. Cấu hình project references và DI extension methods.
4. Cấu hình controller route dùng `/api/[controller]` hoặc global path base nhất quán.
5. Cấu hình camelCase, string enum, validation response và tránh reference loop bằng DTO (không trả thẳng graph entity).
6. Cấu hình CORS cho URL frontend qua config, không hard-code.
7. Cấu hình OpenAPI, health endpoint và structured logging.
8. Chuyển connection string/JWT secret khỏi source code sang User Secrets hoặc environment variables; commit file mẫu không chứa secret.

**Tiêu chí xong:** `dotnet build` và test skeleton chạy; `/health` và Swagger hoạt động; không còn controller mẫu.

### Giai đoạn 2 — EF Core và mô hình dữ liệu

1. Tạo 12 entity C# và enum/domain constants.
2. Tạo `CinemaBookingDbContext` và Fluent API cho tên bảng/cột, độ dài, decimal precision, enum conversion, default value, index và foreign key.
3. Đặc biệt cấu hình unique index booking detail `(ShowtimeId, SeatId)` và các quan hệ nullable như voucher của booking.
4. Đối chiếu EF model với toàn bộ DDL; không bật auto-migrate ở startup.
5. Tạo baseline migration hoặc tài liệu scaffold sau khi xác nhận model không sinh diff phá schema.
6. Viết integration test đọc database mẫu và kiểm tra quan hệ/navigation cần dùng.

**Tiêu chí xong:** kết nối được MySQL dump, đọc đúng dữ liệu hiện hữu, decimal/date/enum không lệch và không thay đổi schema ngoài ý muốn.

### Giai đoạn 3 — Authentication và authorization

1. Tạo DTO register/login/JWT response đúng JSON Spring.
2. Implement register: normalize/kiểm tra email, tạo role mặc định, BCrypt hash, transaction.
3. Implement login: kiểm tra user, trạng thái `LOCKED`, BCrypt hash và phát JWT.
4. Để tương thích token cũ nếu cần chạy song song, cấu hình HS512, cùng issuer/audience policy và secret; nếu không cần tương thích thì phát token mới an toàn hơn và bắt đăng nhập lại.
5. Cấu hình `ClaimTypes.Name`/email và role claim để `[Authorize(Roles = "ADMIN")]` hoạt động.
6. Ánh xạ chính xác public routes và protected routes hiện tại; sau parity tạo ticket siết quyền.
7. Viết test 401, 403, token hết hạn, user bị khóa, role admin/customer.

**Tiêu chí xong:** frontend đăng ký/đăng nhập được; interceptor gửi Bearer token; trang admin phân quyền đúng.

### Giai đoạn 4 — Chuyển các module đọc/CRUD ít rủi ro

Thứ tự đề xuất: Cinema → Movie → Room/Seat → Showtime → User/Admin User → Voucher.

Với mỗi module:

1. Chuyển DTO và validation.
2. Chuyển LINQ query tương ứng repository method.
3. Chuyển service rule và controller route.
4. Dùng `AsNoTracking()` cho query chỉ đọc; projection thẳng sang DTO.
5. Viết unit test rule và integration test endpoint.
6. So sánh status/JSON .NET với golden response Spring.

Rule quan trọng:

- Movie search phải tương đương `ContainingIgnoreCase`.
- Showtime chỉ trả suất tương lai khi endpoint hiện tại yêu cầu.
- Tạo/sửa showtime phải kiểm tra khoảng `[start, start + duration)` không giao với suất khác cùng phòng.
- Tạo seat phải ngăn tạo trùng seat number trong cùng room; không dựa duy nhất vào prefix `V` nếu schema có loại ghế riêng.
- Xóa dữ liệu có foreign key phải trả lỗi nghiệp vụ rõ thay vì lỗi MySQL thô.

### Giai đoạn 5 — Chuyển booking, thanh toán và voucher

Đây là giai đoạn rủi ro cao nhất và phải làm sau khi các module nền ổn định.

#### Tính giá

- Xác thực showtime, danh sách ghế không rỗng và không trùng ID.
- Xác nhận mọi ghế thuộc đúng room của showtime.
- Tính `subtotal = showtime.price × seatCount` bằng `decimal`.
- Voucher phải active, trong thời gian hiệu lực, đạt min order, chưa vượt usage limit.
- PERCENT: làm tròn tương đương `RoundingMode.HALF_UP` hiện tại và áp max discount.
- FIXED: giảm trực tiếp nhưng không làm tổng âm.

#### Hold ghế

- Dùng transaction cho booking và booking details.
- Trước khi insert, hết hạn booking PENDING cũ theo rule thống nhất.
- Không chỉ dựa vào “check rồi insert”; unique constraint phải là hàng rào cuối chống hai request giữ cùng ghế.
- Bắt duplicate-key và trả `409 Conflict` với message tương thích.
- Cân nhắc isolation `ReadCommitted` + unique constraint; nếu tải cao mới đánh giá locking/serializable.

#### Pay

- Chỉ cho booking `PENDING` và chưa quá hạn.
- Tính lại/validate voucher trong transaction; update booking, payment, voucher count và user-voucher usage nguyên tử.
- Thiết kế idempotency: gọi pay lần hai không tạo payment/lượt voucher thứ hai; ít nhất unique `payments.booking_id`.
- Chưa có payment gateway thật thì ghi rõ đây là simulated payment, không thiết kế callback giả như production.

#### Hết hạn và hủy

- Implement `BackgroundService` dùng scoped DbContext mỗi vòng; interval cấu hình được.
- Vẫn kiểm tra hết hạn đồng bộ trước hold/pay/read seats để giảm cửa sổ sai lệch.
- Job phải idempotent, chỉ đổi `PENDING` quá hạn sang `CANCELLED`.
- Hủy booking phải xử lý voucher count đúng một lần và không hủy booking đã `PAID` nếu rule hiện tại không cho phép.

**Tiêu chí xong:** các ca hai người giữ cùng ghế, pay lặp, voucher hết lượt và booking hết hạn đều có integration/concurrency test.

### Giai đoạn 6 — Hoàn thiện admin và tương thích frontend

1. Chuyển stats và danh sách booking theo đúng DTO frontend.
2. Chạy toàn bộ luồng UI: home → movie → showtime → seat → checkout → pay → success → my tickets.
3. Chạy luồng admin: movies, showtimes, rooms, users, vouchers, tickets và stats.
4. Cấu hình frontend `VITE_API_BASE_URL` trỏ lần lượt Spring/.NET để chạy cùng một test suite.
5. Chỉ sửa frontend nếu contract Spring đang không nhất quán và quyết định đó đã được ghi rõ.

### Giai đoạn 7 — Cutover

1. Deploy .NET vào môi trường staging với bản sao database đã ẩn dữ liệu nhạy cảm.
2. Chạy regression/API diff test và smoke UI.
3. Backup database trước cutover; không chạy migration phá hủy tự động.
4. Dừng ghi ngắn hạn nếu cần, chạy migration đã duyệt, chuyển frontend base URL/reverse proxy sang .NET.
5. Theo dõi 401/403/409/500, latency, booking PENDING, payment và voucher count.
6. Giữ Spring deployable trong cửa sổ rollback; rollback app trước, database chỉ rollback khi migration tương thích cho phép.
7. Sau thời gian ổn định mới archive backend Spring.

## 8. Chiến lược kiểm thử

### Unit test

- Discount percent/fixed, min order, max discount và rounding.
- Trùng lịch showtime, biên bắt đầu/kết thúc.
- Chuyển trạng thái booking hợp lệ/không hợp lệ.
- JWT claim/expiry và rule đổi role/status.

### Integration test với MySQL

- CRUD và ràng buộc foreign key/unique.
- Register/login bằng hash BCrypt do Spring tạo và ngược lại nếu cần.
- Hold cùng một ghế từ hai request đồng thời: đúng một request thành công.
- Transaction rollback nếu insert detail/payment/voucher update lỗi.
- Background expiration và ghế trở lại available.

Không dùng EF InMemory cho các test concurrency/transaction; dùng MySQL thật trong database test hoặc Testcontainers nếu môi trường hỗ trợ Docker.

### Contract/regression test

- Cùng request chạy vào Spring và .NET, normalize các field động như id/token/time rồi so sánh JSON.
- Kiểm tra route, method, query name, casing, enum, null và status code.
- Ưu tiên: login, movie list/detail, showtime seats, calculate-price, hold, pay, history, admin bookings/stats.

## 9. Rủi ro và biện pháp

| Rủi ro | Biện pháp |
|---|---|
| EF tạo schema khác Hibernate/dump | Fluent API đầy đủ, schema diff và migration review |
| Lệch timezone | Chốt convention, test dữ liệu qua MySQL + API + frontend |
| JSON vòng lặp/over-posting entity | Luôn dùng request/response DTO |
| Double booking | Transaction + unique constraint + concurrency integration test |
| BCrypt/JWT không tương thích | Test bằng user/token mẫu; giữ thuật toán/cấu hình khi cần coexistence |
| Route/quyền khác Spring | Contract inventory và test 401/403 cho từng nhóm route |
| `decimal`/rounding lệch | Khai báo precision và test các case .5/giới hạn tối đa |
| Background job chạy nhiều instance | Update có điều kiện/idempotent; sau này cân nhắc distributed lock |
| Secrets đang hard-code | User Secrets/env vars, rotate secret trước production |
| Hai nguồn schema `ddl-auto` và SQL dump | Chọn migrations/DDL là nguồn duy nhất sau cutover |

## 10. Backlog triển khai đề xuất

Mỗi mục nên là một PR nhỏ, có build/test và tiêu chí nghiệm thu:

1. Chốt ADR: .NET version, database name, timezone, security parity.
2. Restructure solution + common API configuration.
3. EF Core model + schema parity tests.
4. Auth/JWT/BCrypt + authorization tests.
5. Cinema và Movie.
6. Room và Seat.
7. Showtime + overlap rules.
8. User profile/change password/admin users.
9. Voucher CRUD/claim.
10. Booking calculate-price.
11. Booking hold + concurrency.
12. Payment + voucher transaction/idempotency.
13. Expiration background service.
14. Admin bookings/stats.
15. Full contract/API diff tests.
16. Frontend E2E/smoke và staging cutover rehearsal.
17. Production cutover, monitoring và rollback verification.

## 11. Definition of Done toàn dự án

- Toàn bộ endpoint frontend sử dụng đã có trên .NET và contract tương thích.
- Không còn WeatherForecast/template code.
- `dotnet build` sạch; unit và integration tests đạt.
- Luồng khách hàng và admin chạy đầy đủ trên frontend không cần backend Spring.
- Không xảy ra double booking trong concurrency test.
- Password hiện hữu đăng nhập được hoặc có kế hoạch reset/migrate được duyệt.
- JWT, CORS, secrets, error responses và quyền route đã được kiểm tra.
- Schema migration có backup, dry run và rollback plan.
- OpenAPI, cấu hình môi trường và hướng dẫn run/deploy được cập nhật.
- Spring chỉ được ngừng sau khi .NET qua staging, regression và thời gian theo dõi cutover.

## 12. Bước thực hiện ngay tiếp theo

1. Chốt bốn decision gate ở mục 3.
2. Tạo API inventory dạng máy kiểm thử được từ controller Spring/golden responses.
3. Restructure solution .NET và thiết lập EF Core model khớp dump.
4. Triển khai auth trước, sau đó chuyển module theo thứ tự ở backlog.

Kế hoạch này ưu tiên giữ hệ thống chạy được trong suốt quá trình chuyển đổi. Không nên xóa backend Spring hoặc đổi schema lớn cho đến khi bộ contract test chứng minh backend .NET tương đương ở các luồng chính.
