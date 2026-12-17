import Link from "next/link";
import { EtiquetaStatus } from "@/componentes/Etiquetas";
import { formatarDataHora } from "@/lib/datas";
import { CANAIS, listarDocumentos } from "@/modulos/documentos/servico";
import { exigirUsuario } from "@/modulos/usuarios/sessao";

export const metadata = { title: "Triagem" };

export default async function Triagem() {
  const u = await exigirUsuario();
  const lista = (await listarDocumentos(u, { semEmpresa: true })).filter((d) => d.verificacao === "limpo");
  return (
    <>
      <div className="cabecalho">
        <div>
          <h1>Triagem</h1>
          <p>
            Documentos recebidos sem empresa identificada.{" "}
            {u.perfil === "admin" ? "Você vê os de todos." : "Você vê os que você mesmo registrou."}
          </p>
        </div>
      </div>
      <div className="cartao">
        <table className="tabela">
          <thead><tr><th>Arquivo</th><th>Canal / quem enviou</th><th>Recebido</th><th>Status</th><th></th></tr></thead>
          <tbody>
            {lista.map((d) => (
              <tr key={d.id}>
                <td><Link href={`/documentos/${d.id}`}>{d.nomeOriginal}</Link></td>
                <td>{CANAIS[d.canalOrigem]}</td>
                <td>{formatarDataHora(d.criadoEm)}<div className="suave">{d.criadoPorNome}</div></td>
                <td><EtiquetaStatus status={d.status} /></td>
                <td><Link className="botao pequeno" href={`/documentos/${d.id}`}>Identificar empresa</Link></td>
              </tr>
            ))}
          </tbody>
        </table>
        {lista.length === 0 && <p className="vazio">Nada para triar. 👍</p>}
      </div>
    </>
  );
}
