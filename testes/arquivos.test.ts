import { mkdtempSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import { describe, expect, it } from "vitest";
import { DefenderAntivirus } from "@/modulos/documentos/antivirus/defender";
import { ASSINATURA_EICAR, TesteEicarAntivirus } from "@/modulos/documentos/antivirus/teste-eicar";
import { validarTipoArquivo } from "@/modulos/documentos/tipo-arquivo";

const PDF = Buffer.from("%PDF-1.4\n1 0 obj<<>>endobj\ntrailer<<>>\n%%EOF\n");
const PNG = Buffer.from("89504e470d0a1a0a0000000d49484452000000010000000108060000001f15c4890000000d4944415478da63f8ffff3f0005fe02fea7d6a0bc0000000049454e44ae426082", "hex");

describe("Validação do tipo real do arquivo", () => {
  it("aceita PDF, PNG, XML e CSV legítimos", async () => {
    expect((await validarTipoArquivo("nota.pdf", PDF)).ok).toBe(true);
    expect((await validarTipoArquivo("foto.PNG", PNG)).ok).toBe(true);
    expect((await validarTipoArquivo("nfe.xml", Buffer.from('<?xml version="1.0"?><nfeProc/>'))).ok).toBe(true);
    expect((await validarTipoArquivo("extrato.csv", Buffer.from("data;valor\n01/12/2026;10,00\n"))).ok).toBe(true);
  });
  it("recusa extensão falsa (PNG com nome .pdf)", async () => {
    const r = await validarTipoArquivo("nota.pdf", PNG);
    expect(r.ok).toBe(false);
  });
  it("recusa executável renomeado para .txt e .pdf", async () => {
    const exe = Buffer.concat([Buffer.from("MZ"), Buffer.alloc(200, 0)]);
    expect((await validarTipoArquivo("leia.txt", exe)).ok).toBe(false);
    expect((await validarTipoArquivo("nota.pdf", exe)).ok).toBe(false);
  });
  it("recusa extensões não aceitas e arquivo vazio", async () => {
    expect((await validarTipoArquivo("programa.exe", PDF)).ok).toBe(false);
    expect((await validarTipoArquivo("vazio.pdf", Buffer.alloc(0))).ok).toBe(false);
  });
});

describe("Microsoft Defender (MpCmdRun) — interpretação dos resultados", () => {
  const existe = () => true;
  it("código 0 = limpo", async () => {
    const av = new DefenderAntivirus("MpCmdRun.exe", async () => ({ codigo: 0, saida: "found no threats" }), existe);
    expect((await av.verificar("x")).status).toBe("limpo");
  });
  it("código 2 = infectado, com o nome da ameaça", async () => {
    const av = new DefenderAntivirus("MpCmdRun.exe", async () => ({ codigo: 2, saida: "Threat                  : Virus:DOS/EICAR_Test_File" }), existe);
    const r = await av.verificar("x");
    expect(r.status).toBe("infectado");
    expect(r.detalhe).toContain("EICAR");
  });
  it("outros códigos, sem MpCmdRun ou erro = indisponível (fica em quarentena)", async () => {
    expect((await new DefenderAntivirus("MpCmdRun.exe", async () => ({ codigo: 1, saida: "" }), existe).verificar("x")).status).toBe("indisponivel");
    expect((await new DefenderAntivirus("MpCmdRun.exe", async () => ({ codigo: null, saida: "timeout" }), existe).verificar("x")).status).toBe("indisponivel");
    expect((await new DefenderAntivirus(null).verificar(__filename)).status).toBe("indisponivel");
  });
  it("arquivo removido pela proteção em tempo real = infectado", async () => {
    const av = new DefenderAntivirus("MpCmdRun.exe", async () => ({ codigo: 0, saida: "" }), () => false);
    expect((await av.verificar("x")).status).toBe("infectado");
  });
  it("chama o MpCmdRun com os parâmetros certos (sem remover o arquivo)", async () => {
    let args: string[] = [];
    const av = new DefenderAntivirus("MpCmdRun.exe", async (_p, a) => ((args = a), { codigo: 0, saida: "" }), existe);
    await av.verificar("C:\\q\\arquivo");
    expect(args).toEqual(["-Scan", "-ScanType", "3", "-File", "C:\\q\\arquivo", "-DisableRemediation"]);
  });
});

describe("Simulador de teste (EICAR)", () => {
  it("detecta o arquivo de teste EICAR", async () => {
    const dir = mkdtempSync(path.join(tmpdir(), "eicar-"));
    const f = path.join(dir, "e");
    writeFileSync(f, ASSINATURA_EICAR);
    expect((await new TesteEicarAntivirus().verificar(f)).status).toBe("infectado");
    writeFileSync(f, "texto normal");
    expect((await new TesteEicarAntivirus().verificar(f)).status).toBe("limpo");
  });
});
