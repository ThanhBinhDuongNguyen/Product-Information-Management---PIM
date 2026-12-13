"use client";
import {accessCanWrite} from "@/access/AccessShell";
import { useAnimate } from "motion/react-mini";
import { useReducedMotion } from "motion/react";
import Image from "next/image";
import { Children, cloneElement, isValidElement, useEffect, useId, useRef, useState, type ReactElement, type ReactNode } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { catalog, downloadCsv, downloadText, legal, shop, type Media, type Family, type Rule, type Case, type Audit, type Attempt } from "@/services/catalog.service";
import { minorAmount } from "@/utils/money";
import { productsService } from "@/services/products.service";
import { http, apiError } from "@/services/http";
import type { Product } from "@/features/products/types";
import { trapDialogFocus } from "@/lib/dialog-focus";

const button = "pim-primary-button";
export function useSession() { return useQuery({ queryKey: ["session"], queryFn: catalog.me, retry: false }); }
export function useProducts() { return useQuery({ queryKey: ["products"], queryFn: productsService.list, retry: false }); }
export function useMedia() { return useQuery({ queryKey: ["media"], queryFn: catalog.media, retry: false }); }
function useRefresh() {
  const client = useQueryClient();
  return async () => { await client.invalidateQueries({ predicate: query => query.queryKey[0] !== "session" }); };
}
export function ErrorMessage({ error }: { error: unknown }) { return error ? <p role="alert" className="pim-error">{apiError(error)}</p> : null; }
function Notice({ children }: { children: ReactNode }) { return <p className="pim-notice">{children}</p>; }
export function Panel({ title, children, action }: { title: string; children: ReactNode; action?: ReactNode }) {
  return <section className="pim-core-panel"><div className="pim-core-heading"><h1>{title}</h1>{action}</div>{children}</section>;
}
function Field({ label, children }: { label: string; children: ReactNode }) { const id = useId(); return <label className="pim-core-field"><span id={id}>{label}</span>{Children.map(children, child => isValidElement(child) && typeof child.type === "string" && ["input","select","textarea"].includes(child.type) ? cloneElement(child as ReactElement<Record<string,unknown>>, { "aria-labelledby": id }) : child)}</label>; }
function Modal({ title, close: onClose, busy = false, children }: { title: string; close: () => void; busy?: boolean; children: ReactNode }) {
  const [dialog, animate] = useAnimate<HTMLDialogElement>();
  const reduced = useReducedMotion();
  const closing = useRef(false);
  async function close() {
    if (closing.current || busy) return;
    closing.current = true;
    await animate(dialog.current!, { opacity: 0 }, { duration: reduced ? 0 : 0.12 });
    onClose();
  }
  useEffect(() => { const el = dialog.current; const before = document.activeElement as HTMLElement; el?.showModal(); if (el) animate(el, { opacity: [0, 1] }, { duration: reduced ? 0 : 0.2 }); return () => { el?.close(); before?.focus?.(); }; }, [animate, dialog, reduced]);
  return <dialog ref={dialog} aria-label={title} className="pim-core-dialog" onKeyDown={trapDialogFocus} onCancel={event => { event.preventDefault(); event.stopPropagation(); if (!busy) close(); }} onClick={event => { if (!busy && event.target === dialog.current) close(); }}><div className="pim-core-dialog-heading"><h2>{title}</h2><button type="button" disabled={busy} aria-label="Đóng popup" onClick={close}>×</button></div><div className="pim-core-dialog-body">{children}</div></dialog>;
}
export function Table({ heads, children }: { heads: string[]; children: ReactNode }) {
  return <div className="pim-core-table"><table><thead><tr>{heads.map(h => <th key={h}>{h}</th>)}</tr></thead><tbody>{children}</tbody></table></div>;
}
const when = (value?: string) => value ? new Date(value).toLocaleString("vi-VN", { timeZone: "Asia/Ho_Chi_Minh" }) : "—";
const number = (form: FormData, key: string) => String(form.get(key) ?? "").trim() === "" ? null : Number(form.get(key));
const text = (form: FormData, key: string) => String(form.get(key) ?? "").trim();
const checked = (form: FormData, key: string) => form.get(key) === "on";
export function SessionBar() {
  const session = useSession();
  const client = useQueryClient();
  async function logout() {
    try { await http.post("/auth/logout"); }
    finally {
      client.clear();
      window.location.assign("/login?loggedOut=1");
    }
  }
  return <div className="pim-session"><span>{session.data?.username ?? "Đang xác thực"} · {session.data?.roles.join(", ")} · {legal} / {shop}</span><button type="button" className="pim-link" onClick={() => void logout()}>Đăng xuất</button><ErrorMessage error={session.error}/></div>;
}
function roles(session: ReturnType<typeof useSession>, ...allowed: string[]) { return accessCanWrite() && !!session.data?.roles.some(role => role === "Admin" || allowed.includes(role)); }

