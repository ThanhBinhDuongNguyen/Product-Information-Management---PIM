# PIM requirement → implementation → evidence

| Requirement | Endpoint/service | Evidence hiện có | Trạng thái |
|---|---|---|---|
| PIM-BR001 SKU unique, kể cả archive | `Products`, unique `(LegalEntityId, NormalizedSku)` | `Authentication_scope_and_idempotency_are_enforced` | Tested |
| PIM-BR004 GTIN; BR058–060 weight/dimensions | `PimService.Validate/GateErrors` | HTTP validation covered partly | Implemented |
| PIM-BR017 representative asset/right | `POST assets`, revoke rights, `GateErrors` | review/export path | Implemented |
| PIM-BR022/025 mapping version + temporal key | `POST mappings`, supersede, `AddH03Async` | relational unique + service check | Implemented; concurrency test pending |
| PIM-BR030–031 maker/checker | submit/approve + `ApprovalRecord` | `Review_requires_independent_approver_and_valid_gate` | Tested |
| PIM-BR032–033 export vs publication evidence | `POST exports`, publication evidence | server state separation | Implemented |
| PIM-BR037–041 import preview/commit | `POST imports/preview`, commit | `Import_preview_does_not_create_product_and_commit_is_idempotent` | Tested |
| PIM-BR052–054 ownership/audit | `field-ownership-policies`, server audit | read endpoint and audit writes | Partial |
| PIM-SC scope | principal legal entity/shop checks | cross-scope assertion | Tested partly |
| PIM-SW source single writer | `POST sources/switch`, `EnsureWriterAsync` | service rules | Partial |
| H03 ListingMappingPublished | transactional outbox | H03 payload emitted on mapping change | Implemented; schema fixture test pending |

