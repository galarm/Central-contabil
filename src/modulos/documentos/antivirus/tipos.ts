/**
 * Interface do antivírus. Para trocar de antivírus no futuro,
 * basta criar outra classe com o mesmo formato.
 */
export type ResultadoVerificacao = {
  status: "limpo" | "infectado" | "indisponivel";
  detalhe: string;
};

export interface Antivirus {
  readonly nome: string;
  verificar(caminhoArquivo: string): Promise<ResultadoVerificacao>;
}
