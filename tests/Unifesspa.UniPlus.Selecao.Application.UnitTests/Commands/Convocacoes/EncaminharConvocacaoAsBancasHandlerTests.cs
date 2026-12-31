namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Convocacoes;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class EncaminharConvocacaoAsBancasHandlerTests
{
    private const string Modalidade = "LB_PPI";
    private readonly CenarioDoEncaminhamento _cenario = new();
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IConvocacaoReader _convocacoes = Substitute.For<IConvocacaoReader>();
    private readonly IUnitOfWork _unidade = Substitute.For<IUnitOfWork>();
    private readonly IAgendaDasBancasRepository _agenda = Substitute.For<IAgendaDasBancasRepository>();

    public EncaminharConvocacaoAsBancasHandlerTests() =>
        _cenario.ComEtapas(CenarioDoEncaminhamento.Etapa(1, _cenario.Banca("a", TipoDeBanca.Entrevista, Modalidade)));

    [Fact(DisplayName = "Trava o processo antes de ler, encaminha a convocação pedida e salva uma vez")]
    public async Task Handle_ConvocacaoDoProcesso_EncaminhaESalva()
    {
        ConvocacaoView convocacao = _cenario.QueEnviou(Modalidade);
        _convocacoes.DaInscricaoAsync(convocacao.InscricaoId, Arg.Any<CancellationToken>()).Returns([_cenario.Convocada(Modalidade), convocacao]);

        await ExecutarAsync(new(_cenario.ProcessoId, convocacao.InscricaoId, convocacao.Id));

        _cenario.Encaminhamentos.Gravados.Should().ContainSingle(gravado => gravado.ConvocacaoId == convocacao.Id);
        await _unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        Received.InOrder(() =>
        {
            _ = _processos.TravarParaLeituraAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>());
            _ = _convocacoes.DaInscricaoAsync(convocacao.InscricaoId, Arg.Any<CancellationToken>());
            _ = _unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        });
    }

    [Fact(DisplayName = "A convocação que não existe mais termina o pedido sem gravar")]
    public async Task Handle_ConvocacaoAusente_NaoGrava()
    {
        _convocacoes.DaInscricaoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([]);

        await ExecutarAsync(new(_cenario.ProcessoId, Guid.CreateVersion7(), Guid.CreateVersion7()));

        _cenario.Encaminhamentos.Gravados.Should().BeEmpty();
        await _unidade.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O pedido que cita outro processo falha sem gravar")]
    public async Task Handle_ProcessoDiferente_Falha()
    {
        ConvocacaoView convocacao = _cenario.QueEnviou(Modalidade);
        _convocacoes.DaInscricaoAsync(convocacao.InscricaoId, Arg.Any<CancellationToken>()).Returns([convocacao]);

        Func<Task> pedido = () => ExecutarAsync(new(Guid.CreateVersion7(), convocacao.InscricaoId, convocacao.Id));

        await pedido.Should().ThrowAsync<InvalidOperationException>();
        _cenario.Encaminhamentos.Gravados.Should().BeEmpty();
        await _unidade.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_ConvocacaoComOuSemSessao_PublicaSomenteQuandoMarcada(bool marcada)
    {
        ConvocacaoView convocacao = _cenario.QueEnviou(Modalidade);
        Guid banca = Guid.NewGuid();
        _convocacoes.DaInscricaoAsync(convocacao.InscricaoId, Arg.Any<CancellationToken>()).Returns([convocacao]);
        _agenda.ListarBancasDaConvocacaoEmSessoesFuturasAsync(default, default, default, default).ReturnsForAnyArgs(marcada ? [banca] : []);
        IEnumerable<object> mensagens = await ExecutarAsync(new(_cenario.ProcessoId, convocacao.InscricaoId, convocacao.Id));
        if (!marcada) mensagens.Should().BeEmpty();
        else mensagens.Should().ContainSingle().Which.Should().BeOfType<RefazerConvitesDasBancas>().Which.BancaIds.Should().Equal(banca);
    }

    private Task<IEnumerable<object>> ExecutarAsync(EncaminharConvocacaoAsBancas pedido) => new EncaminharConvocacaoAsBancasHandler(
        _agenda, TimeProvider.System).Handle(
        pedido, _processos, _convocacoes, _cenario.Servico(), _unidade, NullLogger.Instance, CancellationToken.None);
}
