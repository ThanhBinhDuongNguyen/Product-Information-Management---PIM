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

## Hoàn thiện kiểm tra tiền và quyền UI — 12/12/2026

- Các service tạo/sửa sản phẩm và mô phỏng kiểm tra đầy đủ giá vốn, giá bán, voucher, chi phí khác; không gửi số nguyên đã vượt độ chính xác JavaScript. Kiểm tra cả dữ liệu đang lưu trước PATCH và các kết quả tiền của quote. Null vẫn là thiếu, 0 vẫn là giá trị đã nhập.
- Giới hạn JSON number của đợt trước đã được thay thế bởi hợp đồng chuỗi Int64 trong đợt tổng hợp bên dưới.
- Sản phẩm archive khóa nút lưu và ghi rõ chỉ xem. Nút tạo sản phẩm chỉ hiện cho CatalogEditor/Admin, khớp quyền backend; Viewer/Approver/Steward không có nút này.
- Kiểm chứng: 22 test backend, 1 test tiền frontend (`npm run test:money`), lint/build pass. Browser 8 nhóm pass, gồm chặn request tiền không chính xác, tạo/quote hợp lệ, archive, role và 5 kích thước. Chi phí lớn trong DB fixture giữ nguyên đúng bytes số và version; DB thật không đổi.

## Đợt tổng hợp — tiền Int64 hoàn chỉnh

- REST Int64 trả chuỗi số nguyên; nhận chuỗi đầy đủ Int64 và giữ tương thích JSON number trong vùng an toàn. Null vẫn là thiếu, 0 trả chuỗi `"0"`. Không thay schema DB hoặc tự quy đổi tiền tệ.
- Form tạo/sửa, dữ liệu đọc đã che trường và mô phỏng voucher giữ tiền dạng chuỗi; bỏ giới hạn chỉ sửa được tới MAX_SAFE_INTEGER. Weight/fee/margin vẫn là numeric theo hợp đồng riêng.
- Kết quả tiền của quote là chuỗi nguyên chính xác, kể cả tổng âm vượt Int64 do tính nhiều khoản; phép tính và quyết định biên vẫn thực hiện bằng decimal backend.
- 33 test backend và test tiền frontend pass. Browser xác nhận tạo/sửa/reload ở Int64 tối đa, voucher, chặn vượt Int64 và Editor sửa metadata trong khi tiền bị che được giữ nguyên. Lint/build pass.
- Bằng chứng chung: `artifacts/final-batch-20261212/completion-summary.json`; dùng DB sao chép, không thay DB thật.


## Hồ sơ đóng gói F14 — 13/12/2026

- Tab **Hồ sơ đóng gói** lưu riêng Product, SalePack, Carton, Pallet, số đơn vị cơ sở và Tie/Hi nếu có; mỗi bản có nguồn, ngày đo, actor, lý do và dữ liệu đơn vị gốc. Quy đổi kg/cm bằng decimal; gross không thấp hơn net trong cùng ngữ cảnh. SalePack tương ứng một đơn vị SKU.
- Số đo cũ vẫn được giữ, nhưng chưa có nguồn đo thì cần xác minh trước review/approve/export. Ghi số đo mới tăng version và đưa bản đã duyệt về Draft; metadata thay đổi số đo mà chưa xác minh lại cũng bị gate giữ. Source/field permissions, phiên bản và retry kiểm tra ở backend.
- Gói JSON tải theo từng bản và CSV xuất lưu snapshot `packagingJson`. `PIM.PackagingChanged` trong outbox local cùng giao dịch; trạng thái READY_FOR_HANDOFF, không giả đã gửi đến WMS/kênh. Tích hợp ngoài vẫn thuộc B3.
- Demo mới `DEMO-PACKAGING-001` có bốn ngữ cảnh, giá và ảnh thử nghiệm được ghi rõ hư cấu, chỉ seed Development/DemoData. Không tự xác minh số đo của sản phẩm cũ. Seed lại không nhân đôi.
- Frontend giữ tab khi version đổi và giữ Idempotency-Key của form qua retry. 36 backend test; browser bảy nhóm qua, gồm mất response sau khi server đã lưu, kg/g, lịch sử, bàn giao, duyệt độc lập, mất hiệu lực duyệt, Viewer và năm kích thước. Chưa thay thế nghiệm thu đủ mười Must.
