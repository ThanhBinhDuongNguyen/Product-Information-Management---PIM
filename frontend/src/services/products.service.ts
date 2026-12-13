import { minorAmount } from "@/utils/money";
import type { Product } from "@/features/products/types";
import { http, pimMode } from "./http";

const legalEntityId = process.env.NEXT_PUBLIC_PIM_LEGAL_ENTITY ?? "DEMO-ENTITY";
type ApiProduct = Record<string, unknown>;
const status = (value: unknown): Product["status"] => String(value ?? "draft").replace(/([a-z])([A-Z])/g, "$1_$2").toUpperCase() as Product["status"];
const fromApi = (item: ApiProduct): Product => ({
  id: String(item.id), sku: String(item.sku), name: String(item.name), family: String(item.family), uom: String(item.uom) as Product["uom"], brandCode: String(item.brandCode), status: status(item.status), version: Number(item.version), gtin: item.gtin as string | undefined,
  netWeight: item.netWeight as number | undefined, grossWeight: item.grossWeight as number | undefined,
  dimensions: item.length && item.width && item.height ? { length: Number(item.length), width: Number(item.width), height: Number(item.height), unit: "CM" } : undefined,
  countryOfOrigin: item.countryOfOrigin as string | undefined, warrantyMonths: item.warrantyMonths as number | undefined, returnPolicy: item.returnPolicy as string | undefined, contactEmail: item.contactEmail as string | undefined,
  sellerFeeRate: item.sellerFeeRate as number | undefined, minimumMarginRate: item.minimumMarginRate as number | null, otherCostsMinor: minorAmount(item.otherCostsMinor), currency: item.currency as string | null, costMinor: minorAmount(item.costMinor), salePriceMinor: minorAmount(item.salePriceMinor), voucherFundingMinor: minorAmount(item.voucherFundingMinor), attributes: item.attributes as Record<string,string> | undefined, completeness: Math.round([item.name, item.family, item.gtin, item.netWeight != null, item.grossWeight != null, item.length, item.width, item.height, item.countryOfOrigin, item.returnPolicy, item.contactEmail].filter(Boolean).length / 11 * 100),
});
const payload = (product: Partial<Product>) => ({
  legalEntityId, sku: product.sku ?? "", name: product.name ?? "", family: product.family ?? "", uom: product.uom ?? "EA", brandCode: product.brandCode ?? "unassigned", gtin: product.gtin ?? null,
  netWeight: product.netWeight ?? null, grossWeight: product.grossWeight ?? null, length: product.dimensions?.length ?? null, width: product.dimensions?.width ?? null, height: product.dimensions?.height ?? null,
  countryOfOrigin: product.countryOfOrigin ?? null, warrantyMonths: product.warrantyMonths ?? null, returnPolicy: product.returnPolicy ?? null, contactEmail: product.contactEmail ?? null,
  currency: product.currency ?? null, costMinor: minorAmount(product.costMinor), salePriceMinor: minorAmount(product.salePriceMinor), sellerFeeRate: product.sellerFeeRate ?? null, voucherFundingMinor: minorAmount(product.voucherFundingMinor), attributes: product.attributes ?? {}, minimumMarginRate: product.minimumMarginRate ?? null, otherCostsMinor: minorAmount(product.otherCostsMinor),
});

export const productsService = {
  list: async () => pimMode === "api" ? (await http.get<ApiProduct[]>(`/products?legalEntityId=${encodeURIComponent(legalEntityId)}`)).data.map(fromApi) : (await http.get<Product[]>("/products")).data,
  getById: async (id: string) => pimMode === "api" ? fromApi((await http.get<ApiProduct>(`/products/${id}`)).data) : (await http.get<Product>(`/products/${id}`)).data,
  create: async (product: Omit<Product, "id">) => {
    if (pimMode === "api") {
      return fromApi((await http.post<ApiProduct>("/products", payload(product))).data);
    }
    const existing = await productsService.list(); if (existing.some(item => item.sku.toLowerCase() === product.sku.toLowerCase())) throw new Error("SKU already exists.");
    return (await http.post<Product>("/products", product)).data;
  },
  update: async (id: string, patch: Partial<Product>) => {
    if (pimMode === "api") {
      const { data } = await http.get<ApiProduct>(`/products/${id}`);
      const current = fromApi(data);
      if (patch.status && patch.status !== current.status) {
        const path = patch.status === "ENRICHED" ? "enrich" : patch.status === "READY_FOR_REVIEW" ? "submit-review" : patch.status === "APPROVED" ? "approve" : patch.status === "ARCHIVED" ? "archive" : undefined;
        if (!path) throw new Error("API mode only allows lifecycle changes through review, approval, archive or export commands.");
        const body = path === "approve" ? { expectedVersion: patch.version ?? current.version, acceptedWarnings: [] } : { expectedVersion: patch.version ?? current.version };
        return fromApi((await http.post<ApiProduct>(`/products/${id}/${path}`, body)).data);
      }
      const product = payload({ ...current, ...patch });
      return fromApi((await http.patch<ApiProduct>(`/products/${id}`, { product, expectedVersion: patch.version ?? current.version, reason: "Updated from PIM UI" })).data);
    }
    if (patch.sku) { const existing = await productsService.list(); if (existing.some(item => item.id !== id && item.sku.toLowerCase() === patch.sku!.toLowerCase())) throw new Error("SKU already exists."); }
    return (await http.patch<Product>(`/products/${id}`, patch)).data;
  },
  remove: async (id: string) => { if (pimMode === "api") { const product = await productsService.getById(id); await http.post(`/products/${id}/archive`, { expectedVersion: product.version }); return; } await http.delete(`/products/${id}`); },
};
