"use server";
import { redirect } from "next/navigation";
import { executarAcao, texto, type EstadoAcao } from "@/lib/acao";
import { formatarCompetencia } from "@/lib/datas";
import * as O from "@/modulos/obrigacoes/servico";
import { exigirUsuario } from "@/modulos/usuarios/sessao";

export async function gerarAcao(_: EstadoAcao, fd: FormData): Promise<EstadoAcao> {
  const u = await exigirUsuario();
  const competencia = texto(fd, "competencia");
  return executarAcao(async () => {
    const r = await O.gerarObrigacoes(u, competencia);
    let msg = `${formatarCompetencia(competencia)}: ${r.criadas} obrigação(ões) criada(s); ${r.existentes} já existia(m).`;
    if (r.semRegime.length) msg += ` Sem regime vigente na competência (nada gerado): ${r.semRegime.join(", ")}.`;
    return msg;
  });
}

export async function concluirAcao(_: EstadoAcao, fd: FormData): Promise<EstadoAcao> {
  const u = await exigirUsuario();
  return executarAcao(() => O.concluirObrigacao(u, texto(fd, "id")).then(() => "Concluída."));
}

export async function reabrirAcao(_: EstadoAcao, fd: FormData): Promise<EstadoAcao> {
  const u = await exigirUsuario();
  return executarAcao(() => O.reabrirObrigacao(u, texto(fd, "id")).then(() => "Reaberta."));
}

export async function responsavelAcao(_: EstadoAcao, fd: FormData): Promise<EstadoAcao> {
  const u = await exigirUsuario();
  return executarAcao(() => O.mudarResponsavelObrigacao(u, texto(fd, "id"), texto(fd, "responsavelId") || null).then(() => "Responsável alterado."));
}

export async function salvarRegraAcao(_: EstadoAcao, fd: FormData): Promise<EstadoAcao> {
  const u = await exigirUsuario();
  const id = texto(fd, "id") || null;
  const r = await executarAcao(() =>
    O.salvarRegra(u, id, {
      nome: texto(fd, "nome"),
      tipo: texto(fd, "tipo") as "fiscal",
      regimes: fd.getAll("regimes").map(String) as ["mei"],
      diaVencimento: texto(fd, "diaVencimento"),
      mesesAposCompetencia: texto(fd, "mesesAposCompetencia"),
      ajusteDiaUtil: texto(fd, "ajusteDiaUtil") as "postergar",
      vigenciaInicio: texto(fd, "vigenciaInicio"),
      vigenciaFim: texto(fd, "vigenciaFim"),
      ativa: fd.get("ativa") === "on",
      descricao: texto(fd, "descricao"),
    }).then(() => undefined),
  );
  if (r?.erro) return r;
  redirect("/obrigacoes/catalogo?salvo=1");
}
