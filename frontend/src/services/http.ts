import axios, { type InternalAxiosRequestConfig } from "axios";

export const pimMode = process.env.NEXT_PUBLIC_PIM_MODE === "demo" ? "demo" : "api";
const apiBase = process.env.NEXT_PUBLIC_PIM_API_BASE ?? "/api/pim";
const demoBase = process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:3001";

export const http = axios.create({ baseURL: pimMode === "api" ? apiBase : demoBase, withCredentials: pimMode === "api", headers: { "Content-Type": "application/json" } });
let csrfToken: string | undefined;
let login: Promise<void> | undefined;
const key = () => globalThis.crypto?.randomUUID?.() ?? `${Date.now()}-${Math.random()}`;

export async function loginAs(username: string) {
  const response = await http.post("/auth/login", { username, password: process.env.NEXT_PUBLIC_PIM_DEMO_PASSWORD ?? "PimDemo!2026" }, { headers: { "X-Pim-Login": "1" } });
  csrfToken = response.data.csrfToken; login = Promise.resolve();
}

async function authenticate() {
  if (pimMode !== "api" || csrfToken) return;
  login ??= http.post("/auth/login", { username: process.env.NEXT_PUBLIC_PIM_DEMO_USER ?? "editor", password: process.env.NEXT_PUBLIC_PIM_DEMO_PASSWORD ?? "PimDemo!2026" }, { headers: { "X-Pim-Login": "1" } }).then(response => { csrfToken = response.data.csrfToken; }).catch(error => { login = undefined; throw error; });
  await login;
}

http.interceptors.request.use(async (config: InternalAxiosRequestConfig) => {
  if (pimMode !== "api" || config.headers["X-Pim-Login"]) return config;
  await authenticate();
  if (!config.method || ["get", "head", "options"].includes(config.method.toLowerCase())) return config;
  config.headers.set("X-CSRF-Token", csrfToken);
  config.headers.set("Idempotency-Key", key());
  return config;
});

export function apiError(error: unknown) {
  if (axios.isAxiosError(error)) {
     const body = error.response?.data;
     return body?.detail ?? (body?.errors ? Object.values(body.errors).flat().join(" ") : body?.title) ?? error.message;
   }
  return error instanceof Error ? error.message : "Không thể kết nối API PIM.";
}
