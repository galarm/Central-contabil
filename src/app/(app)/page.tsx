import Link from "next/link";
import { EtiquetaStatus, EtiquetaVerificacao } from "@/componentes/Etiquetas";
import { LinhaDoTempo } from "@/componentes/LinhaDoTempo";
import { formatarCompetencia, formatarData, formatarDataHora } from "@/lib/datas";
import { dadosDashboard } from "@/modulos/dashboard/servico";
import { exigirUsuario } from "@/modulos/usuarios/sessao";

export const metadata = { title: "Painel" };

export default async function Painel({ searchParams }: { searchParams: Promise<{ aviso?: string }> }) {
  const u = await exigirUsuario();
  const { aviso } = await searchParams;
  const d = await dadosDashboard(u);
  const problemas = (d.porStatus.com_problema ?? 0) + (d.porStatus.pendente_resolucao ?? 0);

  return (
    <>
      <div className="cabecalho">
        <div>
          <h1>Olá, {u.nome.split(" ")[0]}</h1>
          <p>{u.perfil === "admin" ? "Visão de todo o escritório." : "Visão das empresas da sua carteira."}</p>
        </div>
        <div className="acoes">
          <Link className="botao" href="/documentos/enviar">Enviar documento</Link>
        </div>
      </div>
      {aviso === "somente-admin" && <p className="msg alerta">Aquela tela é só para administradores.</p>}

      <div className="grade grade-4" style={{ marginBottom: 16 }}>
        <Link className={`numero ${d.atrasadas.length ? "perigo" : ""}`} href="/obrigacoes?situacao=atrasadas">
          <strong>{d.atrasadas.length}</strong>
          <span>obrigações atrasadas</span>
        </Link>
        <Link className={`numero ${d.semana.length ? "alerta" : ""}`} href="/obrigacoes?situacao=semana">
          <strong>{d.semana.length}</strong>
          <span>vencem nos próximos 7 dias</span>
        </Link>
        <Link className={`numero ${d.porStatus.aguardando_identificacao ? "alerta" : ""}`} href="/triagem">
          <strong>{d.porStatus.aguardando_identificacao ?? 0}</strong>
          <span>documentos aguardando triagem</span>
        </Link>
        <Link className={`numero ${problemas ? "perigo" : ""}`} href="/documentos?status=com_problema">
          <strong>{problemas}</strong>
          <span>documentos com problema / pendentes</span>
        </Link>
      </div>

      {u.perfil === "admin" && d.semResponsavel > 0 && (
        <p className="msg alerta">
          {d.semResponsavel} empresa(s) ativa(s) sem responsável na carteira. <Link href="/carteira?responsavel=sem">Atribuir agora</Link>
        </p>
      )}

      <div className="grade grade-2">
        <section className="cartao">
          <h2>Obrigações atrasadas</h2>
          <TabelaObrigacoes linhas={d.atrasadas} vazio="Nenhuma obrigação atrasada. 👍" />
        </section>
        <section className="cartao">
          <h2>Vencem nesta semana</h2>
          <TabelaObrigacoes linhas={d.semana} vazio="Nada vencendo nos próximos 7 dias." />
        </section>

        <section className="cartao">
          <h2>Documentos recentes</h2>
          {d.recentes.length === 0 ? (
            <p className="vazio">Nenhum documento ainda.</p>
          ) : (
            <table className="tabela">
              <tbody>
                {d.recentes.map((x) => (
                  <tr key={x.id}>
                    <td>
                      <Link href={`/documentos/${x.id}`}>{x.nomeOriginal}</Link>
                      <div className="suave">{x.empresaNome ?? "Sem empresa"} · {formatarDataHora(x.criadoEm)}</div>
                    </td>
                    <td style={{ textAlign: "right" }}>
                      <EtiquetaStatus status={x.status} />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </section>

        <section className="cartao">
          <h2>Triagem e problemas</h2>
          {d.triagem.length === 0 && d.problemas.length === 0 ? (
            <p className="vazio">Nada aguardando triagem nem com problema.</p>
          ) : (
            <table className="tabela">
              <tbody>
                {d.triagem.map((x) => (
                  <tr key={x.id}>
                    <td><Link href={`/documentos/${x.id}`}>{x.nomeOriginal}</Link></td>
                    <td style={{ textAlign: "right" }}><EtiquetaStatus status={x.status} /></td>
                  </tr>
                ))}
                {d.problemas.map((x) => (
                  <tr key={x.id}>
                    <td><Link href={`/documentos/${x.id}`}>{x.nomeOriginal}</Link></td>
                    <td style={{ textAlign: "right" }}>
                      <EtiquetaVerificacao v={x.verificacao} /> <EtiquetaStatus status={x.status} />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </section>

        <section className="cartao">
          <h2>Empresas com pendências</h2>
          {d.comPendencia.length === 0 ? (
            <p className="vazio">Nenhuma empresa com pendência.</p>
          ) : (
            <table className="tabela">
              <thead>
                <tr><th>Empresa</th><th>Atrasadas</th><th>Semana</th><th>Docs</th></tr>
              </thead>
              <tbody>
                {d.comPendencia.map((e) => (
                  <tr key={e.id}>
                    <td><Link href={`/empresas/${e.id}`}>{e.razaoSocial}</Link></td>
                    <td>{e.atrasadas ? <span className="etiqueta perigo">{e.atrasadas}</span> : 0}</td>
                    <td>{e.semana ? <span className="etiqueta alerta">{e.semana}</span> : 0}</td>
                    <td>{e.documentos}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </section>

        <section className="cartao">
          <h2>Resumo por responsável</h2>
          {d.porResponsavel.length === 0 ? (
            <p className="vazio">Nenhuma obrigação gerada ainda.</p>
          ) : (
            <table className="tabela">
              <thead>
                <tr><th>Responsável</th><th>Pendentes</th><th>Atrasadas</th><th>Semana</th></tr>
              </thead>
              <tbody>
                {d.porResponsavel.map((r) => (
                  <tr key={r.responsavelId ?? "sem"}>
                    <td>{r.responsavel}</td>
                    <td>{r.pendentes}</td>
                    <td>{r.atrasadas ? <span className="etiqueta perigo">{r.atrasadas}</span> : 0}</td>
                    <td>{r.semana ? <span className="etiqueta alerta">{r.semana}</span> : 0}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </section>
      </div>

      <section className="cartao" style={{ marginTop: 16 }}>
        <h2>Atividades recentes</h2>
        <LinhaDoTempo itens={d.atividades} />
      </section>
    </>
  );
}

function TabelaObrigacoes({
  linhas,
  vazio,
}: {
  linhas: { id: string; nome: string; empresaNome: string; empresaId: string; competencia: string; vencimento: string; responsavel: string | null }[];
  vazio: string;
}) {
  if (linhas.length === 0) return <p className="vazio">{vazio}</p>;
  return (
    <table className="tabela">
      <thead>
        <tr><th>Vence</th><th>Obrigação</th><th>Empresa</th><th>Resp.</th></tr>
      </thead>
      <tbody>
        {linhas.map((o) => (
          <tr key={o.id}>
            <td>{formatarData(o.vencimento)}</td>
            <td>{o.nome} <span className="suave">{formatarCompetencia(o.competencia)}</span></td>
            <td><Link href={`/empresas/${o.empresaId}`}>{o.empresaNome}</Link></td>
            <td>{o.responsavel ?? "—"}</td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}
