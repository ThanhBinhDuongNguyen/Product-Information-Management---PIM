# Chuyển PIM từ json-server sang backend .NET

Repo đích: E:\7 Project\prototypes\02-pim\Product Information Management - PIM

## Cách làm việc bắt buộc

Bạn là kỹ sư backend thực hiện module được chỉ định trong repo hiện có của Bình. Giao tiếp bằng tiếng Việt. Trước khi viết hoặc sửa code, đọc AGENTS.md, khảo sát git status và nguồn liên quan, trình bày plan theo thứ tự, lý do, file sẽ đổi và trade-off, rồi CHỜ Bình xác nhận. Prompt này không thay thế bước duyệt plan. Sau khi được duyệt, thực hiện và kiểm tra đầy đủ phạm vi đã chốt; không dừng ở scaffold/CRUD mẫu.

Giữ nguyên mọi thay đổi có sẵn. Không reset/clean database, xóa migration, git add -A, commit, push, tạo remote hoặc sửa sibling repo. Chỉ đề xuất tách thêm repo/package nếu Bình yêu cầu. Nếu nguồn tham chiếu không truy cập được, ghi rõ phần thiếu trong plan, không tự bịa đã đọc.

## Nguồn và mẫu phải đọc

- Finance tham khảo: E:\7 Project\prototypes\06-finance\Finanace. Đọc backend/Finance.Api/Program.cs, backend/Finance.Api/Security/CurrentActor.cs, backend/Finance.Application/Imports/ImportBatchService.cs, backend/Finance.Infrastructure/Persistence/FinanceDbContext.cs, tests/Finance.Tests/FinanceApiTests.cs và docs/IMPLEMENTATION_STATUS.md.
- WMS tham khảo: E:\7 Project\prototypes\04-wms-rma\WMS - Warehouse Management System. Đọc backend/NexusOms.WmsRma.Api/Program.cs, backend/NexusOms.WmsRma.Api/Data/WmsDbContext.cs, backend/NexusOms.WmsRma.Api/Services/WmsService.cs, backend/NexusOms.WmsRma.Api/Controllers/WmsController.cs và tests/NexusOms.WmsRma.Tests/ReplenishmentFlowTests.cs.
- Yêu cầu chung: E:\7 Project\docs\NexusOMS_6_Phan_He_Build (4)\00_Pham_Vi_Build_Theo_Kenh.md; 00_Hop_dong_chung.xlsx các sheet State Map, Quy uoc payload, RBAC shop, Semantic contract, UAT r2; contracts/README.md; samples/README.md; samples/data_dictionary.csv.
- Đọc workbook riêng của module nêu bên dưới: MoSCoW build, BR, Handoff, UAT r2, Quyen so huu. Lập bảng requirement ID → endpoint/service → test → trạng thái thực tế. JSON Schema là nguồn cấu trúc envelope; workbook là nguồn ngữ nghĩa. Nếu xung đột, chỉ rõ cả hai nguồn trước khi chọn cách xử lý.
- Giao diện: E:\7 Project\design-system\README.md. Dùng các bản sao token/font/helper trong frontend repo; runtime không được phụ thuộc đường dẫn ngoài repo.

## Kiến trúc đề xuất và giới hạn sao chép

Mẫu tham khảo đang target net8.0, ASP.NET Core, EF Core SQLite, Swagger và xUnit. Kiểm tra dotnet --info và package đã có trước khi chọn phiên bản. Không tự nâng cấp toàn workspace. Mặc định đề xuất bốn project Module.Domain, Module.Application, Module.Infrastructure, Module.Api và một project test như Finance để tách quy tắc khỏi HTTP/persistence. Nếu khảo sát cho thấy một API project với các folder tương ứng như WMS đủ dùng, trình bày trade-off trong plan rồi chốt cùng Bình. Không thêm MediatR, AutoMapper, generic repository, message broker hoặc microservice framework chỉ để dựng bộ khung.

