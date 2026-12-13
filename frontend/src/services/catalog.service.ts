import { minorAmount } from "@/utils/money";
import { http } from "@/services/http";
import type { AssetRecord, BrandRecord } from "@/services/pim.service";
export type Rule = { code: string; label: string; type: "text" | "number" | "enum"; required: boolean; unit?: string; options?: string[] };
export type Family = { code: string; label: string; version: number; attributes: Rule[] };
export type Media = AssetRecord & { version: number; fileName?: string };
export type Case = { id: string; productId?: string; ownerRole: string; owner?: string; dueAt?: string; action?: string; reasonCode: string; evidence: string; status: string; verifiedOutcome?: string; version: number };
export type ImportLine = { lineNumber: number; sku: string; name: string; family: string; expectedVersion: number | null; rawJson: string };
export type Batch = { id: string; fileName: string; status: string; checksum: string; createdAt: string; rows: { lineNumber: number; status: string; error?: string }[] };
export type Mapping = { id: string; productId: string; channel: string; shopId: string; listingId: string; variantId: string; mappingVersion: number; version: number; status: string; effectiveAt: string };
export type Attempt = { version:number;withdrawalRequestedBy?:string|null;withdrawalReason?:string|null;withdrawalConfirmedBy?:string|null;withdrawalEvidence?:string|null;withdrawalEffectiveAt?:string|null; csvContent?: string; id: string; productId: string; mappingId: string; shopId: string; status: string; evidence: string; createdAt: string; productVersion: number };
export type Audit = { id: string; productId?: string; actor: string; action: string; detail: string; occurredAt: string };
export type Owner = { id: string; field: string; ownerRole: string; allowedRolesJson: string; sourceSystemsJson: string };
export type Source = { shopId: string; mode: string; version: number; checkpoint?: string; pendingMode?: string; requestedBy?: string };
export type Session = { username: string; roles: string[] };
export const legal = process.env.NEXT_PUBLIC_PIM_LEGAL_ENTITY ?? "DEMO-ENTITY";
export const shop = process.env.NEXT_PUBLIC_PIM_SHOP ?? "SHOP-DEMO";
const scope = "?legalEntityId=" + encodeURIComponent(legal);
export const catalog = {
  me: () => http.get<Session>("/auth/me").then(r => r.data),
  families: () => http.get<Family[]>("/families" + scope).then(r => r.data),
  saveFamily: (family: Family) => http.put("/families/" + encodeURIComponent(family.code), { legalEntityId: legal, label: family.label, expectedVersion: family.version, attributes: family.attributes }).then(() => undefined),
  media: () => http.get<Media[]>("/assets" + scope).then(r => r.data),
  upload: (form: FormData) => { form.set("legalEntityId", legal); form.set("isMain", String(form.get("isMain") === "on")); return http.post<Media>("/assets/upload", form, { headers: { "Content-Type": "multipart/form-data" } }).then(r => r.data); },
  saveMedia: (asset: Media, patch: { label: string; productId: string | null; isMain: boolean }) => http.patch<Media>("/assets/" + asset.id, { ...patch, expectedVersion: asset.version }).then(r => r.data),
  revoke: (id: string) => http.post("/assets/" + id + "/revoke-rights", {}),
  brands: () => http.get<(BrandRecord & { id: string })[]>("/brands" + scope).then(r => r.data),
  saveBrand: (brand: BrandRecord) => brand.id ? http.patch("/brands/" + brand.id, { ...brand, legalEntityId: legal }).then(() => undefined) : http.post("/brands", { ...brand, legalEntityId: legal }).then(() => undefined).then(() => undefined),
  mappings: () => http.get<Mapping[]>("/mappings" + scope + "&shopId=" + encodeURIComponent(shop)).then(r => r.data),
  replaceMapping: (mapping: Mapping, body: Record<string, unknown>) => http.post<Mapping>("/mappings/" + mapping.id + "/replace", { ...body, legalEntityId: legal, shopId: shop, expectedVersion: mapping.version }).then(r => r.data),
  switchSource: (shopId: string, targetMode: string, expectedVersion: number, checkpoint: string) => http.post("/sources/switch", { legalEntityId: legal, shopId, targetMode, expectedVersion, checkpoint }),
  confirmSource: (shopId: string, expectedVersion: number) => http.post("/sources/confirm", { legalEntityId: legal, shopId, expectedVersion }),
  createMapping: (body: Record<string, unknown>) => http.post<Mapping>("/mappings", { legalEntityId: legal, shopId: shop, ...body }).then(r => r.data),
  batches: () => http.get<Batch[]>("/imports" + scope).then(r => r.data),
  preview: (fileName: string, lines: ImportLine[]) => http.post<Batch>("/imports/preview", { legalEntityId: legal, shopId: shop, fileName, lines }).then(r => r.data),
  commit: (id: string) => http.post<Batch>("/imports/" + id + "/commit", {}).then(r => r.data),
  cases: () => http.get<Case[]>("/exceptions" + scope).then(r => r.data),
  createCase: (body: Record<string, unknown>) => http.post("/exceptions", { legalEntityId: legal, ...body }).then(() => undefined),
  updateCase: (item: Case, body: Record<string, unknown>) => http.post("/exceptions/" + item.id + "/transition", { ...body, expectedVersion: item.version }).then(() => undefined),
  attempts: () => http.get<Attempt[]>("/exports" + scope).then(r => r.data),
  export: (productId: string, mappingId: string, expectedProductVersion: number) => http.post<Attempt>("/exports", { legalEntityId: legal, shopId: shop, productId, mappingId, expectedProductVersion }).then(r => r.data),
  downloadExport: async (id: string) => {
     const response = await http.get<Blob>("/exports/" + id + "/csv", { responseType: "blob" });
     const url = URL.createObjectURL(response.data); const link = document.createElement("a"); link.href = url; link.download = "pim-export-" + id + ".csv"; link.click(); setTimeout(() => URL.revokeObjectURL(url), 1000);
   },
   evidence: (id: string, evidence: string) => http.post("/exports/" + id + "/publication-evidence", { evidence }),
  audits: () => http.get<Audit[]>("/audits" + scope).then(r => r.data),
  history: (id: string) => http.get<Audit[]>("/products/" + id + "/history").then(r => r.data),
  owners: () => http.get<Owner[]>("/field-ownership-policies" + scope).then(r => r.data),
  sources: () => http.get<Source[]>("/sources" + scope).then(r => r.data),
  quote: async (input: Record<string, unknown>) => {
    const vouchers = Array.isArray(input.vouchers) ? input.vouchers as { amountMinor?: unknown; funding?: unknown }[] : [];
    const body = { ...input, salePriceMinor: minorAmount(input.salePriceMinor), costMinor: minorAmount(input.costMinor), otherCostsMinor: minorAmount(input.otherCostsMinor), vouchers: vouchers.map(voucher => ({ ...voucher, amountMinor: minorAmount(voucher.amountMinor) })) };
    return (await http.post<Record<string, unknown>>("/price-quote", body)).data;
  },
};
export function downloadCsv(name: string, rows: unknown[][]) {
  const csv = "\uFEFF" + rows.map(row => row.map(value => {
    let text = String(value ?? "");
    if (/^[=+\-@\t\r]/.test(text)) text = "'" + text;
    return '"' + text.replaceAll('"', '""') + '"';
  }).join(",")).join("\r\n");
  const url = URL.createObjectURL(new Blob([csv], { type: "text/csv;charset=utf-8" }));
  const link = document.createElement("a"); link.href = url; link.download = name; link.click(); setTimeout(() => URL.revokeObjectURL(url), 1000);
}

export function downloadText(name: string, content: string) { const url = URL.createObjectURL(new Blob([content], {type:"text/csv;charset=utf-8"})); const link = document.createElement("a"); link.href=url;link.download=name;link.click();setTimeout(()=>URL.revokeObjectURL(url),1000); }
