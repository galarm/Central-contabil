/**
 * Microsoft Defender (Windows) pela linha de comando: MpCmdRun.exe.
 * Códigos de saída: 0 = nenhuma ameaça; 2 = ameaça encontrada; outros = falha.
 * Qualquer falha é tratada como "indisponível" — o arquivo continua em quarentena.
 */
import { execFile } from "node:child_process";
import { existsSync, readdirSync } from "node:fs";
import path from "node:path";
import type { Antivirus, ResultadoVerificacao } from "./tipos";

export type ExecutarComando = (
  programa: string,
  argumentos: string[],
) => Promise<{ codigo: number | null; saida: string }>;

const executarPadrao: ExecutarComando = (programa, argumentos) =>
  new Promise((resolve) => {
    execFile(
      programa,
      argumentos,
      { timeout: 120_000, windowsHide: true, maxBuffer: 1024 * 1024 },
      (erro, stdout, stderr) => {
        const codigo = erro ? (typeof erro.code === "number" ? erro.code : null) : 0;
        resolve({ codigo, saida: `${stdout ?? ""}${stderr ?? ""}` });
      },
    );
  });

/** Procura o MpCmdRun.exe: primeiro a versão mais nova da "Platform", depois Program Files. */
export function localizarMpCmdRun(caminhoConfigurado?: string): string | null {
  if (caminhoConfigurado) return existsSync(caminhoConfigurado) ? caminhoConfigurado : null;
  if (process.platform !== "win32") return null;
  const plataforma = "C:\\ProgramData\\Microsoft\\Windows Defender\\Platform";
  try {
    const versoes = readdirSync(plataforma).sort().reverse();
    for (const v of versoes) {
      const c = path.join(plataforma, v, "MpCmdRun.exe");
      if (existsSync(c)) return c;
    }
  } catch {
    /* pasta não existe */
  }
  const padrao = "C:\\Program Files\\Windows Defender\\MpCmdRun.exe";
  return existsSync(padrao) ? padrao : null;
}

export class DefenderAntivirus implements Antivirus {
  readonly nome = "Microsoft Defender";

  constructor(
    private readonly caminhoMpCmdRun: string | null,
    private readonly executar: ExecutarComando = executarPadrao,
    private readonly arquivoExiste: (c: string) => boolean = existsSync,
  ) {}

  async verificar(caminhoArquivo: string): Promise<ResultadoVerificacao> {
    // A proteção em tempo real do Defender pode remover o arquivo assim que ele é gravado.
    if (!this.arquivoExiste(caminhoArquivo))
      return { status: "infectado", detalhe: "Arquivo removido pela proteção em tempo real do Defender." };

    if (!this.caminhoMpCmdRun)
      return { status: "indisponivel", detalhe: "MpCmdRun.exe não encontrado (Defender indisponível)." };

    const { codigo, saida } = await this.executar(this.caminhoMpCmdRun, [
      "-Scan",
      "-ScanType",
      "3",
      "-File",
      caminhoArquivo,
      "-DisableRemediation",
    ]);

    if (codigo === 0) return { status: "limpo", detalhe: "Defender: nenhuma ameaça encontrada." };
    if (codigo === 2) {
      const ameaca = saida.match(/Threat\s*:\s*(.+)/i)?.[1]?.trim();
      return { status: "infectado", detalhe: `Defender encontrou ameaça${ameaca ? `: ${ameaca}` : "."}` };
    }
    // Pode ter sido removido durante a verificação.
    if (!this.arquivoExiste(caminhoArquivo))
      return { status: "infectado", detalhe: "Arquivo removido pelo Defender durante a verificação." };
    return {
      status: "indisponivel",
      detalhe: `Defender não concluiu a verificação (código ${codigo ?? "desconhecido"}).`,
    };
  }
}