export function ProductEditor({ id, close, saved }: { id?: string; close: () => void; saved: (id: string) => void }) {
  const [tab,setTab]=useState("attributes");
  const product = useQuery({ queryKey: ["product", id], queryFn: () => productsService.getById(id!), enabled: !!id, retry: false, refetchOnWindowFocus: false });
  if (id && product.isPending) return <p role="status">Đang tải sản phẩm…</p>;
  if (id && product.error) return <ErrorMessage error={product.error}/>;
  return <ProductForm key={product.data?.version ?? "new"} product={product.data} close={close} saved={saved} tab={tab} setTab={setTab}/>;
}
function ProductForm({ product, close, saved,tab,setTab }: { product?: Product; close: () => void; saved: (id: string) => void;tab:string;setTab:(value:string)=>void }) {
  const [assetOpen, setAssetOpen] = useState(false); const [next, setNext] = useState("");
  const session = useSession(); const refresh = useRefresh(); const media = useMedia();
  const families = useQuery({ queryKey: ["families"], queryFn: catalog.families });
  const brands = useQuery({ queryKey: ["brands"], queryFn: catalog.brands });
  const owners = useQuery({ queryKey: ["owners"], queryFn: catalog.owners });
  const [family, setFamily] = useState(product?.family ?? "");
  const ruleSet = families.data?.find(f => f.code === family);
  const canEdit = roles(session, "CatalogEditor", "Steward");
  const canApprove = roles(session, "CatalogApprover");
  const editable = (field: string) => {
    if (product && field === "sku") return false;
    if (product?.status === "ARCHIVED" || owners.isPending || owners.isError) return false;
    const policy = owners.data?.find(p => p.field.toLowerCase() === field.toLowerCase());
    return policy ? !!session.data?.roles.some(r => r === "Admin" || (JSON.parse(policy.allowedRolesJson) as string[]).includes(r)) : canEdit;
  };
  const save = useMutation({ mutationFn: async (form: FormData) => {
    const patch: Partial<Product> = product ? { ...product } : {};
    delete patch.status;
    const value = (key: string) => text(form, key);
    for (const key of ["sku","name","brandCode","gtin","countryOfOrigin","returnPolicy","contactEmail"] as const) if (form.has(key)) patch[key] = value(key);
    if (form.has("family")) patch.family = family;
    if (form.has("uom")) patch.uom = value("uom") as Product["uom"];
    for (const key of ["netWeight","grossWeight","warrantyMonths","sellerFeeRate","minimumMarginRate"] as const) if (form.has(key)) (patch as Record<string, unknown>)[key] = number(form,key);
    for (const key of ["costMinor","salePriceMinor","voucherFundingMinor","otherCostsMinor"] as const) if (form.has(key)) patch[key] = minorAmount(text(form,key));
    if (form.has("currency")) patch.currency = value("currency") || null;
    if (form.has("length")) {
      const dims = [number(form,"length"),number(form,"width"),number(form,"height")];
      if (dims.some(x => x !== null) && dims.some(x => x === null)) throw new Error("Cần nhập đủ dài, rộng, cao.");
      patch.dimensions = dims.every(x => x === null) ? undefined : { length: dims[0]!, width: dims[1]!, height: dims[2]!, unit: "CM" };
    }
    const attributes = { ...product?.attributes };
    ruleSet?.attributes.forEach(rule => { if (form.has("attr." + rule.code)) attributes[rule.code] = value("attr." + rule.code); });
    patch.attributes = attributes;
    if (product) return productsService.update(product.id, { ...patch, version: product.version });
    return productsService.create({ ...patch, status: "DRAFT", completeness: 0, uom: patch.uom ?? "EA" } as Omit<Product,"id">);
  }, onSuccess: async result => { saved(result.id); await refresh(); } });
  const transition = useMutation({ mutationFn: () => productsService.update(product!.id, { status: next as Product["status"], version: product!.version }), onSuccess: async () => { setNext(""); await refresh(); } });
  const linked = (media.data ?? []).filter(a => a.productId === product?.id);
  const transitions = product?.status === "DRAFT" ? ["ENRICHED"] : product?.status === "ENRICHED" ? ["READY_FOR_REVIEW"] : product?.status === "READY_FOR_REVIEW" ? ["ENRICHED","APPROVED"] : [];
  const available = transitions.filter(state => state === "APPROVED" ? canApprove : roles(session,"CatalogEditor"));
  if (product && product.status !== "ARCHIVED" && canApprove) available.push("ARCHIVED");
  const fields: { key: string; label: string; type?: string; step?: string; min?: string; max?: string }[] = [
    { key:"sku",label:"SKU" }, {key:"name",label:"Tên sản phẩm"}, {key:"gtin",label:"GTIN / barcode"}, {key:"countryOfOrigin",label:"Xuất xứ"}, {key:"returnPolicy",label:"Chính sách đổi trả"}, {key:"contactEmail",label:"Email liên hệ",type:"email"},
    {key:"warrantyMonths",label:"Bảo hành (tháng)",type:"number",step:"1",min:"0"},{key:"netWeight",label:"Khối lượng tịnh (kg)",type:"number",step:"0.001",min:"0"}, {key:"grossWeight",label:"Khối lượng đóng gói (kg)",type:"number",step:"0.001",min:"0"},
    {key:"costMinor",label:"Giá vốn (đơn vị nhỏ nhất)",type:"number",step:"1",min:"0"},{key:"salePriceMinor",label:"Giá bán (đơn vị nhỏ nhất)",type:"number",step:"1",min:"0"}, {key:"sellerFeeRate",label:"Tỷ lệ phí (0–1)",type:"number",step:"0.0001",min:"0",max:"1"},{key:"minimumMarginRate",label:"Biên tối thiểu đã xác nhận (0–1)",type:"number",step:"0.0001",min:"0",max:"1"}, {key:"otherCostsMinor",label:"Chi phí biến đổi khác",type:"number",step:"1",min:"0"}, {key:"voucherFundingMinor",label:"Tổng voucher người bán tài trợ",type:"number",step:"1",min:"0"},
  ];
  return <Panel title={product ? product.name : "Tạo sản phẩm"} action={<button onClick={close} className="pim-secondary-button">Về danh sách</button>}>
    {product && <><Notice>SKU: {product.sku} · {product.status} · phiên bản {product.version}. Mức hoàn thiện cơ bản: {product.completeness}%.</Notice>
    <div className="pim-core-tabs">{[["attributes","Thuộc tính"],["packaging","Hồ sơ đóng gói"],["assets","Tài nguyên"],["completeness","Độ hoàn thiện"],["mappings","Ánh xạ kênh"],["history","Lịch sử"],["quote","Mô phỏng giá"]].map(([key,label]) => <button key={key} aria-pressed={tab === key} onClick={() => setTab(key)}>{label}</button>)}</div>
    <div className="pim-lifecycle-card"><b>Duyệt vòng đời</b><p>Tài khoản hiện tại: {session.data?.username}. Người sửa và người duyệt phải khác nhau.</p><div className="pim-actions"><select aria-label="Trạng thái tiếp theo" value={next} onChange={e => setNext(e.target.value)}><option value="">Chọn trạng thái</option>{available.map(state => <option key={state}>{state}</option>)}</select><button className={button} disabled={!next || transition.isPending} onClick={() => transition.mutate()}>Áp dụng chuyển trạng thái</button></div><ErrorMessage error={transition.error}/></div></>}
    {product?.status === "ARCHIVED" && <Notice>Sản phẩm đã lưu trữ, chỉ xem; không thể lưu thay đổi.</Notice>}
    {tab === "attributes" && <form onSubmit={e => { e.preventDefault(); save.mutate(new FormData(e.currentTarget)); }}><div className="pim-core-fields">
      {fields.map(field => <Field key={field.key} label={field.label}><input name={field.key} type={field.type ?? "text"} step={field.step} min={field.min} max={field.max} required={field.key === "sku" || field.key === "name"} disabled={!editable(field.key)} defaultValue={String((product as unknown as Record<string,unknown>)?.[field.key] ?? "")}/></Field>)}
      <Field label="Họ sản phẩm"><input name="family" list="pim-families" required value={family} disabled={!editable("family")} onChange={e => setFamily(e.target.value)}/><datalist id="pim-families">{families.data?.map(f => <option key={f.code} value={f.code}>{f.label}</option>)}</datalist></Field>
      <Field label="Thương hiệu"><input name="brandCode" list="pim-brands" defaultValue={product?.brandCode ?? "unassigned"} disabled={!editable("brandCode")}/><datalist id="pim-brands">{brands.data?.map(b => <option key={b.code} value={b.code}>{b.label}</option>)}</datalist></Field>
      <Field label="Đơn vị cơ sở"><select name="uom" defaultValue={product?.uom ?? "EA"} disabled={!editable("uom")}>{["EA","KG","SET"].map(uom => <option key={uom}>{uom}</option>)}</select></Field>
      <Field label="Tiền tệ (VND: 1 đồng; USD: 1 cent)"><select name="currency" defaultValue={product?.currency ?? ""} disabled={!editable("currency")}><option value="">Chưa xác nhận</option><option>VND</option><option>USD</option></select></Field>
      {(["length","width","height"] as const).map((dim,i) => <Field key={dim} label={["Dài (cm)","Rộng (cm)","Cao (cm)"][i]}><input name={dim} type="number" min="0.001" step="0.001" disabled={!editable(dim)} defaultValue={product?.dimensions?.[dim] ?? ""}/></Field>)}
      {ruleSet?.attributes.map(rule => <Field key={rule.code} label={rule.label + (rule.unit ? " (" + rule.unit + ")" : "") + (rule.required ? " · bắt buộc khi duyệt" : "")}>{rule.type === "enum" ? <select name={"attr." + rule.code} defaultValue={product?.attributes?.[rule.code] ?? ""} disabled={!editable("attributes")}><option value="">Chưa nhập</option>{rule.options?.map(o => <option key={o}>{o}</option>)}</select> : <input name={"attr." + rule.code} type={rule.type === "number" ? "number" : "text"} step="any" defaultValue={product?.attributes?.[rule.code] ?? ""} disabled={!editable("attributes")}/>}</Field>)}
    </div><Notice>Giá trị để trống được lưu là chưa có dữ liệu. Không tự quy đổi giá cũ khi chưa xác nhận tiền tệ. Ảnh, mapping và dữ liệu giá được kiểm tra tiếp ở bước duyệt.</Notice><ErrorMessage error={save.error || owners.error || families.error}/><button className={button} disabled={save.isPending || product?.status === "ARCHIVED" || owners.isPending || owners.isError || (!canEdit && !canApprove)}>{save.isPending ? "Đang lưu…" : "Lưu sản phẩm"}</button></form>}
    {tab === "assets" && <><button className={button} disabled={!canEdit} onClick={() => setAssetOpen(true)}>Thêm tài nguyên</button><MediaGrid media={linked} open={() => setAssetOpen(true)}/>{assetOpen && <Modal title="Tài nguyên sản phẩm" close={() => setAssetOpen(false)}><AssetLibrary productId={product?.id}/></Modal>}</>}
    {tab === "packaging" && product && <Packaging product={product}/>}
    {tab === "completeness" && <Readiness product={product!} media={linked} family={ruleSet}/>}
    {tab === "mappings" && <Mappings product={product!}/>}
    {tab === "history" && <History productId={product?.id}/>}
    {tab === "quote" && <PriceSimulator product={product!}/>}
  </Panel>;
}
function Readiness({ product, media, family }: { product: Product; media: Media[]; family?: Family }) {
  const packaging=useQuery({queryKey:["packaging",product.id],queryFn:()=>http.get<{verifiedSalePack:boolean}>(`/products/${product.id}/packaging`).then(r=>r.data)});
  const tests: [string,boolean][] = [["Nguồn đo kiện bán đã xác minh",packaging.data?.verifiedSalePack===true],["Có GTIN",!!product.gtin],["Có đủ số đo đóng gói",!!product.dimensions && product.netWeight != null && product.grossWeight != null],["Có xuất xứ, đổi trả, liên hệ",!!product.countryOfOrigin && !!product.returnPolicy && !!product.contactEmail],["Ảnh đại diện còn quyền sử dụng",media.some(a => a.isMain && !!a.fileName && !a.rightsRevoked && (!a.rightsEffectiveUntil || new Date(a.rightsEffectiveUntil) > new Date()))],["Đã xác nhận dữ liệu giá",!!product.currency && product.costMinor != null && product.salePriceMinor != null && product.sellerFeeRate != null && product.voucherFundingMinor != null && product.minimumMarginRate != null && product.otherCostsMinor != null],...(family?.attributes.filter(r => r.required).map(r => [r.label, !!product.attributes?.[r.code]?.trim()] as [string,boolean]) ?? [])];
  return <><Notice>Checklist cơ bản theo hồ sơ hiện tại. Backend kiểm tra kiểu dữ liệu, biên giá và quyền tại thời điểm gửi duyệt; đây chưa phải kết quả kiểm tra trực tiếp của sàn.</Notice><Table heads={["Điều kiện","Kết quả"]}>{tests.map(([label,valid]) => <tr key={label}><td>{label}</td><td>{valid ? "Đủ dữ liệu" : "Cần bổ sung"}</td></tr>)}</Table></>;
}
export function History({ productId }: { productId?: string }) {
  const [search,setSearch] = useState("");
  const data = useQuery({ queryKey: ["history",productId], queryFn: () => productId ? catalog.history(productId) : catalog.audits(), retry: false });
  const rows = data.data?.filter(a => (a.actor + a.action + a.detail).toLowerCase().includes(search.toLowerCase())) ?? [];
  return <><Field label="Tìm trong lịch sử"><input value={search} onChange={e => setSearch(e.target.value)} placeholder="Người thực hiện, thao tác, nội dung"/></Field><ErrorMessage error={data.error}/>{data.isPending && <p role="status">Đang tải lịch sử…</p>}<Table heads={["Người thực hiện","Thời điểm","Thao tác","Nội dung"]}>{rows.map((a:Audit) => <tr key={a.id}><td>{a.actor}</td><td>{when(a.occurredAt)}</td><td>{a.action}</td><td>{a.detail}</td></tr>)}</Table>{!data.isPending && !rows.length && <p>Chưa có lịch sử phù hợp.</p>}</>;
}
function MediaGrid({ media, open }: { media: Media[]; open: (asset: Media) => void }) {
  return <div className="pim-media-grid">{media.map(asset => <button key={asset.id} onClick={() => open(asset)}><span>{asset.fileName && !asset.rightsRevoked ? <Image unoptimized width={240} height={130} alt={asset.label} src={"/api/pim/assets/" + asset.id + "/content"}/> : "Chưa có file ảnh"}</span><b>{asset.label}</b><small>{asset.isMain ? "Ảnh đại diện · " : ""}{asset.rightsRevoked ? "Đã thu hồi quyền" : asset.code}</small></button>)}{!media.length && <p>Chưa có tài nguyên.</p>}</div>;
}
export function AssetLibrary({ productId }: { productId?: string }) {
  const [selected,setSelected] = useState<Media | "new" | null>(null); const [search,setSearch] = useState("");
  const data = useMedia(); const products = useProducts(); const session = useSession(); const refresh = useRefresh();
  const canEdit = roles(session,"CatalogEditor"); const canApprove = roles(session,"CatalogApprover");
  const save = useMutation({ mutationFn: async (form: FormData) => {
    if (selected && selected !== "new") return catalog.saveMedia(selected, { label:text(form,"label"), productId: text(form,"productId") || null, isMain:checked(form,"isMain") });
    const file = form.get("file") as File; if (!file?.size) throw new Error("Chọn ảnh trước khi tải lên.");
    return catalog.upload(form);
  }, onSuccess: async () => { setSelected(null); await refresh(); } });
  const revoke = useMutation({ mutationFn: (id:string) => catalog.revoke(id), onSuccess: async () => { setSelected(null); await refresh(); } });
  const impactId=selected&&selected!=="new"?selected.id:undefined;
  const impact=useQuery({queryKey:["asset-impact",impactId],enabled:!!impactId,queryFn:()=>http.get<{items:{id:string;shopId:string;channel:string;listingId:string;variantId:string;status:string;snapshotVerified:boolean;mappingStatus:string}[]}>(`/assets/${impactId}/impact`).then(r=>r.data)});
  const shown = (data.data ?? []).filter(a => (!productId || a.productId === productId) && (a.code+" "+a.label).toLowerCase().includes(search.toLowerCase()));
  return <><div className="pim-actions"><input aria-label="Tìm tài nguyên" placeholder="Tìm mã hoặc tên" value={search} onChange={e => setSearch(e.target.value)}/><button className={button} disabled={!canEdit} onClick={() => { save.reset(); setSelected("new"); }}>Tải ảnh lên</button></div><ErrorMessage error={data.error}/><MediaGrid media={shown} open={asset => { save.reset(); revoke.reset(); setSelected(asset); }}/>
  {selected && <Modal title={selected === "new" ? "Tải ảnh sản phẩm" : selected.label} close={() => setSelected(null)} busy={save.isPending || revoke.isPending}><form onSubmit={e => { e.preventDefault(); save.mutate(new FormData(e.currentTarget)); }} className="pim-core-form">
    <Field label="Mã tài nguyên"><input name="code" required defaultValue={selected === "new" ? "" : selected.code} disabled={selected !== "new"}/></Field>
    <Field label="Tên tài nguyên"><input name="label" required defaultValue={selected === "new" ? "" : selected.label} disabled={!canEdit}/></Field>
    <Field label="Sản phẩm"><select name="productId" defaultValue={selected === "new" ? productId ?? "" : selected.productId ?? ""} disabled={!canEdit}><option value="">Chưa gắn sản phẩm</option>{products.data?.map(p => <option key={p.id} value={p.id}>{p.sku} · {p.name}</option>)}</select></Field>
    <label><input type="checkbox" name="isMain" defaultChecked={selected !== "new" && selected.isMain} disabled={!canEdit}/> Ảnh đại diện</label>
    {selected === "new" ? <Field label="Ảnh PNG / JPEG / WebP, tối đa 5 MB"><input type="file" name="file" accept="image/png,image/jpeg,image/webp" required/></Field> : <Notice>Checksum: {selected.checksum} · {selected.sizeBytes} bytes · phiên bản {selected.version}</Notice>}
    <ErrorMessage error={save.error || revoke.error}/><button className={button} disabled={!canEdit || save.isPending || (selected !== "new" && selected.rightsRevoked)}>Lưu tài nguyên</button>
    {selected !== "new" && canApprove && !selected.rightsRevoked && <button type="button" className="pim-secondary-button" disabled={revoke.isPending} onClick={() => revoke.mutate(selected.id)}>Thu hồi quyền sử dụng</button>}
  </form>{selected!=="new"&&<section className="mt-4 space-y-3"><h3>Listing trong các bản xuất có dùng tài nguyên</h3><ErrorMessage error={impact.error}/>{impact.isPending?<p role="status">Đang đối chiếu snapshot…</p>:impact.data?.items.length?<><Table heads={["Kênh / shop","Listing / biến thể","Trạng thái","Căn cứ"]}>{impact.data.items.map(x=><tr key={x.id}><td>{x.channel} / {x.shopId}</td><td>{x.listingId} / {x.variantId}</td><td>{x.status} · mapping {x.mappingStatus}</td><td>{x.snapshotVerified?"Có snapshot tham chiếu asset":"Hồ sơ cũ thiếu snapshot: cần đối chiếu nguồn"}</td></tr>)}</Table><Notice>Vào Vận hành dữ liệu → Kiểm tra & xuất để đề nghị/xác nhận gỡ từ nguồn; hoặc thay ảnh và duyệt lại trước lần xuất mới. Chưa có xác nhận nguồn thì chưa coi là đã gỡ.</Notice></>:<p>Chưa tìm thấy bản xuất có ảnh này trong các shop bạn được phép xem.</p>}</section>}</Modal>}</>;
}

