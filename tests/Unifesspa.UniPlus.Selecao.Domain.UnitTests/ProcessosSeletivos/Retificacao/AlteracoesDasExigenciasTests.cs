namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Xunit;

public sealed class AlteracoesDasExigenciasTests
{
    [Theory]
    [InlineData("/documentosExigidos", true)]
    [InlineData("/documentosExigidos/exigencias", true)]
    [InlineData("/documentosExigidos/regrasDeComprovacao", true)]
    [InlineData("/documentosExigidosOutro", false)]
    [InlineData("/cronograma/fases", false)]
    public void MudamAsExigencias_BlocoAlterado_IdentificaSomenteOBlocoDasExigencias(string bloco, bool esperado)
    {
        AlteracoesDoDocumento alteracoes = new([new(bloco, null, null, bloco, TipoDaAlteracao.ParteIncluida)]);

        alteracoes.MudamAsExigencias.Should().Be(esperado);
    }
}
