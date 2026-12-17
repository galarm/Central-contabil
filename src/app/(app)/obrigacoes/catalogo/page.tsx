import Link from "next/link";
import { formatarCompetencia } from "@/lib/datas";
import { REGIMES } from "@/modulos/empresas/regimes";
import { AJUSTES, listarRegras, TIPOS_OBRIGACAO } from "@/modulos/obrigacoes/servico";
import { exigirAdmin } from "@/modulos/usuarios/sessao";
import { FormRegra } from "./FormRegra";

export const metadata = { title: "Catálogo de obrigações" };

export default async function Catalogo({ searchParams }: { searchParams: Promise<{ salvo?: string }> }) {
  await exigirAdmin();
  const { salvo } = await searchParams;
  const regras = await listarRegras();
  return (
    <>
      <div className="cabecalho">
        <div>
          <h1>Catálogo de obrigações</h1>
          <p>Regras usadas para gerar as obrigações mensais de cada empresa.</p>
        </div>
      </div>
      {salvo && <p className="msg ok">Regra salva.</p>}
      <p className="msg alerta">
        As regras de exemplo criadas pelo seed são só ilustrativas. Confira prazos e regimes com a legislação vigente antes de usar.
      </p>
      <div className="cartao">
        <table className="tabela">
          <thead><tr><th>Obrigação</th><th>Tipo</th><th>Regimes</th><th>Vencimento</th><th>Validade</th><th></th></tr></thead>
          <tbody>
            {regras.map((r) => (
              <tr key={r.id} style={{ opacity: r.ativa ? 1 : 0.55 }}>
                <td><strong>{r.nome}</strong> {!r.ativa && <span className="etiqueta">inativa</span>}{r.descricao && <div className="suave">{r.descricao}</div>}</td>
                <td>{TIPOS_OBRIGACAO[r.tipo]}</td>
                <td>{r.regimes.map((x) => REGIMES[x]).join(", ")}</td>
                <td>Dia {r.diaVencimento}, {r.mesesAposCompetencia === 0 ? "no mês" : `+${r.mesesAposCompetencia} mês(es)`}<div className="suave">{AJUSTES[r.ajusteDiaUtil]}</div></td>
                <td>{formatarCompetencia(r.vigenciaInicio)} até {r.vigenciaFim ? formatarCompetencia(r.vigenciaFim) : "hoje"}</td>
                <td><Link className="botao pequeno secundario" href={`/obrigacoes/catalogo/${r.id}`}>Editar</Link></td>
              </tr>
            ))}
          </tbody>
        </table>
        {regras.length === 0 && <p className="vazio">Nenhuma regra cadastrada.</p>}
      </div>
      <div className="cartao">
        <h2>Nova regra</h2>
        <FormRegra />
      </div>
    </>
  );
}
