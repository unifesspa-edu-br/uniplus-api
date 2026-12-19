namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

public sealed class AlteracoesDoDocumentoTests
{
    [Theory]
    [InlineData("/etapas", "faseChave", TipoDaAlteracao.CampoAlterado, true)]
    [InlineData("/etapas", "inicio", TipoDaAlteracao.CampoAlterado, false)]
    [InlineData("/etapas", "faseChave", TipoDaAlteracao.ParteIncluida, false)]
    [InlineData("/formularios", "faseChave", TipoDaAlteracao.CampoAlterado, false)]
    public void MudamAFaseDasEtapas_DiferencasDoDocumento_IdentificaCampoDaEtapa(
        string bloco, string campo, TipoDaAlteracao tipo, bool esperado)
    {
        var alteracoes = new AlteracoesDoDocumento([new(bloco, "chave", campo, $"{bloco}/0/{campo}", tipo)]);
        alteracoes.MudamAFaseDasEtapas.Should().Be(esperado);
    }
}
