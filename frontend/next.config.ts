import type { NextConfig } from "next";

const nextConfig: NextConfig = {
  devIndicators: false,
  /* config options here */
  cacheComponents: true,
  partialPrefetching: true,
  turbopack: {
    rules: {
      "*.css": {
        loaders: ["@tailwindcss/turbopack"],
        as: "*.css",
      },
    },
  },
  async rewrites() {
    if (process.env.NEXT_PUBLIC_PIM_MODE === "demo") return [];
    const backend = process.env.PIM_BACKEND_URL ?? "http://localhost:5112";
    return [{ source: "/api/pim/:path*", destination: `${backend}/api/pim/:path*` }];
  },
};

export default nextConfig;
