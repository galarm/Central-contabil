/**
 * SIMULADOR PARA TESTES — NÃO é um antivírus.
 * Só reconhece o arquivo de teste padrão EICAR. Serve para testar o fluxo
 * em máquinas sem o Defender (ex.: Linux). O app recusa este modo em produção.
 */
import { readFile } from "node:fs/promises";
import type { Antivirus, ResultadoVerificacao } from "./tipos";

// Montado em partes para que o próprio código-fonte não seja confundido com o arquivo de teste.
export const ASSINATURA_EICAR = [
  "X5O!P%@AP[4\\PZX54(P^)7CC)7}$",
  "EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*",
].join("");

export class TesteEicarAntivirus implements Antivirus {
  readonly nome = "Simulador de teste (EICAR)";
  constructor(private readonly simularIndisponivel = false) {}

  async verificar(caminhoArquivo: string): Promise<ResultadoVerificacao> {
    if (this.simularIndisponivel) return { status: "indisponivel", detalhe: "Simulador: antivírus indisponível." };
    try {
      const conteudo = await readFile(caminhoArquivo, "latin1");
      if (conteudo.includes(ASSINATURA_EICAR))
        return { status: "infectado", detalhe: "Simulador: assinatura de teste EICAR encontrada." };
      return { status: "limpo", detalhe: "Simulador de teste: nenhuma assinatura EICAR (não é antivírus real)." };
    } catch {
      return { status: "infectado", detalhe: "Arquivo não pôde ser lido (removido ou bloqueado)." };
    }
  }
}
