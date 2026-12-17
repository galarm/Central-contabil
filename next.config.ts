import type { NextConfig } from "next";

const maxMb = Number(process.env.MAX_UPLOAD_MB || 25);

const nextConfig: NextConfig = {
  // Não revela a tecnologia usada no cabeçalho das respostas.
  poweredByHeader: false,
  // Esconde o selo de desenvolvimento do Next.js no canto da tela.
  devIndicators: false,
  // "pg" e o leitor de tipos de arquivo rodam só no servidor.
  serverExternalPackages: ["pg"],
  experimental: {
    serverActions: {
      // Limite do envio de arquivos (tamanho máximo + folga para o formulário).
      bodySizeLimit: `${maxMb + 1}mb`,
    },
  },
  async headers() {
    return [
      {
        source: "/:path*",
        headers: [
          { key: "X-Content-Type-Options", value: "nosniff" },
          { key: "X-Frame-Options", value: "DENY" },
          { key: "Referrer-Policy", value: "same-origin" },
        ],
      },
    ];
  },
};

export default nextConfig;