export function ReferenceData() {
  const [tab,setTab] = useState("families"); const [family,setFamily] = useState<Family | null>(null);
  const [brand,setBrand] = useState<{ id:string; code:string; label:string; description?:string; website?:string } | null>(null);
  const [rules,setRules] = useState<Rule[]>([]); const session = useSession(); const canEdit = roles(session,"CatalogEditor");
  const families = useQuery({ queryKey:["families"],queryFn:catalog.families });
  const brands = useQuery({ queryKey:["brands"],queryFn:catalog.brands }); const products = useProducts(); const refresh = useRefresh();
  const save = useMutation({ mutationFn: (form:FormData) => family ? catalog.saveFamily({ code: text(form,"code"),label:text(form,"label"),version:family.version,attributes:rules }) : catalog.saveBrand({ id:brand?.id ?? "",code:text(form,"code"),label:text(form,"label"),description:text(form,"description"),website:text(form,"website") }), onSuccess:async () => { setFamily(null);setBrand(null);await refresh(); } });
  const openFamily = (item:Family) => {save.reset();setRules(item.attributes);setFamily(item);};
  const changeRule = (index:number,patch:Partial<Rule>) => setRules(current => current.map((r,i) => i === index ? {...r,...patch} : r));
  return <Panel title="Danh mục & dữ liệu tham chiếu"><div className="pim-core-tabs"><button onClick={() => setTab("families")} aria-pressed={tab==="families"}>Họ sản phẩm & thuộc tính</button><button onClick={() => setTab("brands")} aria-pressed={tab==="brands"}>Thương hiệu</button></div>
    <ErrorMessage error={families.error || brands.error}/>
    {tab === "families" ? <><button className={button} disabled={!canEdit} onClick={() => openFamily({code:"",label:"",version:0,attributes:[]})}>Thêm họ sản phẩm</button><Table heads={["Mã","Tên","Phiên bản","Thuộc tính","Sản phẩm"]}>{families.data?.map(f => <tr key={f.code}><td><button className="pim-link" onClick={() => openFamily(f)}>{f.code}</button></td><td>{f.label}</td><td>{f.version}</td><td>{f.attributes.length}</td><td>{products.data?.filter(p => p.family === f.code).length ?? 0}</td></tr>)}</Table><Notice>Các họ sản phẩm đang có dữ liệu nhưng chưa có schema: {Array.from(new Set(products.data?.map(p => p.family))).filter(code => !families.data?.some(f => f.code === code)).join(", ") || "Không có"}. Có thể tạo schema với đúng mã họ sản phẩm để bổ sung quy tắc.</Notice></> : <><button className={button} disabled={!canEdit} onClick={() => {save.reset();setBrand({id:"",code:"",label:""});}}>Thêm thương hiệu</button><Table heads={["Mã","Tên","Website","Sản phẩm"]}>{brands.data?.map(b => <tr key={b.id}><td><button className="pim-link" onClick={() => { save.reset();setBrand(b); }}>{b.code}</button></td><td>{b.label}</td><td>{b.website || "—"}</td><td>{products.data?.filter(p => p.brandCode===b.code).map(p => p.sku).join(", ") || "Chưa gắn sản phẩm"}</td></tr>)}</Table></>}
    {(family || brand) && <Modal title={family ? "Schema họ sản phẩm" : "Thông tin thương hiệu"} close={() => {setFamily(null);setBrand(null);}} busy={save.isPending}><form className="pim-core-form" onSubmit={e => { e.preventDefault();save.mutate(new FormData(e.currentTarget)); }}>
      <Field label="Mã"><input name="code" required readOnly={!!(family?.version || brand?.id)} defaultValue={family?.code ?? brand?.code} disabled={!canEdit}/></Field>
      <Field label="Tên"><input name="label" required defaultValue={family?.label ?? brand?.label} disabled={!canEdit}/></Field>
      {family ? <><Notice>Đơn vị ghi trong schema là đơn vị chuẩn. Khi schema đã được sử dụng, đổi kiểu, đơn vị hoặc xóa thuộc tính sẽ bị chặn.</Notice>{rules.map((r,i) => <fieldset key={i} className="pim-rule"><legend>Thuộc tính {i+1}</legend><div className="pim-core-fields">
        <Field label="Mã thuộc tính"><input required value={r.code} disabled={!canEdit} onChange={e => changeRule(i,{code:e.target.value})}/></Field><Field label="Tên thuộc tính"><input required value={r.label} disabled={!canEdit} onChange={e => changeRule(i,{label:e.target.value})}/></Field>
        <Field label="Kiểu"><select value={r.type} disabled={!canEdit} onChange={e => changeRule(i,{type:e.target.value as Rule["type"]})}><option value="text">Văn bản</option><option value="number">Số</option><option value="enum">Lựa chọn</option></select></Field>
        <Field label={r.type==="enum" ? "Giá trị cho phép (phân cách bằng dấu phẩy)" : "Đơn vị chuẩn"}><input value={r.type==="enum" ? r.options?.join(",") ?? "" : r.unit ?? ""} disabled={!canEdit} onChange={e => changeRule(i,r.type==="enum" ? {options:e.target.value.split(",").map(s=>s.trim())} : {unit:e.target.value})}/></Field>
        <label><input type="checkbox" checked={r.required} disabled={!canEdit} onChange={e=>changeRule(i,{required:e.target.checked})}/> Bắt buộc trước duyệt</label></div>
        <button type="button" className="pim-secondary-button" disabled={!canEdit} onClick={()=>setRules(current=>current.filter((_,j)=>j!==i))}>Bỏ thuộc tính</button></fieldset>)}
        <button type="button" disabled={!canEdit} className="pim-secondary-button" onClick={()=>setRules(current=>[...current,{code:"",label:"",type:"text",required:false}])}>Thêm thuộc tính</button></> : <><Field label="Mô tả"><textarea name="description" defaultValue={brand?.description} disabled={!canEdit}/></Field><Field label="Website"><input name="website" type="url" defaultValue={brand?.website} disabled={!canEdit}/></Field></>}
      <ErrorMessage error={save.error}/><button className={button} disabled={!canEdit || save.isPending}>Lưu</button></form></Modal>}
  </Panel>;
}

