namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

public sealed class ReconhecimentoDeBancasTests
{
    [Theory]
    [InlineData("/cronograma/fases", "bancasRequeridas", true)]
    [InlineData("/etapas", "bancas", true)]
    [InlineData("/cronograma/fases", "bancas", false)]
    [InlineData("/etapas", "bancasRequeridas", false)]
    [InlineData("/etapas", "bancas/chave", false)]
    [InlineData("/outro", "bancas", false)]
    public void BancaIncluida_ListaNoLugar_RetornaReconhecimento(string bloco, string campo, bool reconhecida)
    {
        AlteracoesDoDocumento.Alteracao alteracao = new(bloco, "lugar", campo, "/ponteiro", TipoDaAlteracao.ParteIncluida);
        AlteracoesAceitasNaRetificacao.BancaIncluida(alteracao).Should().Be(reconhecida);
    }

    [Theory]
    [InlineData("/cronograma/fases", "bancasRequeridas", true)]
    [InlineData("/etapas", "bancas", true)]
    [InlineData("/cronograma/fases", "bancas", false)]
    [InlineData("/etapas", "bancasRequeridas", false)]
    [InlineData("/etapas", "bancas/chave", false)]
    [InlineData("/outro", "bancas", false)]
    public void Corresponde_ListaNoLugar_RetornaReconhecimento(string bloco, string campo, bool reconhecida)
    {
        AlteracoesDoDocumento.Alteracao alteracao = new(bloco, "lugar", campo, "/ponteiro", TipoDaAlteracao.ParteRetirada);
        BancaRetirada.Corresponde(alteracao).Should().Be(reconhecida);
    }
}
