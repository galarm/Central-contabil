import Link from "next/link";
import { notFound } from "next/navigation";
import { EtiquetaObrigacao, EtiquetaStatus } from "@/componentes/Etiquetas";
import { BotaoEnviar, Formulario } from "@/componentes/Formulario";
import { LinhaDoTempo } from "@/componentes/LinhaDoTempo";
import { formatarCompetencia, formatarData, formatarDataHora, hojeISO } from "@/lib/datas";
import { formatarCnpj } from "@/modulos/empresas/cnpj";
import { REGIMES } from "@/modulos/empresas/regimes";
import { AREAS, linhaDoTempoEmpresa, obterEmpresa, SITUACOES } from "@/modulos/empresas/servico";
import { listarDocumentos, TIPOS_DOCUMENTO } from "@/modulos/documentos/servico";
import { listarObrigacoes } from "@/modulos/obrigacoes/servico";
import { situacaoObrigacao } from "@/modulos/obrigacoes/vencimento";
import { listarUsuariosAtivos } from "@/modulos/usuarios/servico";
import { exigirUsuario } from "@/modulos/usuarios/sessao";
import { adicionarContatoAcao, alternarContatoAcao, atribuirAcao, mudarRegimeAcao, removerAcessoAcao } from "../acoes";

export default async function Empresa({ params, searchParams }: { params: Promise<{ id: string }>; searchParams: Promise<{ criada?: string }> }) {
  const u = await exigirUsuario();
  const { id } = await params;
  const { criada } = await searchParams;
  const e = await obterEmpresa(u, id);
  if (!e) notFound(); // não existe OU o usuário não tem acesso (não revelamos qual)
  const admin = u.perfil === "admin";
  const hoje = hojeISO();
  const [tempo, docs, obrig, funcionarios] = await Promise.all([
    linhaDoTempoEmpresa(u, id),
    listarDocumentos(u, { empresaId: id }, 15),
    listarObrigacoes(u, { empresaId: id, situacao: "pendentes" }, 50),
    admin ? listarUsuariosAtivos(u) : Promise.resolve([]),
  ]);

  return (
    <>
      <div className="cabecalho">
        <div>
          <h1>{e.razaoSocial}</h1>
          <p>
            {formatarCnpj(e.cnpj)} · {e.regimeAtual ? REGIMES[e.regimeAtual] : "Sem regime vigente"} ·{" "}
            <span className={`etiqueta ${e.situacao === "ativa" ? "ok" : "alerta"}`}>{SITUACOES[e.situacao]}</span>
          </p>
        </div>
        <div className="acoes">
          <Link className="botao" href={`/documentos/enviar?empresa=${e.id}`}>Enviar documento</Link>
          {admin && <Link className="botao secundario" href={`/empresas/${e.id}/editar`}>Editar dados</Link>}
        </div>
      </div>
      {criada && <p className="msg ok">Empresa cadastrada. Agora atribua os responsáveis e os contatos autorizados.</p>}

      <div className="grade grade-2">
        <section className="cartao">
          <h2>Dados cadastrais</h2>
          <dl className="dados">
            <dt>Nome fantasia</dt><dd>{e.nomeFantasia ?? "—"}</dd>
            <dt>Código no Domínio</dt><dd>{e.codigoDominio ?? "—"}</dd>
            <dt>Cadastrada em</dt><dd>{formatarDataHora(e.criadoEm)}</dd>
            <dt>Observações</dt><dd style={{ whiteSpace: "pre-wrap" }}>{e.observacoes ?? "—"}</dd>
          </dl>
        </section>

        <section className="cartao">
          <h2>Histórico de regime</h2>
          <table className="tabela">
            <thead><tr><th>Regime</th><th>Início</th><th>Fim</th></tr></thead>
            <tbody>
              {e.regimes.map((r) => (
                <tr key={r.id}>
                  <td>{REGIMES[r.regime]} {r.inicio <= hoje && (!r.fim || r.fim >= hoje) && <span className="etiqueta ok">vigente</span>}</td>
                  <td>{formatarData(r.inicio)}</td>
                  <td>{r.fim ? formatarData(r.fim) : "em vigor"}</td>
                </tr>
              ))}
            </tbody>
          </table>
          {admin && (
            <details style={{ marginTop: 10 }}>
              <summary>Mudar regime</summary>
              <Formulario acao={mudarRegimeAcao}>
                <input type="hidden" name="empresaId" value={e.id} />
                <div className="campos">
                  <label>
                    Novo regime
                    <select name="regime">{Object.entries(REGIMES).map(([k, r]) => <option key={k} value={k}>{r}</option>)}</select>
                  </label>
                  <label>
                    A partir de
                    <input type="date" name="inicio" required />
                  </label>
                </div>
                <div className="acoes"><BotaoEnviar>Registrar mudança</BotaoEnviar></div>
              </Formulario>
            </details>
          )}
        </section>

        <section className="cartao">
          <h2>Responsáveis internos e acessos</h2>
          {e.acessos.length === 0 ? (
            <p className="vazio">Nenhum funcionário atribuído.</p>
          ) : (
            <table className="tabela">
              <tbody>
                {e.acessos.map((a) => (
                  <tr key={a.id}>
                    <td>{a.nome}</td>
                    <td>{a.tipo === "carteira" ? <span className="etiqueta info">Carteira</span> : <span className="etiqueta">Acesso liberado</span>}</td>
                    <td>{AREAS[a.area]}</td>
                    {admin && (
                      <td style={{ textAlign: "right" }}>
                        <Formulario acao={removerAcessoAcao} className="inline" confirmar={`Remover ${a.nome} desta empresa?`}>
                          <input type="hidden" name="acessoId" value={a.id} />
                          <BotaoEnviar className="pequeno perigo">Remover</BotaoEnviar>
                        </Formulario>
                      </td>
                    )}
                  </tr>
                ))}
              </tbody>
            </table>
          )}
          {admin && (
            <details style={{ marginTop: 10 }}>
              <summary>Atribuir funcionário</summary>
              <Formulario acao={atribuirAcao}>
                <input type="hidden" name="empresaIds" value={e.id} />
                <div className="campos">
                  <label>
                    Funcionário
                    <select name="usuarioId" required>{funcionarios.map((f) => <option key={f.id} value={f.id}>{f.nome}</option>)}</select>
                  </label>
                  <label>
                    Tipo
                    <select name="tipo">
                      <option value="carteira">Carteira (responsável)</option>
                      <option value="liberado">Só acesso liberado</option>
                    </select>
                  </label>
                  <label>
                    Área
                    <select name="area">{Object.entries(AREAS).map(([k, r]) => <option key={k} value={k}>{r}</option>)}</select>
                  </label>
                </div>
                <div className="acoes"><BotaoEnviar>Atribuir</BotaoEnviar></div>
              </Formulario>
            </details>
          )}
        </section>

        <section className="cartao">
          <h2>Contatos autorizados</h2>
          {e.contatos.length === 0 ? (
            <p className="vazio">Nenhum contato cadastrado.</p>
          ) : (
            <table className="tabela">
              <tbody>
                {e.contatos.map((c) => (
                  <tr key={c.id} style={{ opacity: c.ativo ? 1 : 0.55 }}>
                    <td>
                      <strong>{c.nome}</strong> {!c.ativo && <span className="etiqueta">inativo</span>}
                      <div className="suave">{[c.telefone, c.email].filter(Boolean).join(" · ") || "sem telefone/e-mail"}</div>
                      {c.podeEnviar && <div className="suave">Pode enviar: {c.podeEnviar}</div>}
                    </td>
                    <td style={{ textAlign: "right" }}>
                      <Formulario acao={alternarContatoAcao} className="inline">
                        <input type="hidden" name="contatoId" value={c.id} />
                        <BotaoEnviar className="pequeno">{c.ativo ? "Desativar" : "Reativar"}</BotaoEnviar>
                      </Formulario>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
          <details style={{ marginTop: 10 }}>
            <summary>Adicionar contato</summary>
            <Formulario acao={adicionarContatoAcao} limparAoSalvar>
              <input type="hidden" name="empresaId" value={e.id} />
              <div className="campos">
                <label>Nome *<input name="nome" required /></label>
                <label>Telefone<input name="telefone" /></label>
                <label>E-mail<input name="email" type="email" /></label>
                <label>O que pode enviar<input name="podeEnviar" placeholder="ex.: notas e extratos" /></label>
              </div>
              <div className="acoes"><BotaoEnviar>Adicionar</BotaoEnviar></div>
            </Formulario>
          </details>
        </section>

        <section className="cartao">
          <h2>Obrigações pendentes</h2>
          {obrig.length === 0 ? (
            <p className="vazio">Nenhuma obrigação pendente.</p>
          ) : (
            <table className="tabela">
              <tbody>
                {obrig.map((o) => (
                  <tr key={o.id}>
                    <td>{o.nome} <span className="suave">{formatarCompetencia(o.competencia)}</span></td>
                    <td>{formatarData(o.vencimento)}</td>
                    <td><EtiquetaObrigacao situacao={situacaoObrigacao(o, hoje)} /></td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
          <p><Link href={`/obrigacoes?empresa=${e.id}&situacao=todas`}>Ver todas</Link></p>
        </section>

        <section className="cartao">
          <h2>Documentos recentes</h2>
          {docs.length === 0 ? (
            <p className="vazio">Nenhum documento.</p>
          ) : (
            <table className="tabela">
              <tbody>
                {docs.map((d) => (
                  <tr key={d.id}>
                    <td>
                      <Link href={`/documentos/${d.id}`}>{d.nomeOriginal}</Link>
                      <div className="suave">{TIPOS_DOCUMENTO[d.tipo as keyof typeof TIPOS_DOCUMENTO] ?? d.tipo} · {formatarCompetencia(d.competencia)}</div>
                    </td>
                    <td style={{ textAlign: "right" }}><EtiquetaStatus status={d.status} /></td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
          <p><Link href={`/documentos?empresa=${e.id}`}>Ver todos</Link></p>
        </section>
      </div>

      <section className="cartao" style={{ marginTop: 16 }}>
        <h2>Linha do tempo</h2>
        <LinhaDoTempo itens={tempo} />
      </section>
    </>
  );
}
