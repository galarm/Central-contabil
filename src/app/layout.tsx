import type { Metadata } from "next";
import "./globals.css";

export const metadata: Metadata = {
  title: { default: "Central Contábil", template: "%s · Central Contábil" },
  robots: { index: false, follow: false },
};

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="pt-BR">
      <body>{children}</body>
    </html>
  );
}
