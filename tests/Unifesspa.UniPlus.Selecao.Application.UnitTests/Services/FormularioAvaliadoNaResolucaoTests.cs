namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

/// <summary>O formulário avaliado só volta da resolução dos dados a quem o pede: ele tem as respostas da pessoa inteiras.</summary>
public sealed class FormularioAvaliadoNaResolucaoTests
{
    private readonly CenarioDaApuracaoDaHomologacao _cenario = new();

    [Fact(DisplayName = "Sem pedir, o formulário avaliado não é retido, e usá-lo é erro")]
    public async Task SemPedir_NaoRetem()
    {
        DadosResolvidosDaInscricao resolvidos = await ResolverAsync(comFormulario: false);

        Func<object> usar = () => resolvidos.FormularioAvaliado;

        usar.Should().Throw<InvalidOperationException>();
    }

    [Fact(DisplayName = "Pedido, o formulário avaliado volta junto da inscrição resolvida")]
    public async Task Pedido_Devolve()
    {
        DadosResolvidosDaInscricao resolvidos = await ResolverAsync(comFormulario: true);

        resolvidos.FormularioAvaliado.Itens.Should().NotBeNull();
        resolvidos.ToString().Should().Be(nameof(DadosResolvidosDaInscricao));
    }

    private async Task<DadosResolvidosDaInscricao> ResolverAsync(bool comFormulario)
    {
        await _cenario.PrepararAsync(CenarioDaApuracaoDaHomologacao.Regra(CenarioDaApuracaoDaHomologacao.Alternativa(
            CenarioDaApuracaoDaHomologacao.Condicao(2024))), [_cenario.Preliminar], true);
        await _cenario.IncluirPeriodoDaInscricaoAsync();
        _cenario.LeitorDasRespostas.LerAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<RespostasPedidas>(), Arg.Any<CancellationToken>())
            .Returns(chamada => (IReadOnlyList<RespostasLidas>)[.. chamada.Arg<IReadOnlyCollection<Guid>>().Select(_cenario.SemRespostas)]);
        InscricaoNaVersaoFixada inscricao = new(Guid.CreateVersion7(), _cenario.VersaoId, Guid.CreateVersion7(), null, CenarioDosProdutosPrevistos.Agora);
        PedidoDeDadosDasInscricoes pedido = new(_cenario.ProcessoId, _cenario.NumeroDaVersao, ["PERGUNTA_NOVA"], [inscricao]) { ComFormularioAvaliado = comFormulario };

        return (await _cenario.Resolucao().ResolverAsync(pedido, CancellationToken.None)).Value![inscricao.Id].Value!;
    }
}