function Mappings({ product }: { product:Product }) {
  const [open,setOpen] = useState(false); const session=useSession(); const refresh=useRefresh();
  const query=useQuery({queryKey:["mappings"],queryFn:catalog.mappings});
  const mutation=useMutation({mutationFn:async (form:FormData) => {
    const body={ productId:product.id,channel:text(form,"channel"),listingId:text(form,"listingId"),variantId:text(form,"variantId"),uom:product.uom,effectiveAt:new Date().toISOString() };
    const previous=query.data?.find(m=>m.channel===body.channel && m.listingId===body.listingId && m.variantId===body.variantId && m.status==="active");
    if (previous) return catalog.replaceMapping(previous,body);
    return catalog.createMapping(body);
  },onSuccess:async()=>{setOpen(false);await refresh();}});
  return <><Notice>Scope: {shop}. Một listing/variant chỉ có một mapping hiệu lực. Khi thay mapping, bản cũ được giữ và đơn đã nhập tiếp tục dùng snapshot cũ.</Notice><button className={button} disabled={!roles(session,"CatalogEditor")} onClick={()=>{mutation.reset();setOpen(true);}}>Thêm / thay mapping</button><ErrorMessage error={query.error}/>
    <Table heads={["Kênh","Listing","Variant","Version mapping","Hiệu lực","Trạng thái"]}>{query.data?.filter(m=>m.productId===product.id).map(m=><tr key={m.id}><td>{m.channel}</td><td>{m.listingId}</td><td>{m.variantId}</td><td>{m.mappingVersion}</td><td>{when(m.effectiveAt)}</td><td>{m.status}</td></tr>)}</Table>
    {open && <Modal title="Ánh xạ SKU theo shop" close={()=>setOpen(false)} busy={mutation.isPending}><form className="pim-core-form" onSubmit={e=>{e.preventDefault();mutation.mutate(new FormData(e.currentTarget));}}><Field label="Kênh"><select name="channel"><option>TIKTOK</option><option>SHOPEE</option><option>D2C</option></select></Field><Field label="Listing ID"><input name="listingId" required/></Field><Field label="Variant ID"><input name="variantId" required/></Field><Notice>Mapping trùng khóa đang active sẽ được thay bằng SKU {product.sku}. Việc thay thế được thực hiện trong một giao dịch và giữ lịch sử.</Notice><ErrorMessage error={mutation.error}/><button className={button} disabled={mutation.isPending}>Xác nhận lưu mapping</button></form></Modal>}</>;
}
function PriceSimulator({product}:{product:Product}) {
  const [vouchers,setVouchers]=useState([{amount:"",funding:"seller"}]);
  const quote=useMutation({mutationFn:(form:FormData)=>catalog.quote({currency:product.currency,salePriceMinor:minorAmount(text(form,"sale")),costMinor:minorAmount(text(form,"cost")),sellerFeeRate:number(form,"fee"),otherCostsMinor:minorAmount(text(form,"other")),minimumMarginRate:number(form,"margin"),vouchers:vouchers.filter(v=>v.amount!=="").map(v=>({amountMinor:minorAmount(v.amount),funding:v.funding}))})});
  return <><Notice>Mô phỏng giả định cho {product.currency ?? "tiền tệ chưa xác nhận"}, dùng đơn vị nhỏ nhất. Không cập nhật giá đã lưu. Voucher người bán và trợ giá sàn được tách riêng; trợ giá sàn chỉ nhập khi đã xác nhận đủ điều kiện.</Notice><form className="pim-core-form" onSubmit={e=>{e.preventDefault();quote.mutate(new FormData(e.currentTarget));}}><div className="pim-core-fields">
    {[["sale","Giá bán",product.salePriceMinor],["cost","Giá vốn",product.costMinor],["fee","Tỷ lệ phí (0–1)",product.sellerFeeRate],["other","Chi phí biến đổi khác",product.otherCostsMinor],["margin","Biên tối thiểu (0–1)",product.minimumMarginRate]].map(([key,label,value])=><Field key={String(key)} label={String(label)}><input name={String(key)} type="number" min="0" step={key==="fee"||key==="margin"?"0.0001":"1"} defaultValue={value??""} max={key==="fee"||key==="margin"?"1":undefined}/></Field>)}
    </div>{vouchers.map((voucher,i)=><div className="pim-actions" key={i}><Field label={"Voucher "+(i+1)}><input aria-label={"Giá trị voucher "+(i+1)} type="number" min="0" step="1" value={voucher.amount} onChange={e=>setVouchers(current=>current.map((v,j)=>j===i?{...v,amount:e.target.value}:v))}/></Field><select aria-label={"Nguồn tài trợ "+(i+1)} value={voucher.funding} onChange={e=>setVouchers(current=>current.map((v,j)=>j===i?{...v,funding:e.target.value}:v))}><option value="seller">Người bán tài trợ</option><option value="platform">Sàn tài trợ</option></select><button type="button" onClick={()=>setVouchers(current=>current.filter((_,j)=>i!==j))}>Bỏ</button></div>)}
    <div className="pim-actions"><button type="button" className="pim-secondary-button" onClick={()=>setVouchers(current=>[...current,{amount:"",funding:"seller"}])}>Thêm voucher</button><button className={button} disabled={quote.isPending}>Tính biên giá</button></div><ErrorMessage error={quote.error}/>
    {quote.data && <div role="status" className="pim-notice"><b>{quote.data.status==="passed"?"Đạt biên giả định":quote.data.status==="blocked"?"Dưới biên tối thiểu":"Thiếu dữ liệu"}</b>{quote.data.reason ? <p>{String(quote.data.reason)}</p> : <><p>Doanh thu người bán: {String(quote.data.netRevenueMinor)} · Phí: {String(quote.data.feeMinor)} · Biên đóng góp: {String(quote.data.contributionMinor)}</p><p>Tỷ lệ biên: {(Number(quote.data.marginRate)*100).toFixed(2)}%</p><p>{String(quote.data.assumption)}</p></>}</div>}
  </form></>;
}