Mỗi module có database, migrations, cấu hình và seed riêng. Không reference project/DLL, import code trực tiếp hoặc truy vấn database WMS/Finance/PIM khác repo. Unique constraint phải chứa scope nghiệp vụ. Seed chỉ chạy trong môi trường được cho phép, có kiểm tra chống lặp và không ghi đè dữ liệu hiện có. Giữ tên/ID seed để nối frontend, nhưng không sao chép credential thật. Không dùng EnsureDeleted trong startup hoặc test trên DB người phát triển.

Tái sử dụng cách tách DTO/service, migration và relational test của mẫu. Cải thiện các chỗ chưa đủ: policy phân quyền rõ theo action thay vì suy role từ chuỗi URL; audit cùng transaction với thay đổi; không coi custom header là danh tính; không mặc định toàn bộ cổng Hxx đã tồn tại trong WMS/Finance.

## Hợp đồng kỹ thuật và tính đúng

1. DTO riêng, JSON camelCase, enum có giá trị wire ổn định và adapter dịch nhãn ở frontend. Không trả entity EF trực tiếp. Validation 400, chưa đăng nhập 401, sai scope/quyền 403, không thấy tài nguyên trong scope 404, xung đột version/idempotency 409; business hold theo hợp đồng có reasonCode. REST lỗi dùng ProblemDetails có code/correlationId; contract ACK phải đúng schema riêng, không ép ACK vào REST error DTO.
2. Actor, roles, legalEntity/shop/warehouse scope từ principal đã xác thực. Không tin role demo, actor/approvedBy/scope client tự gửi. Kiểm scope ở query, command, download/export và worker. Sử dụng policy theo tài nguyên. Khi cần maker/checker, cùng người không được tự duyệt.
3. Với web hiện có, đề xuất cookie auth cùng origin qua /api và proxy; cookie mỗi module có tên riêng vì cookie localhost không phân biệt theo cổng. Thiết kế CSRF thực sự cho cookie auth, CORS từ allowlist cấu hình, không AllowAnyOrigin kèm credentials. Demo account chỉ Development/test, config không chứa secret thật. Swagger không phải cơ chế phân quyền.
4. ID nguồn là chuỗi; timestamp UTC có Z và giữ riêng occurredAt/recordedAt. Contract tiền là integer amountMinor + currency, VND có đơn vị đồng; quantity contract là chuỗi decimal và domain dùng decimal. Không dùng double cho tiền. Quy định rounding/FX rõ, không cộng khác currency hoặc đoán đơn vị tiền của seed cũ; frontend number vượt safe integer phải qua adapter dạng chuỗi.
5. Command ghi có idempotency key và canonical payload hash phía server. Cùng key/cùng payload trả kết quả cũ; khác payload trả conflict. Thêm business unique keys, transaction và xử lý hai request cạnh tranh; SELECT trước INSERT một mình không đủ.
6. Optimistic concurrency bằng version do server quản lý và expectedVersion/If-Match có quy ước rõ. SQLite không có SQL Server rowversion tự tăng: dùng token/version application-managed được cập nhật nguyên tử. Không cho request thua ghi đè state mới.
7. Domain state, audit và outbox được ghi trong một transaction khi có sự kiện. Inbox unique theo nguồn/message/scope; consumer replay không tác động lần hai. BackgroundService với outbox trong SQLite là đủ cho bản đầu; retry/backoff, trạng thái lỗi và API tra cứu. Không giữ DB transaction trong lúc gọi HTTP xa. Timeout là kết quả chưa biết, phải query hoặc retry cùng key.
8. Contract Hxx schemaVersion=2, đúng kind COMMAND/EVENT theo file schema, đủ correlationId/source/target/legalEntityId và các field bắt buộc. ACCEPTED không đồng nghĩa APPLIED. Copy schema/fixture liên quan vào repo để chạy độc lập; có test ngữ nghĩa ngoài schema. Endpoint transport nội bộ là đề xuất cần chốt trong plan, không khẳng định sibling API đang hỗ trợ.
9. Import preview không ghi nghiệp vụ; server xác định checksum. Commit bám phiên bản preview, kiểm lại quyền và dữ liệu liên quan. Phân loại accepted/duplicate/rejected/pending theo module; tổng phải đối chiếu được. Correction tạo bản ghi mới tham chiếu gốc, không sửa raw evidence; không commit nửa một business aggregate nhiều dòng. CSV export trung hòa formula injection ở text, giữ amountMinor âm hợp lệ là số.
10. Standalone và Connected có single writer theo resource/scope. Cutover có freeze, drain, ID/mapping/open-work manifest, checkpoint, reconciliation, phê duyệt, khóa writer cũ và rollback guard. Không chỉ đổi một boolean ở UI. Có thể dùng adapter giả lập trong test; phải phân biệt contract-test đạt và tích hợp thật đã chạy.
11. Yêu cầu pháp lý trong workbook là input có phạm vi cần chủ nghiệp vụ xác minh, không là kết luận pháp lý đã được kiểm chứng. Dùng policy versioned cho trường bắt buộc, nội dung/consent và quyền; ghi phần chưa được xác nhận, không tự hardcode điều luật/thời điểm mới.

