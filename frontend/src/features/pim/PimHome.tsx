"use client";
import {accessCanWrite} from "@/access/AccessShell";
import { m } from "motion/react";
import { trapDialogFocus } from "@/lib/dialog-focus";
import { Activity, Boxes, ChevronDown, ChevronLeft, Grid2X2, ImageIcon, List, Menu, Package, Search, Settings2, Upload, X } from "lucide-react";
import { useQuery } from "@tanstack/react-query";
import { useMemo, useRef, useState, type ReactNode } from "react";
import { products } from "@/features/products/data";
import type { Product } from "@/features/products/types";
import { FilterPanel, type FilterConfig } from "@/components/FilterPanel";
import { Pagination } from "@/components/Pagination";
import { productsService } from "@/services/products.service";
import { pimMode } from "@/services/http";
import { catalog } from "@/services/catalog.service";
import { PageHeader } from "@/components/pim/PageHeader";
import { ProductEditor, AssetLibrary, ReferenceData, Operations, Reports, History, Panel, SessionBar } from "@/features/pim/workspace";
const Status = ({ children }: { children: ReactNode }) => {
  const value = Array.isArray(children) ? children.join("") : String(children);
  const percent = value.endsWith("%") ? Number(value.slice(0, -1)) : null;
  const tones: Record<string, string> = { APPROVED: "positive", ENABLED: "positive", COMPLETED: "positive", READY_FOR_REVIEW: "warning", PENDING: "warning", REJECTED: "danger", ERROR: "danger", ENRICHED: "info" };
  const tone = percent !== null ? (percent >= 100 ? "positive" : "warning") : tones[value] ?? "neutral";
  const labels: Record<string,string> = { DRAFT: "Nháp", ENRICHED: "Đã bổ sung", READY_FOR_REVIEW: "Chờ duyệt", APPROVED: "Đã duyệt", ARCHIVED: "Đã lưu trữ", ENABLED: "Đang bật", COMPLETED: "Hoàn tất" };
  return <span className="nexus-status" data-tone={tone}>{labels[value] ?? children}</span>;
};

type Screen = "list" | "create" | "detail" | "activity" | "insights" | "entities" | "assets" | "operations";
function PimShell({ active, navigate, children }: { active: Screen; navigate: (screen: Screen) => void; children: ReactNode }) {
  const [collapsed, setCollapsed] = useState(false);
  const drawer = useRef<HTMLDialogElement>(null);
  const items: { id: Screen; label: string; icon: typeof Package }[] = [
    { id: "list", label: "Sản phẩm", icon: Package },
    { id: "activity", label: "Nhật ký", icon: Grid2X2 },
    { id: "insights", label: "Báo cáo", icon: Activity },
    { id: "entities", label: "Dữ liệu tham chiếu", icon: Boxes },
    { id: "assets", label: "Tài nguyên", icon: ImageIcon },
    { id: "operations", label: "Vận hành dữ liệu", icon: Upload },
  ];
  const nav = (mobile = false) => <nav className="pim-navigation" aria-label={mobile ? "Điều hướng di động" : "Điều hướng chính"}>{items.map(({ id, label, icon: Icon }) => <button key={id} aria-label={label} title={collapsed && !mobile ? label : undefined} aria-current={(active === id || id === "list" && (active === "detail" || active === "create")) ? "page" : undefined} onClick={() => { navigate(id); drawer.current?.close(); }}><Icon size={20} strokeWidth={1.75} /><span className={collapsed && !mobile ? "sr-only" : ""}>{label}</span></button>)}</nav>;
  return <div className={`pim-shell ${collapsed ? "is-collapsed" : ""}`}>
    <a href="#main-content" className="nexus-skip">Đến nội dung chính</a>
    <aside className="pim-sidebar"><div className="nexus-brand"><span className="nexus-brand-mark"><Package size={22} /></span><span className={collapsed ? "sr-only" : "nexus-brand-copy"}>NexusOMS<small>Danh mục sản phẩm</small></span></div>{nav()}<div className="nexus-sidebar-footer"><button onClick={() => setCollapsed(!collapsed)} aria-label={collapsed ? "Mở sidebar" : "Thu gọn sidebar"} aria-expanded={!collapsed}><ChevronLeft size={18} className={collapsed ? "rotate-180" : ""}/><span className={collapsed ? "sr-only" : ""}>Thu gọn menu</span></button></div></aside>
    <div className="pim-column"><div className="pim-actions pim-topbar"><button className="nexus-icon-button pim-mobile-toggle" aria-label="Mở menu điều hướng" onClick={() => drawer.current?.showModal()}><Menu size={20}/></button><div className="oms-shell-heading"><strong>Quản lý sản phẩm</strong><span>Catalog, tài nguyên và vận hành dữ liệu</span></div><span className="pim-avatar" aria-label="Nexus PIM">P</span></div><m.div key={active} initial={{ opacity: 0 }} animate={{ opacity: 1 }} transition={{ duration: 0.18 }} id="main-content" tabIndex={-1} className="pim-content">{children}</m.div></div>
    <dialog onKeyDown={trapDialogFocus} ref={drawer} className="nexus-drawer" aria-label="Menu điều hướng" onClick={event => { if(event.target === drawer.current) drawer.current.close(); }}><div className="nexus-drawer-heading"><span>Danh mục sản phẩm</span><button aria-label="Đóng menu điều hướng" onClick={() => drawer.current?.close()}><X size={20}/></button></div>{nav(true)}</dialog>
  </div>;
}


