import Link from "next/link";
import { EtiquetaObrigacao } from "@/componentes/Etiquetas";
import { BotaoEnviar, Formulario } from "@/componentes/Formulario";
import { competenciaAnterior, competenciaAtual, formatarCompetencia, formatarData, formatarDataHora, hojeISO } from "@/lib/datas";
import { opcoesEmpresas } from "@/modulos/empresas/servico";
import { listarObrigacoes, TIPOS_OBRIGACAO, type FiltrosObrigacao } from "@/modulos/obrigacoes/servico";
import { situacaoObrigacao } from "@/modulos/obrigacoes/vencimento";
import { listarUsuariosAtivos } from "@/modulos/usuarios/servico";
import { exigirUsuario } from "@/modulos/usuarios/sessao";
import { concluirAcao, gerarAcao, reabrirAcao } from "./acoes";

export const metadata = { title: "Obrigações" };

type Filtros = { competencia?: string; empresa?: string; situacao?: string; responsavel?: string };

export default async function Obrigacoes({ searchParams }: { searchParams: Promise<Filtros> }) {
  const u = await exigirUsuario();
  const f = await searchParams;
  const admin = u.perfil === "admin";
  const situacao = (["pendentes", "atrasadas", "semana", "concluidas", "todas"].includes(f.situacao ?? "") ? f.situacao : "pendentes") as FiltrosObrigacao["situacao"];
  const [lista, empresas, funcionarios] = await Promise.all([
    listarObrigacoes(u, { competencia: f.competencia, empresaId: f.empresa, situacao, responsavelId: f.responsavel }),
    opcoesEmpresas(u),
    admin ? listarUsuariosAtivos(u) : Promise.resolve([]),
  ]);
  const hoje = hojeISO();

  return (
    <>
      <div className="cabecalho">
        <div>
          <h1>Obrigações</h1>
          <p>Atrasadas em vermelho; as que vencem em até 7 dias em amarelo.</p>
        </div>
        {admin && <Link className="botao secundario" href="/obrigacoes/catalogo">Catálogo</Link>}
      </div>

      {admin && (
        <div className="cartao">
          <h3>Gerar obrigações do mês</h3>
          <Formulario acao={gerarAcao}>
            <div className="filtros" style={{ marginBottom: 0 }}>
              <label>
                Competência
                <input type="month" name="competencia" required defaultValue={competenciaAnterior(competenciaAtual())} />
              </label>
              <BotaoEnviar>Gerar</BotaoEnviar>
              <span className="suave">Usa o regime de cada empresa vigente na competência. Pode repetir sem duplicar.</span>
            </div>
          </Formulario>
        </div>
      )}

      <div className="cartao">
        <form className="filtros">
          <label>
            Situação
            <select name="situacao" defaultValue={situacao}>
              <option value="pendentes">Pendentes</option>
              <option value="atrasadas">Atrasadas</option>
              <option value="semana">Vencem em 7 dias</option>
              <option value="concluidas">Concluídas</option>
              <option value="todas">Todas</option>
            </select>
          </label>
          <label>Competência<input type="month" name="competencia" defaultValue={f.competencia} /></label>
          <label>
            Empresa
            <select name="empresa" defaultValue={f.empresa ?? ""}>
              <option value="">Todas</option>
              {empresas.map((e) => <option key={e.id} value={e.id}>{e.razaoSocial}</option>)}
            </select>
          </label>
          {admin && (
            <label>
              Responsável
              <select name="responsavel" defaultValue={f.responsavel ?? ""}>
                <option value="">Todos</option>
                {funcionarios.map((x) => <option key={x.id} value={x.id}>{x.nome}</option>)}
              </select>
            </label>
          )}
          <button type="submit">Filtrar</button>
          <Link href="/obrigacoes" className="botao secundario">Limpar</Link>
        </form>
        <p className="suave">{lista.length} obrigação(ões)</p>
        <table className="tabela">
          <thead><tr><th>Vencimento</th><th>Obrigação</th><th>Empresa</th><th>Comp.</th><th>Responsável</th><th>Situação</th><th></th></tr></thead>
          <tbody>
            {lista.map((o) => {
              const s = situacaoObrigacao(o, hoje);
              return (
                <tr key={o.id} className={s === "atrasada" ? "atrasada" : s === "vence_em_breve" ? "breve" : undefined}>
                  <td>{formatarData(o.vencimento)}</td>
                  <td>{o.nome} <div className="suave">{TIPOS_OBRIGACAO[o.tipo]}</div></td>
                  <td><Link href={`/empresas/${o.empresaId}`}>{o.empresaNome}</Link></td>
                  <td>{formatarCompetencia(o.competencia)}</td>
                  <td>{o.responsavel ?? <span className="etiqueta alerta">Ninguém</span>}</td>
                  <td>
                    <EtiquetaObrigacao situacao={s} />
                    {o.status === "concluida" && <div className="suave">{o.concluidaPor} · {formatarDataHora(o.concluidaEm)}</div>}
                  </td>
                  <td style={{ textAlign: "right" }}>
                    {o.status === "pendente" ? (
                      <Formulario acao={concluirAcao} className="inline">
                        <input type="hidden" name="id" value={o.id} />
                        <BotaoEnviar className="pequeno">Concluir</BotaoEnviar>
                      </Formulario>
                    ) : (
                      <Formulario acao={reabrirAcao} className="inline" confirmar="Reabrir esta obrigação?">
                        <input type="hidden" name="id" value={o.id} />
                        <BotaoEnviar className="pequeno">Reabrir</BotaoEnviar>
                      </Formulario>
                    )}
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
        {lista.length === 0 && <p className="vazio">Nenhuma obrigação com esses filtros.</p>}
      </div>
    </>
  );
}
