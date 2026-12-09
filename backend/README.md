# PIM .NET backend

Backend ASP.NET Core 10 cho Product Information Management. Database SQLite, migration EF Core; seed UI bổ sung chỉ chạy trong Development khi bật DemoData. Migration có backup trước khi nâng DB sẵn có.

## Chạy local

1. Sao chép `.env.example` thành cấu hình cục bộ nếu cần thay connection string/CORS.
2. Chạy API:

```powershell
dotnet run --project .\PIM.Api --urls http://localhost:5112
```

3. Trong `Development`, đăng nhập qua `POST /api/pim/auth/login` với tài khoản `editor`, `approver`, `steward` hoặc `admin`; mật khẩu demo là `PimDemo!2026`. API phát cookie `pim.session` và token CSRF. Mọi lệnh ghi phải gửi cả cookie và header `X-CSRF-Token` cùng `Idempotency-Key`.

Swagger có tại `http://localhost:5112/swagger`.

## Kiểm tra

```powershell
dotnet build .\PIM.Api\PIM.Api.csproj
dotnet test .\PIM.Tests\PIM.Tests.csproj
```

## Giới hạn hiện tại

- Đây là persistence độc lập; không ghi DB của OMS/WMS/Finance. H03 được ghi vào outbox, chưa gọi OMS thật.
- Seed giữ ID sản phẩm legacy và lưu `LegacyPriceRaw`; các số giá cũ có currency/scale mơ hồ không được tự đổi sang `amountMinor`.
- API production cần thay demo authentication bằng IdP/cookie issuer thực và cấp scope từ principal xác thực.

