# Tình trạng triển khai PIM

Cập nhật 09/12/2026. Đối chiếu phạm vi trong 02_PIM.xlsx (bộ build r2).

| Phạm vi | Hành vi hiện tại |
|---|---|
| Catalog / SKU | Tạo, sửa, archive; dữ liệu và phiên bản lưu tại .NET API. SKU đã archive không sửa lại. |
| Họ sản phẩm / thuộc tính | Schema có phiên bản, kiểu text/number/enum, đơn vị chuẩn và trường bắt buộc khi duyệt. Chặn đổi kiểu/đơn vị/xóa schema đang dùng. |
| Media cơ bản | Upload PNG/JPEG/WebP tối đa 5 MB, lưu byte trong SQLite, checksum server, gắn SKU, chọn ảnh đại diện, sửa metadata, thu hồi quyền. Thay media đã duyệt đưa sản phẩm về nháp. |
| Mapping theo shop | Tạo và thay mapping nguyên tử; giữ bản cũ và outbox H03, dùng đúng version khi sửa. Chưa nối consumer OMS thật. |
| Duyệt / quyền | Quyền từ phiên đăng nhập thật. Kiểm quyền theo trường tại API; người sửa không được tự duyệt. Ghi audit và kiểm optimistic version tại database. |
| Giá / voucher | Giá theo amountMinor, tiền tệ, phí, tổng voucher người bán, chi phí khác và biên tối thiểu phải xác nhận. Mô phỏng nhiều voucher tách người bán/sàn; kết quả ghi rõ giả định phí. |
| CSV import cơ bản | Chỉ sku,name,family,version; preview riêng trước commit. SKU cũ cần version. Checksum chống nhập lại; lưu lỗi từng dòng và tải file lỗi. |
| Ngoại lệ | Owner, hạn xử lý, hành động, bằng chứng; trạng thái chờ ngoài/đề nghị duyệt/đóng/bỏ qua. Đóng cần outcome, owner, action và quyền duyệt; không tự tạo bằng chứng. |
| Export | CSV nội bộ theo mapping/kênh/shop, có thuộc tính và tham chiếu media. Backend giữ snapshot CSV để tải lại đúng nội dung cũ. PublishedExternal cần bằng chứng nguồn. |
| Nguồn dữ liệu | Admin đề nghị có checkpoint, nguồn chuyển Frozen; checker khác người đề nghị xác nhận. API khóa ghi catalog local khi Frozen/Connected. Đối chiếu thực tế vẫn cần người vận hành và adapter. |
| Báo cáo / lịch sử | Dữ liệu API, scope và thời điểm snapshot; độ hoàn thiện cơ bản có định nghĩa, nguồn lỗi không báo thành 0 thành công. |
| Migration | Bổ sung schema, không tự quy đổi giá cũ. Tạo backup SQLite nhất quán tại .backups trước khi nâng schema có sẵn. |

## Đã loại khỏi giao diện sử dụng bản đầu

Workflow designer/template tùy biến; dashboard widget tùy biến; GEO/SEO/AI Discovery với điểm giả;
asset family/DAM nâng cao; generic reference entity builder; chuông và nút chỉnh sửa không có hành vi.
Họ sản phẩm, thuộc tính và danh mục thương hiệu cơ bản vẫn được giữ.

## Kiểm tra

- Backend: test authentication/scope, field ownership, version, maker/checker, import, media, schema,
  case, nguồn, H03, snapshot xuất và migration bảo toàn dữ liệu.
- Frontend: ESLint, TypeScript và production build.
- Browser: chạy FE/BE thật bằng database test riêng; catalog/media/mapping/duyệt/export,
  schema/brand/import/case/chuyển nguồn, popup và mobile.

## Phần chưa được xác nhận

- CSV hiện là định dạng nội bộ; chưa phải mẫu upload TikTok/Shopee/D2C được shop nghiệm thu.
- Adapter thực, consumer OMS, drain/reconcile với hệ thống ngoài và UAT trên shop thật chưa thực hiện.
- Không có dịch vụ tự đăng sàn, AI tự đăng hàng hoặc DAM enterprise.
- Mô hình bốn tầng product/variant/package/listing, BOM nâng cao, dịch và chính sách riêng từng thị trường
  giữ trong backlog theo điều kiện nguồn/phạm vi đã chốt.
- Giá, phí, biên tối thiểu và điều kiện tài trợ phải do người vận hành xác nhận. Các trường trống không được
  suy ra từ số demo. Các điều kiện pháp lý/chính sách theo kênh cần chủ nghiệp vụ xác nhận.