export function Operations({ initial="imports" }: { initial?:string }) {
  const [tab,setTab]=useState(initial);
  return <Panel title="Vận hành dữ liệu"><div className="pim-core-tabs">{[["imports","Nhập CSV"],["cases","Ngoại lệ"],["exports","Kiểm tra & xuất"],["owners","Quyền dữ liệu"],["sources","Nguồn dữ liệu"],["reports","Báo cáo"]].map(([key,label])=><button key={key} aria-pressed={tab===key} onClick={()=>setTab(key)}>{label}</button>)}</div>{tab==="imports"?<Imports/>:tab==="cases"?<Cases/>:tab==="exports"?<Exports/>:tab==="owners"?<Ownership/>:tab==="sources"?<Sources/>:<Reports/>}</Panel>;
}
function parseCsv(input:string):string[][] {
  const rows:string[][]=[];let row:string[]=[];let cell="";let quoted=false;
  const text=input.replace(/^\uFEFF/,"");
  for(let i=0;i<text.length;i++){
    const c=text[i];
    if(c==='"'){if(quoted&&text[i+1]==='"'){cell+='"';i++;}else quoted=!quoted;}
    else if(c===","&&!quoted){row.push(cell);cell="";}
    else if((c==="\n"||c==="\r")&&!quoted){if(c==="\r"&&text[i+1]==="\n")i++;row.push(cell);if(row.some(x=>x.trim()))rows.push(row);row=[];cell="";}
    else cell+=c;
  }
  if(quoted)throw new Error("CSV có dấu nháy chưa đóng.");
  row.push(cell);if(row.some(x=>x.trim()))rows.push(row);return rows;
}
function Imports(){
  const [batch,setBatch]=useState<Awaited<ReturnType<typeof catalog.preview>>|null>(null);const [detail,setDetail]=useState<typeof batch>(null);
  const [file,setFile]=useState<File|null>(null);const session=useSession();const refresh=useRefresh();const products=useProducts();
  const data=useQuery({queryKey:["batches"],queryFn:catalog.batches});
  const preview=useMutation({mutationFn:async()=>{
    if(!file)throw new Error("Chọn file CSV.");
    const [headers,...records]=parseCsv(await file.text());
    if(!headers||["sku","name","family"].some(key=>!headers.includes(key)))throw new Error("Cần cột sku,name,family; cột version bắt buộc khi cập nhật sản phẩm có sẵn.");
    if(headers.some(h=>!["sku","name","family","version"].includes(h)))throw new Error("Importer cơ bản chỉ nhận sku,name,family,version. Bỏ cột không hỗ trợ để tránh mất dữ liệu.");
    const lines=records.map((values,i)=>{
      const row=Object.fromEntries(headers.map((key,j)=>[key,values[j]?.trim()??""]));
      const expectedVersion=row.version?Number(row.version):null;
      if(expectedVersion!==null&&(!Number.isSafeInteger(expectedVersion)||expectedVersion<1))throw new Error("Version sai tại dòng "+(i+2));
      const line={lineNumber:i+2,sku:row.sku,name:row.name,family:row.family,expectedVersion};
      return {...line,rawJson:JSON.stringify(line)};
    });
    if(!lines.length)throw new Error("CSV không có dữ liệu.");
    return catalog.preview(file.name,lines);
  },onSuccess:result=>setBatch(result)});
  const commit=useMutation({mutationFn:()=>catalog.commit(batch!.id),onSuccess:async(result)=>{setBatch(result);await refresh();}});
  const errors=(item:NonNullable<typeof batch>)=>downloadCsv("pim-import-errors.csv",[["line","status","error"],...item.rows.filter(r=>r.error).map(r=>[r.lineNumber,r.status,r.error])]);
  return <><Notice>Luồng: chọn file → xem trước từ backend → xác nhận ghi. SKU đã có cần đúng version; nhập lại cùng nội dung không tạo batch hoặc tác động thứ hai.</Notice>
    <div className="pim-actions"><input aria-label="File CSV sản phẩm" type="file" accept=".csv,text/csv" onChange={e=>{setFile(e.target.files?.[0]??null);setBatch(null);preview.reset();commit.reset();}}/><button className={button} disabled={!roles(session,"CatalogEditor")||preview.isPending||!file} onClick={()=>preview.mutate()}>Xem trước CSV</button>
    <button className="pim-secondary-button" disabled={products.isFetching||!!products.error} onClick={()=>downloadCsv("pim-catalog-template.csv",[["sku","name","family","version"],...(products.data?.map(p=>[p.sku,p.name,p.family,p.version])??[])])}>Tải danh mục / mẫu cập nhật</button></div><ErrorMessage error={preview.error||commit.error||data.error}/>
    {batch&&<div className="pim-notice"><b>{batch.fileName} · {batch.status}</b><p>{batch.rows.filter(r=>r.status!=="rejected").length} dòng hợp lệ · {batch.rows.filter(r=>r.status==="rejected").length} dòng lỗi</p><Table heads={["Dòng","Trạng thái","Lỗi"]}>{batch.rows.map(r=><tr key={r.lineNumber}><td>{r.lineNumber}</td><td>{r.status}</td><td>{r.error||"—"}</td></tr>)}</Table><div className="pim-actions"><button className={button} disabled={batch.status!=="previewed"||commit.isPending} onClick={()=>commit.mutate()}>Xác nhận nhập dữ liệu</button><button className="pim-secondary-button" onClick={()=>errors(batch)}>Tải lỗi từng dòng</button></div></div>}
    <h2>Lịch sử batch</h2><Table heads={["File","Trạng thái","Dòng hợp lệ","Lỗi","Thời điểm"]}>{data.data?.map(b=><tr key={b.id}><td><button data-row-detail className="pim-link" onClick={()=>setDetail(b)}>{b.fileName}</button></td><td>{b.status}</td><td>{b.rows?.filter(r=>r.status!=="rejected").length??"—"}</td><td>{b.rows?.filter(r=>r.status==="rejected").length??"—"}</td><td>{when(b.createdAt)}</td></tr>)}</Table>
    {detail&&<Modal title={detail.fileName} close={()=>setDetail(null)}><Notice>Checksum: {detail.checksum}</Notice><Table heads={["Dòng","Trạng thái","Lỗi"]}>{detail.rows.map(r=><tr key={r.lineNumber}><td>{r.lineNumber}</td><td>{r.status}</td><td>{r.error||"—"}</td></tr>)}</Table><button className={button} onClick={()=>errors(detail)}>Tải lỗi từng dòng</button></Modal>}</>;
}
function Cases(){
  const data=useQuery({queryKey:["cases"],queryFn:catalog.cases});const products=useProducts();const session=useSession();const refresh=useRefresh();
  const [selected,setSelected]=useState<Case|"new"|null>(null);
  const mutation=useMutation({mutationFn:(form:FormData)=>{
    const body={owner:text(form,"owner"),ownerRole:text(form,"ownerRole"),dueAt:text(form,"dueAt")?new Date(text(form,"dueAt")).toISOString():null,action:text(form,"action"),evidence:text(form,"evidence"),verifiedOutcome:text(form,"verifiedOutcome")||null,status:text(form,"status")};
    if(selected==="new")return catalog.createCase({...body,productId:text(form,"productId")||null,reasonCode:text(form,"reason")});
    return catalog.updateCase(selected as Case,body);
  },onSuccess:async()=>{setSelected(null);await refresh();}});
  const canWork=roles(session,"CatalogEditor","Steward","CatalogApprover");const canClose=roles(session,"CatalogApprover");
  const terminal=selected&&selected!=="new"&&["closed","ignored"].includes(selected.status);
  return <><button className={button} disabled={!roles(session,"CatalogEditor","Steward")} onClick={()=>{mutation.reset();setSelected("new");}}>Mở ngoại lệ</button><ErrorMessage error={data.error}/><Table heads={["Lý do","Owner","Hạn xử lý","Trạng thái"]}>{data.data?.map(c=><tr key={c.id}><td><button data-row-detail className="pim-link" onClick={()=>{mutation.reset();setSelected(c);}}>{c.reasonCode}</button></td><td>{c.owner||c.ownerRole}</td><td>{when(c.dueAt)}</td><td>{c.status}</td></tr>)}</Table>
    {selected&&<Modal title={selected==="new"?"Mở hồ sơ ngoại lệ":selected.reasonCode} close={()=>setSelected(null)} busy={mutation.isPending}><form className="pim-core-form" onSubmit={e=>{e.preventDefault();mutation.mutate(new FormData(e.currentTarget));}}>
      {selected==="new"&&<><Field label="Lý do"><input name="reason" required/></Field><Field label="Sản phẩm"><select name="productId"><option value="">Chung catalog</option>{products.data?.map(p=><option value={p.id} key={p.id}>{p.sku}</option>)}</select></Field></>}
      <Field label="Nhóm phụ trách"><input name="ownerRole" required defaultValue={selected==="new"?"CatalogEditor":selected.ownerRole}/></Field><Field label="Người phụ trách"><input name="owner" required defaultValue={selected==="new"?"":selected.owner}/></Field>
      <Field label="Hạn xử lý (giờ local)"><input name="dueAt" type="datetime-local" defaultValue={selected!=="new"&&selected.dueAt?new Date(new Date(selected.dueAt).getTime()-new Date(selected.dueAt).getTimezoneOffset()*60000).toISOString().slice(0,16):""}/></Field>
      <Field label="Hành động xử lý"><textarea name="action" required defaultValue={selected==="new"?"":selected.action}/></Field>
      <Field label="Bằng chứng / tham chiếu"><textarea name="evidence" required defaultValue={selected==="new"?"":selected.evidence}/></Field>
      {selected!=="new"&&<><Field label="Trạng thái"><select name="status" defaultValue={selected.status}>{["open","waitingExternal",...(canClose?["pendingApproval","closed","ignored"]:[])].map(s=><option key={s}>{s}</option>)}{terminal&&<option>{selected.status}</option>}</select></Field><Field label="Kết quả hậu kiểm (bắt buộc khi đóng)"><textarea name="verifiedOutcome" defaultValue={selected.verifiedOutcome??""}/></Field></>}
      <Notice>Chưa có kết quả xác minh thì giữ trạng thái chờ phản hồi. Đóng hoặc bỏ qua cần tài khoản có quyền duyệt và bằng chứng.</Notice><ErrorMessage error={mutation.error}/><button className={button} disabled={!canWork||mutation.isPending||!!terminal}>Lưu hồ sơ</button>
    </form></Modal>}</>;
}
function Exports(){
  const products=useProducts();const maps=useQuery({queryKey:["mappings"],queryFn:catalog.mappings});const attempts=useQuery({queryKey:["attempts"],queryFn:catalog.attempts});const session=useSession();const refresh=useRefresh();
  const [channel,setChannel]=useState("TIKTOK");const [selected,setSelected]=useState<Awaited<ReturnType<typeof catalog.attempts>>[number]|null>(null);
  const [results,setResults]=useState<{sku:string;status:string;reason:string}[]>([]);const [withdrawBusy,setWithdrawBusy]=useState(false);
  const exportData=useMutation({mutationFn:async()=>{
    const eligible=maps.data?.filter(m=>m.channel===channel&&m.status==="active"&&products.data?.some(p=>p.id===m.productId&&["APPROVED","EXPORTED"].includes(p.status ?? "")))??[];
    if(!eligible.length)throw new Error("Chưa có sản phẩm đã duyệt với mapping active trong kênh/shop này.");
    const files:string[]=[];
    const outcomes:typeof results=[];
    for(const mapping of eligible){
      const product=products.data!.find(p=>p.id===mapping.productId)!;
      try{const current=await productsService.getById(product.id); const attempt=await catalog.export(product.id,mapping.id,current.version!);if (!attempt.csvContent) throw new Error("Lô xuất cũ chưa có file snapshot. Mở lịch sử để tải lại."); files.push(attempt.csvContent);outcomes.push({sku:product.sku,status:"EXPORTED",reason:"Đã ghi nhận xuất file"});}
      catch(error){outcomes.push({sku:product.sku,status:"BLOCKED",reason:apiError(error)});}
    }
    setResults(outcomes);if(files.length)downloadText("pim-"+channel+"-"+shop+".csv",files[0]+files.slice(1).map(content=>"\r\n"+content.slice(content.indexOf("\r\n")+2)).join(""));
  },onSettled:refresh});
  const redownload=useMutation({mutationFn:catalog.downloadExport});
  const evidence=useMutation({mutationFn:(form:FormData)=>catalog.evidence(selected!.id,text(form,"evidence")),onSuccess:async()=>{setSelected(null);await refresh();}});
  return <><Notice>Xuất CSV nội bộ theo từng mapping (chưa phải mẫu upload đã nghiệm thu của sàn). Sản phẩm lỗi bị chặn riêng. Chỉ ghi PublishedExternal khi người có quyền nhập bằng chứng nguồn; hệ thống không đăng trực tiếp lên sàn.</Notice><div className="pim-actions"><select aria-label="Kênh xuất" value={channel} onChange={e=>setChannel(e.target.value)}><option>TIKTOK</option><option>SHOPEE</option><option>D2C</option></select><span>Shop: {shop}</span><button className={button} disabled={!roles(session,"CatalogApprover")||exportData.isPending||products.isFetching||maps.isFetching||!!products.error||!!maps.error} onClick={()=>exportData.mutate()}>Xuất sản phẩm đã duyệt</button></div><ErrorMessage error={exportData.error||attempts.error||maps.error}/>
    {results.length>0&&<Table heads={["SKU","Kết quả","Lý do"]}>{results.map((r,i)=><tr key={i}><td>{r.sku}</td><td>{r.status}</td><td>{r.reason}</td></tr>)}</Table>}
    <Table heads={["Sản phẩm","Mapping","Trạng thái","Bằng chứng","Thời điểm"]}>{attempts.data?.map(a=><tr key={a.id}><td><button data-row-detail className="pim-link" onClick={()=>{evidence.reset();setSelected(a);}}>{products.data?.find(p=>p.id===a.productId)?.sku??a.productId}</button></td><td>{a.mappingId}</td><td>{a.status}</td><td>{a.evidence}</td><td>{when(a.createdAt)}</td></tr>)}</Table>
    {selected&&<Modal title="Kết quả xuất & bằng chứng đăng" close={()=>setSelected(null)} busy={evidence.isPending||withdrawBusy}><Notice>{selected.status} · phiên bản sản phẩm {selected.productVersion}</Notice><p>{selected.evidence}</p><button className="pim-secondary-button" disabled={redownload.isPending} onClick={()=>redownload.mutate(selected.id)}>Tải lại CSV từ snapshot</button><ErrorMessage error={redownload.error}/>{selected.status==="exported"&&<form className="pim-core-form" onSubmit={e=>{e.preventDefault();evidence.mutate(new FormData(e.currentTarget));}}><Field label="Bằng chứng xác nhận từ nguồn"><textarea name="evidence" required/></Field><ErrorMessage error={evidence.error}/><button className={button} disabled={!roles(session,"CatalogApprover")||evidence.isPending}>Ghi nhận xác nhận nguồn</button></form>}<WithdrawalPanel attempt={selected} onBusy={setWithdrawBusy} onUpdated={async next=>{setSelected(next);await refresh();}}/></Modal>}</>;
}
function WithdrawalPanel({attempt,onBusy,onUpdated}:{attempt:Attempt;onBusy:(busy:boolean)=>void;onUpdated:(next:Attempt)=>Promise<void>}){
 const session=useSession(),command=useRef<{signature:string;key:string}|null>(null);
 const mutation=useMutation({mutationFn:async(form:FormData)=>{const action=text(form,"action"),body=action==="confirmation"?{expectedVersion:attempt.version,evidence:text(form,"evidence"),effectiveAt:new Date(text(form,"effectiveAt")).toISOString()}:{expectedVersion:attempt.version,reason:text(form,"reason")};const signature=JSON.stringify({action,body});if(command.current?.signature!==signature)command.current={signature,key:crypto.randomUUID()};return (await http.post<Attempt>(`/exports/${attempt.id}/withdrawal-${action}`,body,{headers:{"Idempotency-Key":command.current.key}})).data;},onMutate:()=>onBusy(true),onSuccess:async data=>{command.current=null;await onUpdated(data);},onSettled:()=>onBusy(false)});
 const writable=roles(session,"CatalogEditor","CatalogApprover","Steward"),maker=attempt.withdrawalRequestedBy===session.data?.username;
 return <section aria-label="Gỡ listing theo xác nhận nguồn" className="mt-5 space-y-3 rounded-lg border border-slate-200 p-4"><h3>Gỡ listing theo xác nhận nguồn</h3><Notice>Đề nghị gỡ chỉ mở hồ sơ chờ. Chỉ ghi ngừng bán/mapping withdrawn khi người khác xác nhận chứng cứ nguồn; PIM không gọi API gỡ sàn trong bản local.</Notice>{attempt.withdrawalReason&&<p className="break-words">Đề nghị: {attempt.withdrawalRequestedBy} · {attempt.withdrawalReason}</p>}{attempt.status==="publishedExternal"&&writable&&<form className="pim-core-form" onSubmit={e=>{e.preventDefault();mutation.mutate(new FormData(e.currentTarget));}}><input type="hidden" name="action" value="request"/><Field label="Lý do đề nghị gỡ listing"><textarea name="reason" required maxLength={1000}/></Field><button className={button} disabled={mutation.isPending}>Đề nghị gỡ listing</button></form>}{attempt.status==="withdrawalPending"&&<><p role="status">Đang chờ nguồn xác nhận gỡ. Mapping vẫn hiệu lực; OMS chưa nhận ngừng bán.</p>{roles(session,"CatalogApprover")&&!maker&&<form className="pim-core-form" onSubmit={e=>{e.preventDefault();mutation.mutate(new FormData(e.currentTarget));}}><input type="hidden" name="action" value="confirmation"/><Field label="Bằng chứng nguồn xác nhận gỡ"><textarea name="evidence" required maxLength={2000}/></Field><Field label="Thời điểm nguồn ngừng bán"><input name="effectiveAt" type="datetime-local" required/></Field><button className={button} disabled={mutation.isPending}>Xác nhận nguồn đã gỡ</button></form>}{maker&&<form className="pim-core-form" onSubmit={e=>{e.preventDefault();mutation.mutate(new FormData(e.currentTarget));}}><input type="hidden" name="action" value="cancel"/><Field label="Lý do hủy đề nghị chưa xác nhận"><input name="reason" required maxLength={1000}/></Field><button className="pim-secondary-button" disabled={mutation.isPending}>Hủy đề nghị gỡ</button></form>}</>}{attempt.status==="withdrawn"&&<><p>Đã xác nhận nguồn: {attempt.withdrawalConfirmedBy} · {when(attempt.withdrawalEffectiveAt??undefined)}</p><p className="break-words">{attempt.withdrawalEvidence}</p>{writable&&<a className="pim-link" href={`/api/pim/exports/${attempt.id}/withdrawal-handoff`} download>Tải gói H03 ngừng bán</a>}</>}<ErrorMessage error={mutation.error}/></section>;
}
function Ownership(){
 const query=useQuery({queryKey:["owners"],queryFn:catalog.owners});
 return <><Notice>Quyền được kiểm tra ở API. Bảng này hiển thị cấu hình quyền theo trường đang có hiệu lực.</Notice><ErrorMessage error={query.error}/><Table heads={["Trường","Owner","Role được sửa","Nguồn"]}>{query.data?.map(o=><tr key={o.id}><td>{o.field}</td><td>{o.ownerRole}</td><td>{JSON.parse(o.allowedRolesJson).join(", ")}</td><td>{JSON.parse(o.sourceSystemsJson).join(", ")}</td></tr>)}</Table></>;
}
export function Reports(){
 const products=useProducts();const media=useMedia();const mappings=useQuery({queryKey:["mappings"],queryFn:catalog.mappings});const cases=useQuery({queryKey:["cases"],queryFn:catalog.cases});
 const [channel,setChannel]=useState("TIKTOK");const snapshot=products.dataUpdatedAt?new Date(products.dataUpdatedAt).toISOString():"Chưa tải";
 const failed=products.error||media.error||mappings.error||cases.error;
 const rows=products.data?.map(p=>[p.sku,p.name,p.status,p.completeness,media.data?.filter(a=>a.productId===p.id&&!!a.fileName&&!a.rightsRevoked&&(!a.rightsEffectiveUntil||new Date(a.rightsEffectiveUntil)>new Date())).length??null,mappings.data?.filter(m=>m.productId===p.id&&m.channel===channel&&m.status==="active").length??null])??[];
 return <><h2>Báo cáo chất lượng catalog</h2><Notice>Scope: {legal} / {shop} / {channel} · Timezone: Asia/Ho_Chi_Minh · snapshotAt: {snapshot} · definitionVersion: pim-basic-v1. Độ hoàn thiện là checklist cơ bản, không phải điểm SEO hay xác nhận của sàn.</Notice><ErrorMessage error={failed}/><div className="pim-actions"><select aria-label="Kênh báo cáo" value={channel} onChange={e=>setChannel(e.target.value)}><option>TIKTOK</option><option>SHOPEE</option><option>D2C</option></select><button className={button} disabled={!!failed||products.isPending||media.isPending||mappings.isPending||cases.isPending} onClick={()=>downloadCsv("pim-report.csv",[["legalEntityId",legal,"shop",shop,"channel",channel,"snapshotAt",snapshot,"timezone","Asia/Ho_Chi_Minh","definitionVersion","pim-basic-v1"],["sku","name","status","basicCompleteness","validAssets","activeMappings"],...rows])}>Xuất báo cáo CSV</button></div>
 <div className="pim-report-cards">{[["Sản phẩm",products.data?.length],["Variant/SKU có mapping",mappings.data?new Set(mappings.data.filter(m=>m.status==="active"&&m.channel===channel).map(m=>m.productId)).size:undefined],["Ngoại lệ chưa kết thúc",cases.data?.filter(c=>!["closed","ignored"].includes(c.status)).length],["Nguồn chưa tải / lỗi",[products,media,mappings,cases].filter(q=>q.isPending||q.isError).length]].map(([label,value])=><article key={String(label)}><small>{label}</small><strong>{value??"Chưa có dữ liệu"}</strong></article>)}</div>
 <Table heads={["SKU","Tên","Trạng thái","Hoàn thiện cơ bản","Media hợp lệ","Mapping active"]}>{rows.map((row,i)=><tr key={i}>{row.map((cell,j)=><td key={j}>{cell??"Chưa có dữ liệu"}</td>)}</tr>)}</Table></>;
}
function Sources(){
 const data=useQuery({queryKey:["sources"],queryFn:catalog.sources});const session=useSession();const refresh=useRefresh();
 const mutation=useMutation({mutationFn:(form:FormData)=>catalog.switchSource(text(form,"shop"),text(form,"target"),number(form,"version")!,text(form,"checkpoint")),onSuccess:refresh});
 const confirm=useMutation({mutationFn:(source:NonNullable<typeof data.data>[number])=>catalog.confirmSource(source.shopId,source.version),onSuccess:refresh});
 return <><Notice>Chuyển nguồn phải freeze, đối chiếu và được người khác xác nhận. Checkpoint cần dẫn tới biên bản đối chiếu ID/mapping và hồ sơ đang mở. Nguồn Connected hoặc Frozen khóa ghi local; chưa có adapter thì giữ Standalone.</Notice><ErrorMessage error={data.error||mutation.error||confirm.error}/>
 <Table heads={["Shop","Nguồn","Version","Checkpoint","Yêu cầu chờ"]}>{data.data?.map(s=><tr key={s.shopId}><td>{s.shopId}</td><td>{s.mode}</td><td>{s.version}</td><td>{s.checkpoint}</td><td>{s.pendingMode??"—"} {s.pendingMode&&roles(session,"CatalogApprover")&&<button className="pim-secondary-button" disabled={s.requestedBy===session.data?.username||confirm.isPending} onClick={()=>confirm.mutate(s)}>Xác nhận chuyển nguồn</button>}</td></tr>)}</Table>
 {roles(session,"Admin")&&<form className="pim-core-form" onSubmit={e=>{e.preventDefault();mutation.mutate(new FormData(e.currentTarget));}}><Field label="Shop"><select name="shop" onChange={e=>{const input=e.currentTarget.form?.elements.namedItem("version") as HTMLInputElement;input.value=String(data.data?.find(s=>s.shopId===e.target.value)?.version??0);}}>{data.data?.map(s=><option key={s.shopId}>{s.shopId}</option>)}</select></Field><input type="hidden" name="version" value={data.data?.[0]?.version??0}/><Field label="Đích chuyển"><select name="target"><option value="connected">Connected</option><option value="standalone">Standalone</option></select></Field><Field label="Checkpoint / biên bản đối chiếu"><textarea name="checkpoint" required minLength={10}/></Field><label><input type="checkbox" required/> Đã đối chiếu ID, mapping và hồ sơ đang mở; đã xác định adapter nhận nguồn.</label><button className={button} disabled={mutation.isPending||data.isFetching||!!data.error}>Freeze & đề nghị chuyển nguồn</button></form>}</>;
}


