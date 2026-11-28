"use client";

export function Pagination({ page, totalItems, pageSize, onChange }: { page: number; totalItems: number; pageSize: number; onChange: (page: number) => void }) {
  const pages = Math.max(1, Math.ceil(totalItems / pageSize));
  if (pages === 1) return null;
  const items = Array.from({ length: pages }, (_, index) => index + 1).slice(Math.max(0, page - 3), Math.max(0, page - 3) + 5);
  return <nav aria-label="Phân trang" className="mt-8 flex items-center justify-center gap-2"><button disabled={page === 1} onClick={() => onChange(page - 1)} className="rounded-md border border-[var(--line)] px-3 py-1 text-sm disabled:cursor-not-allowed disabled:opacity-40">Trước</button>{items.map(item => <button key={item} aria-current={item === page ? "page" : undefined} onClick={() => onChange(item)} className={item === page ? "rounded-md border border-[var(--brand)] px-4 py-1 text-sm text-[var(--brand)]" : "rounded-md border border-[var(--line)] px-4 py-1 text-sm text-[var(--muted)]"}>{item}</button>)}<button disabled={page === pages} onClick={() => onChange(page + 1)} className="rounded-md border border-[var(--line)] px-3 py-1 text-sm disabled:cursor-not-allowed disabled:opacity-40">Sau</button></nav>;
}
