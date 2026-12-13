"use client";
import { LazyMotion, domAnimation, MotionConfig } from "motion/react";

import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { Provider as ReduxProvider } from "react-redux";
import { useState, type ReactNode } from "react";
import { store } from "@/store/store";
import { PimAuthGuard } from "@/features/pim/pim-auth-guard";

export function Providers({ children }: { children: ReactNode }) {
  const [queryClient] = useState(() => new QueryClient());
  return <ReduxProvider store={store}><QueryClientProvider client={queryClient}><PimAuthGuard><MotionConfig reducedMotion="user"><LazyMotion features={domAnimation}>{children}</LazyMotion></MotionConfig></PimAuthGuard></QueryClientProvider></ReduxProvider>;
}
