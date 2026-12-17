/**
 * Validação do tipo REAL do arquivo, olhando o conteúdo (assinatura binária),
 * e não só a extensão do nome.
 */
import { fileTypeFromBuffer } from "file-type";

/** Tipos binários aceitos: tipo detectado → extensões aceitas no nome. */
const BINARIOS: Record<string, { extensoes: string[]; mime: string }> = {
  pdf: { extensoes: ["pdf"], mime: "application/pdf" },
  png: { extensoes: ["png"], mime: "image/png" },
  jpg: { extensoes: ["jpg", "jpeg"], mime: "image/jpeg" },
  docx: {
    extensoes: ["docx"],
    mime: "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
  },
  xlsx: {
    extensoes: ["xlsx"],
    mime: "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
  },
};

/** Tipos de texto aceitos (não têm assinatura binária). */
const TEXTOS: Record<string, string> = {
  xml: "application/xml",
  csv: "text/csv",
  txt: "text/plain",
  ofx: "application/x-ofx",
};

export const EXTENSOES_ACEITAS = [
  ...Object.values(BINARIOS).flatMap((b) => b.extensoes),
  ...Object.keys(TEXTOS),
];

export type ResultadoTipo = { ok: true; mime: string; extensao: string } | { ok: false; motivo: string };

function extensaoDe(nome: string): string {
  const i = nome.lastIndexOf(".");
  return i < 0 ? "" : nome.slice(i + 1).toLowerCase();
}

function pareceTexto(buf: Buffer): boolean {
  const amostra = buf.subarray(0, 64 * 1024);
  let controles = 0;
  for (const b of amostra) {
    if (b === 0) return false; // byte nulo = binário
    if (b < 9 || (b > 13 && b < 32)) controles++;
  }
  return controles / Math.max(amostra.length, 1) < 0.01;
}

export async function validarTipoArquivo(nomeOriginal: string, conteudo: Buffer): Promise<ResultadoTipo> {
  if (conteudo.length === 0) return { ok: false, motivo: "Arquivo vazio." };
  const ext = extensaoDe(nomeOriginal);
  if (!EXTENSOES_ACEITAS.includes(ext))
    return { ok: false, motivo: `Extensão ".${ext || "(sem extensão)"}" não é aceita.` };

  const detectado = await fileTypeFromBuffer(conteudo);

  if (detectado && detectado.ext !== "xml") {
    const regra = BINARIOS[detectado.ext];
    if (!regra) return { ok: false, motivo: `Conteúdo do tipo "${detectado.ext}" não é aceito.` };
    if (!regra.extensoes.includes(ext))
      return {
        ok: false,
        motivo: `O nome diz ".${ext}", mas o conteúdo é "${detectado.ext}". Arquivo recusado.`,
      };
    return { ok: true, mime: regra.mime, extensao: ext };
  }

  // Sem assinatura binária (ou XML): precisa ser um tipo de texto e parecer texto de verdade.
  if (!(ext in TEXTOS)) return { ok: false, motivo: `O conteúdo não corresponde a um arquivo ".${ext}".` };
  if (!pareceTexto(conteudo)) return { ok: false, motivo: `O conteúdo não é texto, mas o nome diz ".${ext}".` };
  if (ext === "xml") {
    const inicio = conteudo.subarray(0, 512).toString("utf8").replace(/^\uFEFF/, "").trimStart();
    if (!inicio.startsWith("<")) return { ok: false, motivo: "O conteúdo não parece um XML." };
  }
  return { ok: true, mime: TEXTOS[ext], extensao: ext };
}