function ListPage({ catalogProducts, open, create }: { catalogProducts: Product[]; open: (product: Product) => void; create: () => void }) {
  const session = useQuery({ queryKey: ["session"], queryFn: catalog.me, enabled: pimMode === "api", retry: false });
  const canCreate = accessCanWrite() && (pimMode === "demo" || session.data?.roles.some(role => ["CatalogEditor", "Admin"].includes(role)));
  const [filtersOpen, setFiltersOpen] = useState(false);
  const [query, setQuery] = useState("");
  const [page, setPage] = useState(1);
  const [view, setView] = useState<"table" | "grid">("table");
  const [filters, setFilters] = useState<Record<string, string>>({ family: "All", status: "All", brand: "All", completeness: "All" });
  const filterConfig: FilterConfig[] = [{ id: "family", label: "Nhóm sản phẩm", options: ["All", ...Array.from(new Set(catalogProducts.map(product => product.family))) ] }, { id: "status", label: "Trạng thái", options: ["All", "DRAFT", "ENRICHED", "READY_FOR_REVIEW", "APPROVED", "ARCHIVED"] }, { id: "brand", label: "Thương hiệu", options: ["All", ...Array.from(new Set(catalogProducts.map(product => product.brandCode))) ] }, { id: "completeness", label: "Độ hoàn thiện", options: ["All", "Complete (100%)", "Incomplete"] }];
  const rows = useMemo(() => catalogProducts.filter(product => `${product.sku} ${product.name} ${product.family}`.toLowerCase().includes(query.toLowerCase()) && (filters.family === "All" || product.family === filters.family) && (filters.status === "All" || product.status === filters.status) && (filters.brand === "All" || product.brandCode === filters.brand) && (filters.completeness === "All" || (filters.completeness === "Complete (100%)" ? product.completeness === 100 : product.completeness < 100))), [catalogProducts, filters, query]);
  const pageRows = rows.slice((page - 1) * 10, page * 10);
  return <div className="pim-workspace pim-products-page flex min-h-dvh">
    <aside className="pim-context pim-filter-rail w-[240px] shrink-0 border-r border-[var(--line)] bg-[var(--canvas)]"><button className="pim-filter-toggle" aria-expanded={filtersOpen} onClick={() => setFiltersOpen(!filtersOpen)}><Settings2 size={18}/><span>Bộ lọc & phạm vi</span><ChevronDown size={16} className={filtersOpen ? "rotate-180" : ""}/></button><div className={`pim-filter-content ${filtersOpen ? "is-open" : ""}`}><div className="border-b border-[var(--line)] p-5"><p className="mb-2 text-xs font-semibold tracking-wide text-[var(--muted)]">CHẾ ĐỘ XEM</p><div className="flex justify-between"><span className="text-sm font-medium text-[var(--brand)]">Chế độ mặc định</span></div></div><div className="border-b border-[var(--line)] px-5 py-5 text-sm text-[var(--muted)]">Catalog dùng chung trong pháp nhân. Mapping và xuất được lọc theo kênh/shop.</div><div className="px-5 py-8"><div className="mb-6 flex justify-between"><h2 className="text-base font-semibold">Bộ lọc</h2><Settings2 size={18} /></div><FilterPanel filters={filterConfig} values={filters} onChange={(id, value) => { setFilters(current => ({ ...current, [id]: value })); setPage(1); }} /></div></div></aside>
    <main className="pim-page-shell min-w-0 flex-1"><div className="pim-page-body">
      <PageHeader eyebrow="Catalog / Products" title="Sản phẩm" description="Quản lý dữ liệu sản phẩm, trạng thái vòng đời và độ hoàn thiện trong catalog." meta={<><span className="pim-summary-value">{rows.length}</span> sản phẩm </>} actions={canCreate ? <button onClick={create} className="pim-primary-button"><Package size={16}/>Tạo sản phẩm</button> : undefined} />
      <section className="pim-list-panel" aria-label="Danh sách sản phẩm">
        <div className="pim-list-toolbar">
          <label className="pim-search-field"><Search size={18} /><span className="sr-only">Tìm sản phẩm</span><input value={query} onChange={event => { setQuery(event.target.value); setPage(1); }} placeholder="Tìm theo tên, mã hoặc UUID" /></label>
          <div className="pim-toolbar-controls">
            <span className="pim-result-count">{rows.length} kết quả</span>
            <button className={`pim-view-button ${view === "table" ? "is-active" : ""}`} aria-label="Xem dạng bảng" aria-pressed={view === "table"} onClick={() => setView("table")}><List size={18} /></button>
            <button className={`pim-view-button ${view === "grid" ? "is-active" : ""}`} aria-label="Xem dạng lưới" aria-pressed={view === "grid"} onClick={() => setView("grid")}><Grid2X2 size={18} /></button>
          </div>
        </div>
        {view === "grid" ? (
          <ul aria-label="Sản phẩm dạng lưới" className="grid gap-3 p-4 sm:grid-cols-2 xl:grid-cols-3">
            {pageRows.map(product => (
              <li key={product.id} className="rounded-lg border border-[var(--line)]">
                <button onClick={() => open(product)} className="grid w-full gap-3 rounded-lg p-4 text-left hover:bg-[var(--brand-soft)]">
                  <span className="pim-product-thumb"><Package size={22} aria-hidden="true" /></span>
                  <span><span className="block font-semibold">{product.name}</span><span className="text-sm text-[var(--muted)]">{product.sku} · {product.family}</span></span>
                  <span className="flex flex-wrap gap-2"><Status>{product.status ?? "ENABLED"}</Status><Status>{product.completeness}%</Status></span>
                </button>
              </li>
            ))}
          </ul>
        ) : (
          <div className="pim-table-wrap">
            <table className="pim-products-table text-left">
              <thead>
                <tr>
                  <th scope="col" className="pim-desktop-column">ID</th>
                  <th scope="col" className="pim-desktop-column">Hierarchy level</th>
                  <th scope="col" className="pim-desktop-column">Hình ảnh</th>
                  <th scope="col" className="pim-name-column">Tên hiển thị<small>Ecommerce · English</small></th>
                  <th scope="col" className="pim-desktop-column">Nhóm sản phẩm</th>
                  <th scope="col">Trạng thái</th>
                  <th scope="col">Độ hoàn thiện</th>
                </tr>
              </thead>
              <tbody>
                {pageRows.map(product => (
                  <tr key={product.id} onClick={() => open(product)} className="cursor-pointer">
                    <td className="pim-desktop-column font-medium">{product.sku}</td>
                    <td className="pim-desktop-column"><span className="pim-type-chip">SIMPLE</span></td>
                    <td className="pim-desktop-column"><div className="pim-product-thumb"><Package size={22} /></div></td>
                    <td>
                      <button type="button" className="pim-product-name" aria-label={`Mở ${product.sku}: ${product.name}`} onClick={event => { event.stopPropagation(); open(product); }}>
                        {product.name}
                      </button>
                    </td>
                    <td className="pim-desktop-column">{product.family}</td>
                    <td><Status>{product.status ?? "ENABLED"}</Status></td>
                    <td><Status>{product.completeness}%</Status></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
        <Pagination page={page} totalItems={rows.length} pageSize={10} onChange={setPage} />
      </section>
    </div></main>
  </div>;
}

function ProductCatalog({ open, create }: { open: (product: Product) => void; create: () => void }) {
  const { data, isPending, isError, refetch } = useQuery({ queryKey: ["products"], queryFn: productsService.list, retry: false });
  if (pimMode === "api" && isPending) return <p className="p-6" role="status">Đang tải danh mục từ API…</p>;
  if (pimMode === "api" && isError) {
    return <div className="space-y-3 p-6"><p role="alert">Không tải được danh mục từ API.</p><button className="pim-secondary-button" onClick={() => void refetch()}>Thử tải lại danh mục</button></div>;
  }
  return <ListPage catalogProducts={data ?? products} open={open} create={create} />;
}


export default function Home() {
  const [screen,setScreen] = useState<Screen>(() => { const key=typeof window!=="undefined"?new URLSearchParams(window.location.search).get("screen"):null; return ({products:"list",assets:"assets",reference:"entities",operations:"operations",reports:"insights",audit:"activity"} as Record<string,Screen>)[key??""]??"list"; });
  const [selected,setSelected] = useState<string>();
  const open = (product:Product) => { setSelected(product.id); setScreen("detail"); };
  const content = screen === "list" ? <ProductCatalog open={open} create={() => {setSelected(undefined);setScreen("create");}}/>
    : screen === "detail" || screen === "create" ? <ProductEditor id={selected} close={() => setScreen("list")} saved={id=>{setSelected(id);setScreen("detail");}}/>
    : screen === "assets" ? <Panel title="Tài nguyên sản phẩm"><AssetLibrary/></Panel>
    : screen === "entities" ? <ReferenceData/>
    : screen === "activity" ? <Panel title="Nhật ký hoạt động"><History/></Panel>
    : screen === "insights" ? <Panel title="Báo cáo PIM"><Reports/></Panel>
    : <Operations/>;
  return <PimShell active={screen} navigate={setScreen}><SessionBar/>{content}</PimShell>;
}
