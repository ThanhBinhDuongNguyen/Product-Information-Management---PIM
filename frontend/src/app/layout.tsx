import AccessShell from "../access/AccessShell";
import type { Metadata } from "next";
import "./globals.css";
import { Providers } from "./providers";

// The shared authenticated shell waits for the current user before mounting route content.
export const instant = false;

export const metadata: Metadata = {
  icons: { icon: "/favicon.svg" },
  title: "NexusOMS PIM",
  description: "PIM prototype",
};

export default function RootLayout({ children }: LayoutProps<"/">) {
  return (
    <html lang="vi" className="h-full antialiased">
      <body className="min-h-full flex flex-col"><AccessShell><Providers>{children}</Providers></AccessShell></body>
    </html>
  );
}
