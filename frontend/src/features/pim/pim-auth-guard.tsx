"use client";

import { useEffect, useState, type ReactNode } from "react";
import { usePathname, useRouter } from "next/navigation";
import { catalog } from "@/services/catalog.service";
import { pimMode } from "@/services/http";
import axios from "axios";

export function PimAuthGuard({ children }: { children: ReactNode }) {
  const pathname = usePathname();
  const router = useRouter();
  const isLoginPage = pathname === "/login";
  const isApiMode = pimMode === "api";
  const [ready, setReady] = useState(!isApiMode || isLoginPage);
  const [error, setError] = useState("");

  useEffect(() => {
    if (!isApiMode || isLoginPage) return;
    let active = true;
    void catalog
      .me()
      .then(() => {
        if (!active) return;
        setError("");
        setReady(true);
      })
      .catch((err) => {
        if (!active) return;
        if (axios.isAxiosError(err) && err.response?.status === 401) {
          const ret = window.location.pathname + window.location.search;
          router.replace("/login" + (ret && ret !== "/" ? `?returnUrl=${encodeURIComponent(ret)}` : ""));
          return;
        }
        setError("Chưa kết nối được PIM API tại cổng 5112.");
      });
    return () => {
      active = false;
    };
  }, [isApiMode, isLoginPage, router]);

  if (isApiMode && !isLoginPage && !ready) {
    return (
      <main className="min-h-screen grid place-items-center bg-[var(--canvas)] p-6">
        {error ? (
          <section className="w-full max-w-md rounded-xl border border-slate-200 bg-white p-6 space-y-4 shadow-sm">
            <h1 className="text-lg font-semibold text-slate-900">NexusOMS · PIM</h1>
            <p role="alert" className="text-sm text-rose-700">{error}</p>
            <div className="flex gap-3">
              <button type="button" onClick={() => window.location.reload()} className="rounded-lg bg-[var(--brand)] px-4 py-2 text-sm font-medium text-white hover:bg-[var(--brand-hover)]">Thử lại</button>
              <button type="button" onClick={() => router.replace("/login")} className="rounded-lg border border-slate-200 bg-white px-4 py-2 text-sm font-medium text-slate-700 hover:bg-slate-50">Trang đăng nhập</button>
            </div>
          </section>
        ) : (
          <p role="status" className="text-sm text-slate-600">Đang kiểm tra phiên đăng nhập…</p>
        )}
      </main>
    );
  }

  return <>{children}</>;
}