type PackageRecord={id:string;context:string;version:number;productVersion:number;netWeightKg:number;grossWeightKg:number;lengthCm:number;widthCm:number;heightCm:number;baseUnitsPerPack:number;tie:number|null;hi:number|null;sourceReference:string;measuredAt:string;measuredBy:string;reason:string};
const packageContexts={Product:"Sản phẩm",SalePack:"Kiện bán / đơn vị SKU",Carton:"Thùng",Pallet:"Pallet"};
function Packaging({product}:{product:Product}){
 const session=useSession(),refresh=useRefresh(),[open,setOpen]=useState(false),[context,setContext]=useState("SalePack"),[selected,setSelected]=useState<PackageRecord|null>(null),attempt=useRef<{signature:string;key:string}|null>(null);
 const query=useQuery({queryKey:["packaging",product.id],queryFn:()=>http.get<{version:number;status:string;verifiedSalePack:boolean;records:PackageRecord[]}>(`/products/${product.id}/packaging`).then(r=>r.data)});
 const mutation=useMutation({mutationFn:async(form:FormData)=>{const body={expectedProductVersion:query.data!.version,context,netWeight:number(form,"netWeight"),grossWeight:number(form,"grossWeight"),weightUnit:text(form,"weightUnit"),length:number(form,"length"),width:number(form,"width"),height:number(form,"height"),dimensionUnit:text(form,"dimensionUnit"),baseUnitsPerPack:number(form,"baseUnitsPerPack"),sourceReference:text(form,"sourceReference"),measuredAt:new Date(text(form,"measuredAt")).toISOString(),reason:text(form,"reason"),tie:number(form,"tie"),hi:number(form,"hi")};const signature=JSON.stringify(body);if(attempt.current?.signature!==signature)attempt.current={signature,key:crypto.randomUUID()};return http.post(`/products/${product.id}/packaging`,body,{headers:{"Idempotency-Key":attempt.current.key}});},onSuccess:async()=>{attempt.current=null;setOpen(false);await refresh();}});
 const latest=query.data?.records.find(x=>x.context===context),canWrite=roles(session,"CatalogEditor")&&product.status!=="ARCHIVED";
 return <section aria-label="Hồ sơ đóng gói" className="space-y-4"><Notice>Số đo được lưu riêng theo ngữ cảnh và phiên bản, chuẩn hóa về kg/cm. Nguồn và thời điểm đo phải có căn cứ. Thay đổi tạo bản mới, đưa bản đã duyệt về nháp; lịch sử xuất cũ giữ nguyên.</Notice><ErrorMessage error={query.error}/>{query.isPending?<p role="status">Đang tải hồ sơ đo…</p>:query.data&&<><p>{query.data.verifiedSalePack?"Kiện bán: đã xác minh nguồn và khớp số đo hiện hành.":"Kiện bán: cần xác minh nguồn đo trước khi gửi duyệt hoặc xuất."}</p><div className="pim-actions">{canWrite&&<button className={button} onClick={()=>{mutation.reset();attempt.current=null;setContext("SalePack");setOpen(true);}}>Ghi phiên bản số đo</button>}<button className="pim-secondary-button" disabled={query.isFetching} onClick={()=>void query.refetch()}>Tải lại hồ sơ đo</button></div><Table heads={["Ngữ cảnh","Phiên bản","Khối lượng / kích thước chuẩn","Nguồn đo"]}>{query.data.records.map(row=><tr key={row.id}><td><button data-row-detail className="pim-link" aria-haspopup="dialog" onClick={()=>setSelected(row)}>{packageContexts[row.context as keyof typeof packageContexts]}</button></td><td>v{row.version} · sản phẩm v{row.productVersion}</td><td>{row.netWeightKg}/{row.grossWeightKg} kg · {row.lengthCm} × {row.widthCm} × {row.heightCm} cm</td><td>{row.sourceReference} · {row.measuredBy}</td></tr>)}</Table>{!query.data.records.length&&<p>Hồ sơ cũ chưa có nguồn đo được xác minh. Dữ liệu hiện có được giữ nguyên để đối chiếu.</p>}</>}
 {open&&query.data&&<Modal title="Ghi phiên bản số đo đóng gói" busy={mutation.isPending} close={()=>setOpen(false)}><Field label="Ngữ cảnh số đo"><select value={context} onChange={e=>setContext(e.target.value)}>{Object.entries(packageContexts).map(([key,label])=><option key={key} value={key}>{label}</option>)}</select></Field><form key={context} onSubmit={e=>{e.preventDefault();mutation.mutate(new FormData(e.currentTarget));}}><fieldset disabled={mutation.isPending} className="space-y-4"><div className="pim-core-fields">{[["netWeight","Khối lượng tịnh",latest?.netWeightKg??product.netWeight],["grossWeight","Khối lượng gộp cùng ngữ cảnh",latest?.grossWeightKg??product.grossWeight],["length","Chiều dài",latest?.lengthCm??product.dimensions?.length],["width","Chiều rộng",latest?.widthCm??product.dimensions?.width],["height","Chiều cao",latest?.heightCm??product.dimensions?.height],["baseUnitsPerPack","Số đơn vị cơ sở trong quy cách",latest?.baseUnitsPerPack??1]].map(([key,label,value])=><Field key={String(key)} label={String(label)}><input name={String(key)} type="number" min={key==="netWeight"?"0":"0.000001"} max="1000000" step="any" required defaultValue={value??""}/></Field>)}<Field label="Đơn vị khối lượng"><select name="weightUnit"><option>KG</option><option>G</option><option>LB</option></select></Field><Field label="Đơn vị kích thước"><select name="dimensionUnit"><option>CM</option><option>MM</option><option>M</option><option>IN</option></select></Field>{context==="Pallet"&&<><Field label="Tie: số thùng mỗi lớp"><input name="tie" type="number" min="1" step="1"/></Field><Field label="Hi: số lớp"><input name="hi" type="number" min="1" step="1"/></Field></>}<Field label="Nguồn đo / chứng từ quy cách"><input name="sourceReference" required maxLength={1000}/></Field><Field label="Thời điểm đo"><input name="measuredAt" type="datetime-local" required/></Field><Field label="Lý do thay đổi số đo"><input name="reason" required maxLength={1000}/></Field></div><p className="pim-notice">Kiện bán tương ứng 1 đơn vị SKU. Thùng/pallet khai báo lượng quy đổi có căn cứ; Tie/Hi không thay thế số lượng đơn vị cơ sở. Tệp bàn giao chỉ ghi sẵn sàng, chưa xác nhận WMS/kênh đã nhận.</p><button className={button}>{mutation.isPending?"Đang lưu…":"Lưu phiên bản số đo"}</button><ErrorMessage error={mutation.error}/></fieldset></form></Modal>}
 {selected&&<Modal title="Chi tiết phiên bản số đo" close={()=>setSelected(null)}><dl className="space-y-3 break-words"><div>{packageContexts[selected.context as keyof typeof packageContexts]} · v{selected.version} · Sản phẩm v{selected.productVersion}</div><div>Tịnh / gộp: {selected.netWeightKg} / {selected.grossWeightKg} kg</div><div>{selected.lengthCm} × {selected.widthCm} × {selected.heightCm} cm · {selected.baseUnitsPerPack} đơn vị cơ sở</div><div>Tie / Hi: {selected.tie??"Chưa khai báo"} / {selected.hi??"Chưa khai báo"}</div><div>Nguồn: {selected.sourceReference} · {when(selected.measuredAt)} · {selected.measuredBy}</div><div>{selected.reason}</div></dl><a className="pim-link" href={`/api/pim/products/${product.id}/packaging/${selected.id}/handoff`} download>Tải hồ sơ bàn giao WMS / kênh</a></Modal>}</section>;
}
