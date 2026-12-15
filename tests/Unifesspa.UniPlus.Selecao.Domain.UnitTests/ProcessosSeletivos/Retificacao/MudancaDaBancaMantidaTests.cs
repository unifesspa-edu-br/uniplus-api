namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

public sealed class MudancaDaBancaMantidaTests
{
    [Theory]
    [InlineData("/cronograma/fases", "bancasRequeridas/banca/regraDeDeliberacao", false)]
    [InlineData("/cronograma/fases", "bancasRequeridas/banca/regraDeDeliberacao/faixaDeIntegrantes/minimo", false)]
    [InlineData("/etapas", "bancas/banca/regraDeDeliberacao/modo", true)]
    public void De_RegraDeBancaMantida_RetornaLugarBancaEPonteiro(string bloco, string campo, bool naEtapa)
    {
        AlteracoesDoDocumento.Alteracao alteracao = new(bloco, "lugar", campo, "/ponteiro", TipoDaAlteracao.CampoAlterado);
        MudancaDaBancaMantida.De(alteracao).Should().Be(new MudancaDaBancaMantida(naEtapa, "lugar", "banca", "/ponteiro"));
    }

    [Theory]
    [InlineData("/cronograma/fases", "lugar", "bancasRequeridas/banca/regraDeDeliberacao", TipoDaAlteracao.ParteIncluida)]
    [InlineData("/cronograma/fases", "lugar", "bancasRequeridas/banca/regraDeDeliberacao", TipoDaAlteracao.ParteRetirada)]
    [InlineData("/cronograma/fases", "lugar", "bancasRequeridas/banca/regraDeDeliberacao", TipoDaAlteracao.OrdemAlterada)]
    [InlineData("/cronograma/fases", null, "bancasRequeridas/banca/regraDeDeliberacao", TipoDaAlteracao.CampoAlterado)]
    [InlineData("/cronograma/fases", "", "bancasRequeridas/banca/regraDeDeliberacao", TipoDaAlteracao.CampoAlterado)]
    [InlineData("/cronograma/fases", "lugar", null, TipoDaAlteracao.CampoAlterado)]
    [InlineData("/cronograma/fases", "lugar", "bancasRequeridas//regraDeDeliberacao", TipoDaAlteracao.CampoAlterado)]
    [InlineData("/cronograma/fases", "lugar", "bancasRequeridas/banca", TipoDaAlteracao.CampoAlterado)]
    [InlineData("/cronograma/fases", "lugar", "bancasRequeridas/banca/tipoBancaCodigo", TipoDaAlteracao.CampoAlterado)]
    [InlineData("/cronograma/fases", "lugar", "bancas/banca/regraDeDeliberacao", TipoDaAlteracao.CampoAlterado)]
    [InlineData("/etapas", "lugar", "bancasRequeridas/banca/regraDeDeliberacao", TipoDaAlteracao.CampoAlterado)]
    [InlineData("/outro", "lugar", "bancas/banca/regraDeDeliberacao", TipoDaAlteracao.CampoAlterado)]
    public void De_AlteracaoForaDaRegraDeBancaMantida_RetornaNulo(string bloco, string? chave, string? campo, TipoDaAlteracao tipo)
    {
        AlteracoesDoDocumento.Alteracao alteracao = new(bloco, chave, campo, "/ponteiro", tipo);
        MudancaDaBancaMantida.De(alteracao).Should().BeNull();
    }
}
