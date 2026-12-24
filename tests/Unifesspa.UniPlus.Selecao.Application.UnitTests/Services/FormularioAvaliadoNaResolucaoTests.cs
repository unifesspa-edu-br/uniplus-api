namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

/// <summary>A resolução dos dados de muitas inscrições não devolve o formulário avaliado, que tem as respostas da pessoa inteiras.</summary>
public sealed class FormularioAvaliadoNaResolucaoTests
{
    private readonly CenarioDaApuracaoDaHomologacao _cenario = new();

    [Fact(DisplayName = "O formulário avaliado não é retido, e usá-lo é erro")]
    public async Task Resolver_NaoRetemOFormulario()
    {
        DadosResolvidosDaInscricao resolvidos = await ResolverAsync();

        Func<object> usar = () => resolvidos.FormularioAvaliado;

        usar.Should().Throw<InvalidOperationException>();
        resolvidos.ToString().Should().Be(nameof(DadosResolvidosDaInscricao));
    }

    private async Task<DadosResolvidosDaInscricao> ResolverAsync()
    {
        await _cenario.PrepararAsync(CenarioDaApuracaoDaHomologacao.Regra(CenarioDaApuracaoDaHomologacao.Alternativa(
            CenarioDaApuracaoDaHomologacao.Condicao(2024))), [_cenario.Preliminar], true);
        await _cenario.IncluirPeriodoDaInscricaoAsync();
        _cenario.LeitorDasRespostas.LerAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<RespostasPedidas>(), Arg.Any<CancellationToken>())
            .Returns(chamada => (IReadOnlyList<RespostasLidas>)[.. chamada.Arg<IReadOnlyCollection<Guid>>().Select(_cenario.SemRespostas)]);
        InscricaoNaVersaoFixada inscricao = new(Guid.CreateVersion7(), _cenario.VersaoId, Guid.CreateVersion7(), null, CenarioDosProdutosPrevistos.Agora);
        PedidoDeDadosDasInscricoes pedido = new(_cenario.ProcessoId, _cenario.NumeroDaVersao, ["PERGUNTA_NOVA"], [inscricao]);

        return (await _cenario.Resolucao().ResolverAsync(pedido, CancellationToken.None)).Value![inscricao.Id].Value!;
    }
}
