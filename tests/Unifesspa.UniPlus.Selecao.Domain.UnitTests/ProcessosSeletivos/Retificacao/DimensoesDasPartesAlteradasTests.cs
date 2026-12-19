namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

public sealed class DimensoesDasPartesAlteradasTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PartesAlteradas_TrocaDaOrdemPorPreenchimento_RetornaUmaParte(bool retiradaPrimeiro)
    {
        AlteracoesDoDocumento.Alteracao retirada = new("/ordemDeRemanejamento", null, null, "/ordemDeRemanejamento", TipoDaAlteracao.ParteRetirada);
        AlteracoesDoDocumento.Alteracao inclusao = new("/preenchimentoDasVagas", null, null, "/preenchimentoDasVagas", TipoDaAlteracao.ParteIncluida);
        AlteracoesDoDocumento alteracoes = new(retiradaPrimeiro ? [retirada, inclusao] : [inclusao, retirada]);

        alteracoes.PartesAlteradas().Should().Equal(new ParteAlterada(DimensaoConformidade.PreenchimentoDasVagas, "Preenchimento das vagas", "/preenchimentoDasVagas"));
    }

    [Fact]
    public void PartesAlteradas_IdentificacaoEContagemDePrazos_RetornaDuasDimensoes()
    {
        AlteracoesDoDocumento alteracoes = new([
            Mudanca("/identificacao/nome"), Mudanca("/identificacao/localidadeCodigoIbge")]);

        alteracoes.PartesAlteradas().Should().Equal(
            new ParteAlterada(DimensaoConformidade.Identificacao, "Identificação", "/identificacao"),
            new ParteAlterada(DimensaoConformidade.ContagemDePrazos, "Contagem de prazos", "/identificacao"));
    }

    [Fact]
    public void Nome_TodasAsDimensoesDeclaradas_RetornaNome()
    {
        DimensaoConformidade.DimensoesDoDocumento.Should().NotBeEmpty();
        foreach (string codigo in DimensaoConformidade.DimensoesDoDocumento)
        {
            DimensaoConformidade.Nome(codigo).Should().NotBeNullOrWhiteSpace();
        }
    }

    private static AlteracoesDoDocumento.Alteracao Mudanca(string ponteiro) =>
        new(ponteiro, null, null, ponteiro, TipoDaAlteracao.CampoAlterado);
}
