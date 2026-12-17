import { formatarDataHora } from "@/lib/datas";

type Item = {
  id: number;
  criadoEm: Date;
  usuarioNome: string | null;
  descricao: string;
  antes: unknown;
  depois: unknown;
};

export function LinhaDoTempo({ itens }: { itens: Item[] }) {
  if (itens.length === 0) return <p className="vazio">Nenhuma atividade registrada.</p>;
  return (
    <ul className="linha-tempo">
      {itens.map((a) => (
        <li key={a.id}>
          <div className="quando">
            {formatarDataHora(a.criadoEm)} · {a.usuarioNome ?? "Sistema"}
          </div>
          <div>{a.descricao}</div>
          {(a.antes != null || a.depois != null) && (
            <details>
              <summary>Valores antes / depois</summary>
              <pre>Antes: {JSON.stringify(a.antes, null, 1) ?? "—"}{"\n"}Depois: {JSON.stringify(a.depois, null, 1) ?? "—"}</pre>
            </details>
          )}
        </li>
      ))}
    </ul>
  );
}
