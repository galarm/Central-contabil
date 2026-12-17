import Link from "next/link";
import { notFound } from "next/navigation";
import { EtiquetaStatus, EtiquetaVerificacao } from "@/componentes/Etiquetas";
import { BotaoEnviar, Formulario } from "@/componentes/Formulario";
import { LinhaDoTempo } from "@/componentes/LinhaDoTempo";
import { formatarCompetencia, formatarDataHora } from "@/lib/datas";
import { formatarCnpj } from "@/modulos/empresas/cnpj";
import { opcoesEmpresas } from "@/modulos/empresas/servico";
import { CANAIS, linhaDoTempoDocumento, obterDocumento, TIPOS_DOCUMENTO } from "@/modulos/documentos/servico";
import { proximosStatus, STATUS_DOCUMENTO } from "@/modulos/documentos/status";
import { exigirUsuario } from "@/modulos/usuarios/sessao";
import { atualizarDocumentoAcao, mudarStatusAcao, triarAcao, verificarNovamenteAcao } from "../acoes";

export const metadata = { title: "Documento" };

function tamanho(bytes: number) {
  return bytes < 1024 * 1024 ? `${Math.ceil(bytes / 1024)} KB` : `${(bytes / 1024 / 1024).toFixed(1)} MB`;
}

export default async function Documento({ params }: { params: Promise<{ id: string }> }) {
  const u = await exigirUsuario();
  const { id } = await params;
  const d = await obterDocumento(u, id);
  if (!d) notFound();
  const [tempo, empresas] = await Promise.all([linhaDoTempoDocumento(u, id), d.empresaId ? Promise.resolve([]) : opcoesEmpresas(u)]);
  const proximos = proximosStatus(d);
  const liberado = d.verificacao === "limpo" && d.local === "definitivo";

  return (
    <>
      <div className="cabecalho">
        <div>
          <h1>{d.nomeOriginal}</h1>
          <p>
            <EtiquetaStatus status={d.status} /> <EtiquetaVerificacao v={d.verificacao} />{" "}
            {d.empresaId ? <Link href={`/empresas/${d.empresaId}`}>{d.empresaNome}</Link> : <span className="etiqueta alerta">Sem empresa</span>}
          </p>
        </div>
        <div className="acoes">
          {liberado ? (
            <a className="botao" href={`/api/documentos/${d.id}/download`}>Baixar arquivo</a>
          ) : (
            <span className="etiqueta perigo">Download bloqueado: arquivo em quarentena</span>
          )}
        </div>
      </div>

      {d.verificacao !== "limpo" && (
        <p className="msg erro">
          <strong>Verificação de segurança:</strong> {d.verificacaoDetalhe ?? "pendente"}
        </p>
      )}
      {d.iguais.length > 0 && (
        <p className="msg alerta">
          Arquivo idêntico (mesmo conteúdo) a:{" "}
          {d.iguais.map((x, i) => (
            <span key={x.id}>{i > 0 && ", "}<Link href={`/documentos/${x.id}`}>{x.nomeOriginal}</Link> ({formatarDataHora(x.criadoEm)})</span>
          ))}
        </p>
      )}
      {d.duplicadoDe && d.iguais.length === 0 && <p className="msg alerta">Já existia um arquivo idêntico no sistema (de uma empresa que você não acessa).</p>}

      <div className="grade grade-2">
        <section className="cartao">
          <h2>Informações</h2>
          <dl className="dados">
            <dt>Tipo</dt><dd>{TIPOS_DOCUMENTO[d.tipo as keyof typeof TIPOS_DOCUMENTO] ?? d.tipo}</dd>
            <dt>Competência</dt><dd>{formatarCompetencia(d.competencia)}</dd>
            <dt>Canal de origem</dt><dd>{CANAIS[d.canalOrigem]}</dd>
            <dt>Quem enviou</dt><dd>{d.enviadoPor ?? "—"}</dd>
            <dt>Registrado por</dt><dd>{d.criadoPorNome} em {formatarDataHora(d.criadoEm)}</dd>
            <dt>Tamanho</dt><dd>{tamanho(d.tamanho)} {d.mime && <span className="suave">({d.mime})</span>}</dd>
            <dt>SHA-256</dt><dd style={{ fontFamily: "monospace", fontSize: ".78rem", wordBreak: "break-all" }}>{d.sha256}</dd>
            <dt>Armazenamento</dt><dd>{d.local === "definitivo" ? "Definitivo" : "Quarentena"}</dd>
            <dt>Observação</dt><dd style={{ whiteSpace: "pre-wrap" }}>{d.observacao ?? "—"}</dd>
          </dl>
          {u.perfil === "admin" && (d.verificacao === "indisponivel" || d.verificacao === "pendente") && (
            <Formulario acao={verificarNovamenteAcao}>
              <input type="hidden" name="id" value={d.id} />
              <div className="acoes"><BotaoEnviar>Verificar novamente com o antivírus</BotaoEnviar></div>
            </Formulario>
          )}
        </section>

        <section className="cartao">
          {!d.empresaId && d.verificacao === "limpo" ? (
            <>
              <h2>Triagem: identificar a empresa</h2>
              <Formulario acao={triarAcao}>
                <input type="hidden" name="id" value={d.id} />
                <label>
                  Empresa *
                  <select name="empresaId" required defaultValue="">
                    <option value="" disabled>Escolha…</option>
                    {empresas.map((e) => <option key={e.id} value={e.id}>{e.razaoSocial} · {formatarCnpj(e.cnpj)}</option>)}
                  </select>
                </label>
                <div className="campos">
                  <label>
                    Tipo
                    <select name="tipo" defaultValue={d.tipo}>{Object.entries(TIPOS_DOCUMENTO).map(([k, r]) => <option key={k} value={k}>{r}</option>)}</select>
                  </label>
                  <label>Competência<input type="month" name="competencia" defaultValue={d.competencia ?? ""} /></label>
                </div>
                <div className="acoes"><BotaoEnviar>Vincular à empresa</BotaoEnviar></div>
              </Formulario>
            </>
          ) : (
            <>
              <h2>Mudar status</h2>
              {proximos.length === 0 ? (
                <p className="vazio">
                  {d.verificacao !== "limpo" ? "Arquivo não liberado: o status não pode ser alterado." : "Nenhuma mudança disponível."}
                </p>
              ) : (
                <Formulario acao={mudarStatusAcao} limparAoSalvar>
                  <input type="hidden" name="id" value={d.id} />
                  <label>
                    Novo status
                    <select name="status">{proximos.map((s) => <option key={s} value={s}>{STATUS_DOCUMENTO[s]}</option>)}</select>
                  </label>
                  <label>
                    Comentário (opcional)
                    <textarea name="comentario" placeholder="ex.: falta a página 2 do extrato" />
                  </label>
                  <div className="acoes"><BotaoEnviar>Atualizar status</BotaoEnviar></div>
                </Formulario>
              )}
            </>
          )}
          <details style={{ marginTop: 14 }}>
            <summary>Corrigir tipo, competência ou observação</summary>
            <Formulario acao={atualizarDocumentoAcao}>
              <input type="hidden" name="id" value={d.id} />
              <div className="campos">
                <label>
                  Tipo
                  <select name="tipo" defaultValue={d.tipo}>{Object.entries(TIPOS_DOCUMENTO).map(([k, r]) => <option key={k} value={k}>{r}</option>)}</select>
                </label>
                <label>Competência<input type="month" name="competencia" defaultValue={d.competencia ?? ""} /></label>
              </div>
              <label>Observação<textarea name="observacao" defaultValue={d.observacao ?? ""} /></label>
              <div className="acoes"><BotaoEnviar>Salvar</BotaoEnviar></div>
            </Formulario>
          </details>
        </section>
      </div>

      <section className="cartao" style={{ marginTop: 16 }}>
        <h2>Linha do tempo do documento</h2>
        <LinhaDoTempo itens={tempo} />
      </section>
    </>
  );
}
