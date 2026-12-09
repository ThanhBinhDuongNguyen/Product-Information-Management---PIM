## Chay local voi du lieu demo

Xem [LOCAL-DEMO.md](LOCAL-DEMO.md). Chay `START-LOCAL.cmd` de mo FE/BE voi dung cong va nap demo mot lan.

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

1. Chạy `START-LOCAL.cmd`, mở `http://localhost:3212`. Nếu FE/BE đang chạy bản cũ, dừng và mở lại cả hai.
2. Dùng chọn **Tài khoản local** ở đầu trang để đăng nhập thực sự bằng editor/approver/steward/admin.
   Đây là tiện ích Development; không phải thay role hiển thị ở frontend.
3. Tạo sản phẩm, nhập thuộc tính/số đo/thông tin bán hàng. Giá dùng đơn vị nhỏ nhất:
   VND là đồng, USD là cent. Xác nhận cả chi phí khác và biên tối thiểu; 0 là giá trị xác nhận, trống là thiếu.
   Policy hiện tại giao salePriceMinor cho approver; editor sửa các trường được cấp. Admin dùng để chuẩn bị dữ liệu test.
4. Tab Tài nguyên → Thêm tài nguyên → Tải ảnh lên, chọn sản phẩm và ảnh đại diện.
5. Tab Ánh xạ kênh → Thêm/thay mapping theo shop. Tạo mapping không tự đăng lên sàn.
6. Gửi ENRICHED → READY_FOR_REVIEW. Đổi sang tài khoản khác người đã sửa để duyệt APPROVED.
7. Vận hành dữ liệu → Kiểm tra & xuất. CSV là mẫu nội bộ theo kênh/shop, chưa phải template sàn đã nghiệm thu.
   Hồ sơ thiếu dữ liệu bị chặn riêng. Mở kết quả để tải lại CSV gốc hoặc nhập bằng chứng đăng từ nguồn.
8. Nhập CSV dùng `sku,name,family,version`; file `samples/pim-import-demo.csv` có dòng đúng, trùng và thiếu SKU.
   Bấm Xem trước rồi Xác nhận nhập. Khi cập nhật SKU cũ, tải danh mục để có version hiện tại.
   Lỗi được giữ trong batch; không tự mở/đóng case thay người vận hành.
9. Ngoại lệ mở bằng popup, nhập owner/action/evidence; chỉ đóng khi có kết quả hậu kiểm.
10. Báo cáo và Nhật ký dùng dữ liệu API. Mục Nguồn dữ liệu yêu cầu checkpoint và checker độc lập trước cutover.

Khi có migration chờ áp dụng và DB đã tồn tại, backend tạo backup tại `.backups` cạnh file DB rồi nâng schema.
Không tự quy đổi giá legacy hoặc điền giá/biên thiếu bằng dữ liệu giả.

Chi tiết ở [backend/README.md](backend/README.md) và [tình trạng triển khai](docs/IMPLEMENTATION_STATUS.md).
