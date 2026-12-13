// Int64 wire amounts stay strings; numeric fixtures are accepted only when already exact.
export function minorAmount(value: unknown): string | null {
  if (value == null || (typeof value === "string" && !value.trim())) return null;
  if (typeof value !== "string" && (typeof value !== "number" || !Number.isSafeInteger(value))) throw new Error("Số tiền dạng number không còn chính xác; dùng chuỗi số nguyên.");
  const raw = String(value).trim();
  if (!/^\d+$/.test(raw) || BigInt(raw) > BigInt("9223372036854775807")) throw new Error("Số tiền cần là số nguyên không âm trong Int64.");
  return BigInt(raw).toString();
}