## Nối frontend và kiểm thử

Giữ UI NexusOMS và framework đang có. Gọi HTTP tập trung trong service/adapter; không rải fetch ở component. Có chế độ API và demo rõ ràng; lỗi API không được âm thầm hiện seed rồi báo thao tác thành công. Validation ở UI hỗ trợ người dùng nhưng server là nơi quyết định. Khi bật API, dữ liệu phải tồn tại sau reload/restart, version/conflict phải hiện đúng. Không lấy state Redux/localStorage hoặc dữ liệu role demo làm nguồn có thẩm quyền.

Chạy dotnet build, dotnet test, frontend lint/build và test trình duyệt phù hợp. Integration test dùng WebApplicationFactory và SQLite thật tạm riêng hoặc in-memory connection được giữ mở, có migrations; không thay bằng EF InMemory cho constraint/transaction. Test cả 401/403, sai scope, invalid input, replay, same-key-different-payload, stale version, cạnh tranh thực sự bằng connection/DbContext riêng và restart persistence. Fixture không chứa PII thật. Postman collection + environment mẫu không có secret phải bao phủ happy/error/duplicate/conflict; dùng Postman CLI hoặc Newman nếu có, không tuyên bố đã chạy khi chưa có log.

Bàn giao README chạy độc lập, .env.example/appsettings cấu hình an toàn, migrations/seed, OpenAPI, bảng chuyển trạng thái, ma trận quyền, requirement-to-test map và IMPLEMENTATION_STATUS. Tách rõ Implemented, Tested, Blocked, Deferred; không đánh dấu toàn bộ nghiệp vụ đạt chỉ vì build xanh. Ghi lệnh và kết quả thực tế, cách chạy lại, trạng thái kết nối thật. Trong plan đề xuất API/DTO dưới đây rồi điều chỉnh có lý do khi phát hiện code/schema khác; không coi tên endpoint gợi ý là nguồn nghiệp vụ cao hơn workbook.

## Hiện trạng và mục tiêu module

Repo được phép sửa: E:\7 Project\prototypes\02-pim\Product Information Management - PIM. Frontend Next.js 16/React/TypeScript đang gọi json-server; backend/package.json và db.json là mock, chưa có project .NET. Đọc frontend/src/services/products.service.ts, pim.service.ts, http.ts; features/products/types.ts, validation.ts, csv.ts; app/page.tsx; components/FilterPanel.tsx và toàn bộ schema db.json.

Các resource hiện có: products, channelMappings, importBatches, exceptions, exportJobs, fieldOwners, auditLogs. Page.tsx còn quản lý brands/assets/workflow trong state, và một số API ghi trực tiếp record đã tự tính ở browser. Phải chuyển các quyết định này về server, giữ frontend service adapter để không phá giao diện.

Workbook riêng: E:\7 Project\docs\NexusOMS_6_Phan_He_Build (4)\02_PIM.xlsx, BR PIM, MoSCoW build, UAT r2. Bản đầu: PIM-F01–F07, F12, F14, F16; import/exception/source-mode tối thiểu theo UAT. Enterprise DAM, AI tự đăng hàng ngoài phạm vi. Những màn Should/Could như AI insights không được trình bày là AI backend đã triển khai.

