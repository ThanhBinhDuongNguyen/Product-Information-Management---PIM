# PIM prototype

Prototype độc lập cho SKU, thuộc tính, nội dung và mapping theo shop. Repo được chuẩn hóa thành `frontend/` (Next.js), `backend/` (ASP.NET Core 10) và `samples/mock-api/` (JSON Server cũ chỉ để đối chiếu dữ liệu).

## Chạy frontend và backend

Mở API trong terminal thứ nhất:

```powershell
dotnet run --project backend/PIM.Api --urls http://localhost:5112
```

Mở frontend trong terminal thứ hai:

```powershell
cd frontend
$env:NEXT_PUBLIC_PIM_MODE = 'api'
$env:PIM_BACKEND_URL = 'http://localhost:5112'
npm install
npm run dev -- --port 3212
```

Mở `http://localhost:3212`. Trong Development, có thể đăng nhập bằng `editor`, `approver`, `steward` hoặc `admin`; mật khẩu demo là `PimDemo!2026`.

JSON Server cũ không còn là backend mặc định. Nếu cần đối chiếu fixture, chạy riêng bằng `cd samples/mock-api; npm install; npm run dev`.

## Chạy bằng container

Từ thư mục gốc, chạy `docker compose up --build`. Frontend chạy tại `http://127.0.0.1:3212`, API tại `http://127.0.0.1:5112`, và SQLite được lưu trong volume `pim-data`. Frontend dùng proxy cùng origin `/api/pim`; không đưa hostname container vào JavaScript phía trình duyệt.

## Luồng test PIM

- `CREATE` tạo product draft và chặn SKU trùng ở server/database.
- Product Detail → `Attributes` lưu Product Data, kiểm tra GTIN, trọng lượng, kích thước và biên giá sau phí/voucher.
- Lifecycle `APPROVED` đưa sản phẩm qua export gate; quyền và maker-checker được kiểm tra ở API.
- `Channel mapping` tạo mapping mới và chặn mapping `ACTIVE` trùng channel/shop/variant.
- `Imports` cho phép preview/commit CSV; dòng không hợp lệ tạo exception, không được trình bày như import thành công.
- File mẫu: `samples/pim-import-demo.csv`.
- Export chỉ hoạt động khi dữ liệu và mapping đáp ứng điều kiện; kết quả tạo CSV và evidence phía server.

Chi tiết backend ở [backend/README.md](backend/README.md), tình trạng triển khai ở [docs/IMPLEMENTATION_STATUS.md](docs/IMPLEMENTATION_STATUS.md).
