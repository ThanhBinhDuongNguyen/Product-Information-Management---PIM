# PIM implementation status

Ngày cập nhật: 2026-11-27.

| Nhóm | Trạng thái | Ghi chú |
|---|---|---|
| PIM-F01–F04 catalog, version, review | Implemented/Tested | SKU normalized unique theo legal entity; lifecycle và maker/checker ở server. |
| PIM-F05 asset và brand persistence | Implemented | API metadata/link/revoke rights và brand; upload byte storage/DAM chưa làm. |
| PIM-F06 mapping, H03 outbox | Implemented/Tested | Mapping version/effective time, outbox H03; chưa có OMS consumer thật. |
| PIM-F07 export/evidence | Implemented | Gate trước export, `PublishedExternal` chỉ sau evidence. CSV download/worker retry còn deferred. |
| PIM-F12 import/exception | Implemented/Tested | Preview, version check, checksum, atomic commit và exception transition. Parser/upload CSV HTTP còn ở frontend backlog. |
| PIM-F14 field ownership | Implemented read | Seed policy/read API; enforcement theo từng field và dispute SLA deferred. |
| PIM-F16 audit/source authority | Implemented | Audit server-side; source switch/checkpoint tối thiểu. Full freeze/drain/reconciliation deferred. |
| Frontend API mode | In progress | UI vẫn dùng json-server adapter; không đánh dấu hoàn tất trước khi nối command API và browser test. |

## Đã chạy

`dotnet test .\\PIM.Tests\\PIM.Tests.csproj --no-restore` — 3/3 passed ngày 2026-11-27.

## Deferred / cần xác nhận nghiệp vụ

- AttributeDefinitionVersion, variant axis/BOM, policy kênh/market có version, DAM enterprise và AI auto-listing.
- Giá legacy: chưa có currency/scale được xác nhận, nên raw seed bị quarantine thay vì quy đổi ngầm.
- H03 mới là contract outbox/consumer stand-in; chưa xác nhận hoặc kết nối endpoint OMS thật.
- Các yêu cầu pháp lý là input từ workbook, cần chủ nghiệp vụ xác nhận trước khi hard-code policy.