Đề xuất PIM.*, API /api/pim, backend localhost 5112, frontend 3212. Giữ file mock để demo và seed/migration có chủ đích; không xóa db.json trước khi dữ liệu đã được đối chiếu và không chuyển đổi đơn vị tiền mơ hồ một cách ngầm định.

## Model, migration và state

- Product/Variant/Sku và immutable ProductVersion; normalized SKU unique trong legalEntity kể cả archived; tradeable child SKU, base UOM và barcode theo scope/packaging.
- ProductFamily, AttributeDefinitionVersion, ProductAttributeValue, variant axis/category, Brand/ReferenceEntity ở mức UI đang dùng; schema thuộc tính versioned, không một cột JSON không kiểm định thay toàn bộ rules.
- MediaAsset, rights/use status, representative asset link, file metadata/bytes storage an toàn; asset/brand cần persistence thật nếu UI cho sửa trong API mode.
- ChannelListing/ListingMappingVersion theo channel/shop/externalListing/externalVariant/effectiveAt; FieldOwnershipPolicy, ApprovalRecord, ChannelRequirementPolicy và PriceFloorPolicy/Simulation.
- ExportIntent/ExportAttempt/PublicationEvidence, ImportBatch/Row, ExceptionCase/Activity, Audit, Inbox/Outbox và source-authority checkpoint.

Migration json-server giữ ID/snapshot và raw nguồn. Legacy cost/salePrice có số thập phân nhưng chưa rõ currency/scale: yêu cầu mapping/seed policy tường minh, không mặc định nhân100 hoặc đổi thành VND. Kiểm kê giá trị không hợp lệ và báo quarantine; không sửa dữ liệu gốc để lách gate.

Phân biệt Draft → Enriched → ReadyForReview → Approved → Exported với PublishedExternal có evidence. Dùng adapter cho enum hiện tại DRAFT/ENRICHED/READY_FOR_REVIEW/APPROVED/EXPORTED/ARCHIVED. Export CSV thành công chưa phải kênh đã đăng. Edit nội dung đã phát hành tạo draft/version mới, bản công bố cũ không bị sửa tại chỗ. Archive không cho tái sử dụng SKU hoặc xóa lịch sử.

## Quy tắc server

- PIM-BR001–010: SKU/barcode/UOM/GTIN đúng; attribute requirements theo family/schema version; biến thể không trùng tổ hợp; đổi kiểu/xóa thuộc tính có migration plan, không làm mồ côi dữ liệu.
- PIM-BR011–021/027–031: gate có policy theo kênh/category/market; đủ trường chưa đủ nếu sai kiểu/UOM/dữ liệu liên quan. Kiểm trọng lượng/kích thước, media format/size/rights và ảnh đúng variant. Sensitive edit không được tự approve, kể cả user có cả hai role. Lưu người duyệt/version/cảnh báo/evidence; không tin role hoặc author do UI gửi.
- PIM-BR022–026: tại một thời điểm một listing variant trong channel/shop chỉ có một mapping active; kiểm interval overlap bằng transaction/version, không chỉ lọc client. Mapping mới không sửa SKU snapshot của đơn cũ. Bundle có BOM/version hợp lệ trước release.
- PIM-BR032–036: export intent unique theo shop/listing/version/action; thành công một kênh không retry lại kênh đó khi kênh khác lỗi; external publication/withdrawal có evidence riêng. Worker chỉ retry lỗi transient.
- PIM-BR052–054: field owner/steward, allowed writer và dispute ticket/SLA có thật; export/patch không được vượt field authority. Không cho user tự tạo auditLog để giả lịch sử.
- PIM-BR058–060: gross>=net cùng ngữ cảnh; dimensions>0; số đo product/package/carton/pallet tách nhau và có UOM/version/source.
- PIM-BR064–066: mô phỏng giá thấp nhất xét voucher stacking/funding, seller fees và cost; gate floor hoặc exception có expiry; giá/version đã dùng phải snapshot ở đơn, không hồi tố.
- Import patch: trường vắng/ô trống giữ cũ theo mode, xóa có token và quyền rõ; duplicate trong file báo conflict; stale record version chặn commit. Lifecycle, audit, completeness, imported counts và export status do server tính, không nhận client tự khai là kết quả cuối.

