import axios, { type InternalAxiosRequestConfig } from "axios";

export const pimMode = process.env.NEXT_PUBLIC_PIM_MODE === "demo" ? "demo" : "api";
const apiBase = process.env.NEXT_PUBLIC_PIM_API_BASE ?? "/api/pim";
const demoBase = process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:3001";

export const http = axios.create({ baseURL: pimMode === "api" ? apiBase : demoBase, withCredentials: pimMode === "api", headers: { "Content-Type": "application/json" } });
let csrfToken: string | undefined;
let login: Promise<void> | undefined;
let settings: Promise<{ demoLogin: boolean }> | undefined;
// Keep JSON command identity after an unknown response; clear it only after a definitive result.
const pendingCommands=new Map<string,string>();
const commandSignatures=new WeakMap<object,string>();
const key = () => globalThis.crypto?.randomUUID?.() ?? `${Date.now()}-${Math.random()}`;
const authHeaders = { "X-Pim-Login": "1" };

export function authSettings() {
  settings ??= http.get<{ demoLogin: boolean }>("/auth/settings", { headers: authHeaders })
    .then(response => response.data).catch(error => { settings = undefined; throw error; });
  return settings;
}

export async function loginWithPassword({ username, password }: { username: string; password: string }) {
  const response = await http.post("/auth/login", { username, password }, { headers: authHeaders });
  csrfToken = response.data.csrfToken;
}

export function loginAs(username: string) {
  return loginWithPassword({ username, password: "PimDemo!2026" });
}

export async function logout() {
  await http.post("/auth/logout");
  csrfToken = undefined;
  login = undefined;
}

async function authenticate() {
  if (pimMode !== "api" || csrfToken) return;
  login ??= (async () => {
    const response = await http.get("/auth/csrf", { headers: authHeaders });
    csrfToken = response.data.csrfToken;
  })().finally(() => { login = undefined; });
  await login;
}
http.interceptors.request.use(async (config: InternalAxiosRequestConfig) => {
  if (pimMode !== "api" || config.headers["X-Pim-Login"]) return config;
  await authenticate();
  if (!config.method || ["get", "head", "options"].includes(config.method.toLowerCase())) return config;
  config.headers.set("X-CSRF-Token", csrfToken);
  if (!config.headers.has("Idempotency-Key")) {
    if (typeof FormData!=="undefined"&&config.data instanceof FormData) config.headers.set("Idempotency-Key",key());
    else {const signature=JSON.stringify([config.method,config.url,csrfToken,config.data??null]);const commandKey=pendingCommands.get(signature)??key();pendingCommands.set(signature,commandKey);commandSignatures.set(config,signature);config.headers.set("Idempotency-Key",commandKey);}
  }
  return config;
});

http.interceptors.response.use(response => {const signature=commandSignatures.get(response.config);if(signature)pendingCommands.delete(signature);return response;}, error => {
  const signature=error.config&&commandSignatures.get(error.config);if(signature&&error.response&&error.response.status<500)pendingCommands.delete(signature);
  if (error.response?.status === 401) {csrfToken = undefined;if(typeof window!=="undefined"&&!String(error.config?.url).includes("/auth/login"))window.dispatchEvent(new Event("prototype-session-expired"));}
  return Promise.reject(error);
});

export function apiError(error: unknown) {
  if (axios.isAxiosError(error)) {
     if (error.response?.status === 401) return "Tên đăng nhập hoặc mật khẩu không đúng, hoặc phiên đã hết hạn.";
     const body = error.response?.data;
     return body?.detail ?? (body?.errors ? Object.values(body.errors).flat().join(" ") : body?.title) ?? error.message;
   }
  return error instanceof Error ? error.message : "Không thể kết nối API PIM.";
}

http.interceptors.response.use(
  (r) => r,
  (e) => {
    const url = String(e.config?.url ?? "");
    if (e.response?.status === 401 && typeof window !== "undefined" && !url.includes("/auth/") && window.location.pathname !== "/login") {
      const ret = window.location.pathname + window.location.search;
      window.location.assign(`/login?expired=1&returnUrl=${encodeURIComponent(ret)}`);
    }
    return Promise.reject(e);
  }
);
