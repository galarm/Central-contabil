"use server";
import { executarAcao, texto, type EstadoAcao } from "@/lib/acao";
import * as D from "@/modulos/documentos/servico";
import { exigirUsuario } from "@/modulos/usuarios/sessao";

export async function enviarDocumentoAcao(_: EstadoAcao, fd: FormData): Promise<EstadoAcao> {
  const u = await exigirUsuario();
  const arquivo = fd.get("arquivo");
  if (!(arquivo instanceof File) || arquivo.size === 0) return { erro: "Escolha um arquivo." };
  return executarAcao(async () => {
    const r = await D.enviarDocumento(
      u,
      { nome: arquivo.name, conteudo: Buffer.from(await arquivo.arrayBuffer()) },
      {
        empresaId: texto(fd, "empresaId"),
        tipo: texto(fd, "tipo") as "outro",
        competencia: texto(fd, "competencia"),
        canalOrigem: texto(fd, "canalOrigem") as "outro",
        enviadoPor: texto(fd, "enviadoPor"),
        observacao: texto(fd, "observacao"),
      },
    );
    const aviso = r.duplicado ? ` ⚠ ${r.duplicado.descricao}` : "";
    if (r.verificacao === "limpo")
      return { ok: `“${arquivo.name}” recebido e liberado pela verificação.${aviso}`, dados: r };
    return {
      erro: `“${arquivo.name}” NÃO foi liberado (${D.VERIFICACOES[r.verificacao]}): ${r.mensagem} O arquivo ficou em quarentena.${aviso}`,
      dados: r,
    };
  });
}

export async function mudarStatusAcao(_: EstadoAcao, fd: FormData): Promise<EstadoAcao> {
  const u = await exigirUsuario();
  return executarAcao(() => D.mudarStatusDocumento(u, texto(fd, "id"), texto(fd, "status"), texto(fd, "comentario")).then(() => "Status atualizado."));
}

export async function triarAcao(_: EstadoAcao, fd: FormData): Promise<EstadoAcao> {
  const u = await exigirUsuario();
  return executarAcao(() =>
    D.triarDocumento(u, texto(fd, "id"), { empresaId: texto(fd, "empresaId"), tipo: texto(fd, "tipo"), competencia: texto(fd, "competencia") }).then(
      () => "Documento vinculado à empresa.",
    ),
  );
}

export async function atualizarDocumentoAcao(_: EstadoAcao, fd: FormData): Promise<EstadoAcao> {
  const u = await exigirUsuario();
  return executarAcao(() =>
    D.atualizarDadosDocumento(u, texto(fd, "id"), { tipo: texto(fd, "tipo"), competencia: texto(fd, "competencia"), observacao: texto(fd, "observacao") }).then(
      () => "Dados atualizados.",
    ),
  );
}

export async function verificarNovamenteAcao(_: EstadoAcao, fd: FormData): Promise<EstadoAcao> {
  const u = await exigirUsuario();
  return executarAcao(() => D.verificarNovamente(u, texto(fd, "id")).then(() => "Verificação executada. Confira o resultado abaixo."));
}