## API gợi ý và frontend migration

GET/POST /products; GET/PATCH /products/{id} cho field được phép; POST /products/{id}/submit-review, /approve, /archive; GET versions/history/completeness theo channel/locale.
GET/POST families, attribute-definitions, categories, brands/reference-entities, assets; có upload/metadata/revoke rights/link theo quyền.
GET /mappings theo scope/product/effectiveAt; POST /mappings; POST /mappings/{id}/supersede, /withdraw với version/evidence. Không expose PATCH tổng quát cho status/effective records.
POST /price-simulations; GET/POST field-ownership policies theo Admin/steward.
POST /exports/preview, /exports; GET export jobs/CSV; POST /exports/{id}/publication-evidence và withdrawal evidence, không tự gọi publish sàn thật.
POST /imports/preview, /imports/{id}/commit; GET row errors/history; GET/POST /exceptions và action transition; GET /audits read-only; source-mode proposal/review theo scope.

Lập bảng mọi method của productsService/pimService → endpoint mới + shape/side effect + nơi gọi. Có thể giữ đường đọc tương thích qua adapter, nhưng phải thay addAudit/addImport/addExport tự khai của client bằng command server. Kiểm trùng SKU ở service frontend chỉ là UX; DB/server luôn kiểm lại. Bổ sung API cho assets/brands đang useState nếu hỗ trợ chỉnh sửa trong bản đầu. Không tự chuyển React Query/store/framework hoặc đổi theme.

## Handoff và giới hạn

H03 ListingMappingPublished outbound EVENT với schema v2; identity shop/listing/variant/mappingVersion/effectiveAt/status/uom. Outbox cùng publish mapping version; withdraw dùng schema/status đúng. Consumer OMS giữ snapshot đơn cũ; module PIM không ghi thẳng DB OMS. H04/H05 xuất hiện trong workbook để mô tả luồng tiếp theo, không tự biến PIM thành owner order/reservation/fulfillment.

Nếu OMS chưa tồn tại, dùng contract test consumer stand-in và export traceable message; không ghi “đã tích hợp OMS thật”. PIM không nắm tồn, journal hoặc lệnh chuyển tiền. Các legal/market policy từ workbook cần scope/version được xác nhận, không hardcode kết luận pháp lý.

## Test nghiệm thu

1. SKU trùng khác case/spaces hoặc archived bị chặn; GTIN sai check digit, dimensions<=0, gross<net bị chặn từ HTTP, không chỉ qua UI.
2. Hai request đồng thời tạo mapping chồng hiệu lực chỉ một kết quả hợp lệ. PIM-SA/IT-07: đơnA giữ mapping v1, thay v2 chỉ tác động đơn mới; contract test có consumer lưu snapshot.
3. Sensitive editor tự approve bị403/hold; thay draft không sửa published version; thiếu asset/required data/price floor khiến export bị BLOCKED với field-level reasons.
4. Export CSV không tự thành PublishedExternal; publication-evidence replay không tạo lần hai; partial channel success không xuất lại kênh đã xác nhận.
5. PIM-IM: preview không mutation, patch blank không xóa, duplicate/stale-version conflict, commit+audit+outbox atomic. PIM-EX chờ verified outcome; PIM-SC chặn cross-shop cả export; PIM-SW freeze/checkpoint/lock writer cũ.
6. Trình duyệt API mode: tạo/sửa sản phẩm và asset → review bằng người khác → export; reload giữ dữ liệu; backend unavailable báo lỗi thật, không báo thành công nhờ fallback local. Giữ đủ các tab và label UX đã chuẩn hóa.

Trả plan cùng bảng tương thích json-server, migration tiền/ID, ma trận field/role và phạm vi Must/backlog, rồi chờ Bình xác nhận trước khi viết code.
