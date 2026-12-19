namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.Queries.Vocabularios;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

public sealed class VocabulariosDaApuracaoTests
{
    [Fact]
    public void ListarSugestoesNaApuracao_Consulta_DevolveCodigosERotulos()
    {
        IReadOnlyList<CodigoComRotulo<SugestaoNaApuracao>> opcoes = ListarSugestoesNaApuracaoQueryHandler.Handle(new());

        opcoes.Select(static opcao => opcao.Codigo).Should().Equal("DEFERIR", "NAO_DEFERIR", "SEM_SUGESTAO");
        opcoes.Should().OnlyContain(static opcao => !string.IsNullOrWhiteSpace(opcao.Rotulo));
    }

    [Fact]
    public void ListarSituacoesDoParecerNaApuracao_Consulta_DevolveCodigosERotulos()
    {
        IReadOnlyList<CodigoComRotulo<SituacaoDoParecerNaApuracao>> opcoes = ListarSituacoesDoParecerNaApuracaoQueryHandler.Handle(new());

        opcoes.Select(static opcao => opcao.Codigo).Should().Equal("SEM_PARECER", "COM_PARECER");
        opcoes.Should().OnlyContain(static opcao => !string.IsNullOrWhiteSpace(opcao.Rotulo));
    }
}
