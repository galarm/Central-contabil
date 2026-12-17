import Link from "next/link";
import { EtiquetaStatus, EtiquetaVerificacao } from "@/componentes/Etiquetas";
import { formatarCompetencia, formatarDataHora } from "@/lib/datas";
import { opcoesEmpresas } from "@/modulos/empresas/servico";
import { CANAIS, listarDocumentos, TIPOS_DOCUMENTO } from "@/modulos/documentos/servico";
import { STATUS_DOCUMENTO } from "@/modulos/documentos/status";
import { exigirUsuario } from "@/modulos/usuarios/sessao";

export const metadata = { title: "Documentos" };

type Filtros = { empresa?: string; competencia?: string; tipo?: string; status?: string; nome?: string };

export default async function Documentos({ searchParams }: { searchParams: Promise<Filtros> }) {
  const u = await exigirUsuario();
  const f = await searchParams;
  const [lista, empresas] = await Promise.all([
    listarDocumentos(u, { empresaId: f.empresa, competencia: f.competencia, tipo: f.tipo, status: f.status, nome: f.nome }),
    opcoesEmpresas(u),
  ]);
  return (
    <>
      <div className="cabecalho">
        <div>
          <h1>Documentos</h1>
          <p>Pesquise por empresa, competência, tipo, status e nome do arquivo.</p>
        </div>
        <Link className="botao" href="/documentos/enviar">Enviar documento</Link>
      </div>
      <div className="cartao">
        <form className="filtros">
          <label>Nome do arquivo<input name="nome" defaultValue={f.nome} /></label>
          <label>
            Empresa
            <select name="empresa" defaultValue={f.empresa ?? ""}>
              <option value="">Todas</option>
              {empresas.map((e) => <option key={e.id} value={e.id}>{e.razaoSocial}</option>)}
            </select>
          </label>
          <label>Competência<input type="month" name="competencia" defaultValue={f.competencia} /></label>
          <label>
            Tipo
            <select name="tipo" defaultValue={f.tipo ?? ""}>
              <option value="">Todos</option>
              {Object.entries(TIPOS_DOCUMENTO).map(([k, r]) => <option key={k} value={k}>{r}</option>)}
            </select>
          </label>
          <label>
            Status
            <select name="status" defaultValue={f.status ?? ""}>
              <option value="">Todos</option>
              {Object.entries(STATUS_DOCUMENTO).map(([k, r]) => <option key={k} value={k}>{r}</option>)}
            </select>
          </label>
          <button type="submit">Pesquisar</button>
          <Link href="/documentos" className="botao secundario">Limpar</Link>
        </form>
        <p className="suave">{lista.length} documento(s){lista.length === 200 ? " — mostrando os 200 mais recentes; refine a pesquisa" : ""}</p>
        <table className="tabela">
          <thead>
            <tr><th>Arquivo</th><th>Empresa</th><th>Tipo</th><th>Comp.</th><th>Canal</th><th>Recebido</th><th>Situação</th></tr>
          </thead>
          <tbody>
            {lista.map((d) => (
              <tr key={d.id}>
                <td>
                  <Link href={`/documentos/${d.id}`}>{d.nomeOriginal}</Link>
                  {d.duplicadoDe && <div><span className="etiqueta alerta">duplicado</span></div>}
                </td>
                <td>{d.empresaNome ?? <span className="etiqueta alerta">Sem empresa</span>}</td>
                <td>{TIPOS_DOCUMENTO[d.tipo as keyof typeof TIPOS_DOCUMENTO] ?? d.tipo}</td>
                <td>{formatarCompetencia(d.competencia)}</td>
                <td>{CANAIS[d.canalOrigem]}</td>
                <td>{formatarDataHora(d.criadoEm)}<div className="suave">{d.criadoPorNome}</div></td>
                <td>
                  <EtiquetaStatus status={d.status} />
                  {d.verificacao !== "limpo" && <div><EtiquetaVerificacao v={d.verificacao} /></div>}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
        {lista.length === 0 && <p className="vazio">Nenhum documento encontrado.</p>}
      </div>
    </>
  );
}
