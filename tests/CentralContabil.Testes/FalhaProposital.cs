namespace CentralContabil.Testes;

/// <summary>SÓ NA BRANCH DE TESTE: prova que uma versão que não passa nos testes não é instalada.</summary>
public class FalhaProposital
{
    [Fact] public void FalhaDePropositoParaTestarAAtualizacao() => Assert.Fail("Falha proposital (branch verificar-item3).");
}
