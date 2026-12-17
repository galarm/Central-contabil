/** Download: só para quem tem acesso à empresa, e só de arquivo liberado. */
import { mensagemDeErro } from "@/lib/erros";
import { arquivoParaDownload } from "@/modulos/documentos/servico";
import { usuarioAtual } from "@/modulos/usuarios/sessao";

export const dynamic = "force-dynamic";

export async function GET(_req: Request, { params }: { params: Promise<{ id: string }> }) {
  const u = await usuarioAtual();
  if (!u) return new Response("Faça login.", { status: 401 });
  try {
    const arq = await arquivoParaDownload(u, (await params).id);
    if (!arq) return new Response("Documento não encontrado.", { status: 404 });
    const nomeSeguro = arq.nome.replace(/["\r\n]/g, "_");
    return new Response(new Uint8Array(arq.conteudo), {
      headers: {
        "Content-Type": arq.mime,
        "Content-Length": String(arq.conteudo.length),
        // Sempre como anexo: o navegador baixa em vez de abrir/executar.
        "Content-Disposition": `attachment; filename="${nomeSeguro.replace(/[^\x20-\x7e]/g, "_")}"; filename*=UTF-8''${encodeURIComponent(arq.nome)}`,
        "X-Content-Type-Options": "nosniff",
        "Cache-Control": "private, no-store",
      },
    });
  } catch (e) {
    return new Response(mensagemDeErro(e), { status: 403 });
  }
}
