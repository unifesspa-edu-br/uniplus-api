namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Recursos;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Cada item da lista traz a decisão contestada, o encaminhamento que vale, o fim do prazo que termina por último e a situação
/// no instante do relógio, sem dado de quem recorreu.
/// </summary>
public sealed class ListarJulgamentosDeRecursoDaBancaQueryHandlerTests
{
    private static readonly DateTimeOffset Fim = BancaDeTeste.Dia(5);
    private static readonly ListarJulgamentosDeRecursoDaBancaQuery Consulta =
        new(Guid.CreateVersion7(), Guid.CreateVersion7(), "chave", Guid.CreateVersion7(), 2, PaginationDirection.Next);

    private readonly IJulgamentosDeRecurso _julgamentos = Substitute.For<IJulgamentosDeRecurso>();
    private readonly IPrazoDeRecursoRepository _prazos = Substitute.For<IPrazoDeRecursoRepository>();
    private readonly Dictionary<Guid, PrazoDaDecisaoRecorrida> _prazoDasDecisoes = [];
    private readonly FakeTimeProvider _relogio = new(Fim.AddDays(-2));

    public ListarJulgamentosDeRecursoDaBancaQueryHandlerTests() =>
        _prazos.ObterPrazosDasDecisoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(_prazoDasDecisoes);

    [Theory(DisplayName = "O julgamento sem decisão aguarda até o fim do prazo e, do instante do fim em diante, está pronto")]
    [InlineData(-1, "AGUARDANDO_FIM_DO_PRAZO")]
    [InlineData(0, "PRONTO_PARA_JULGAR")]
    [InlineData(1, "PRONTO_PARA_JULGAR")]
    public async Task SemDecisao_SituacaoPeloRelogio(int ticksDepoisDoFim, string esperada)
    {
        _relogio.SetUtcNow(Fim.AddTicks(ticksDepoisDoFim));
        NaBanca(ComRecursos(Aberto(), Fim));

        (await ListarAsync()).Items.Should().ContainSingle().Which.Situacao.Codigo.Should().Be(esperada);
    }

    [Fact(DisplayName = "O julgamento decidido continua na lista, como decidido, mesmo antes do fim do prazo")]
    public async Task Decidido_ContinuaNaLista()
    {
        _relogio.SetUtcNow(Fim.AddDays(-1));
        NaBanca(JulgamentoDecididoDeTeste.Decidir(ComRecursos(Aberto(), Fim)));

        (await ListarAsync()).Items.Should().ContainSingle().Which.Situacao.Codigo.Should().Be("DECIDIDO");
    }

    [Fact(DisplayName = "Com vários recursos vale o prazo que termina por último, e o julgamento aguarda por ele")]
    public async Task VariosRecursos_ValeOMaiorPrazo()
    {
        _relogio.SetUtcNow(Fim);
        NaBanca(ComRecursos(Aberto(), Fim.AddDays(-1), Fim.AddDays(2), Fim.AddDays(1)));

        JulgamentoDeRecursoDaBancaDto item = (await ListarAsync()).Items.Should().ContainSingle().Subject;

        item.FimDoPrazoDeRecurso.Should().Be(Fim.AddDays(2));
        item.Situacao.Codigo.Should().Be("AGUARDANDO_FIM_DO_PRAZO");
    }

    [Fact(DisplayName = "O item traz a decisão contestada e o último encaminhamento")]
    public async Task Item_DecisaoEUltimoEncaminhamento()
    {
        JulgamentoDeRecurso julgamento = ComRecursos(Aberto(), Fim);
        julgamento.Encaminhar(Guid.CreateVersion7(), Guid.CreateVersion7(), null, BancaDeTeste.Dia(3)).IsSuccess.Should().BeTrue();
        NaBanca(julgamento);

        JulgamentoDeRecursoDaBancaDto item = (await ListarAsync()).Items.Should().ContainSingle().Subject;

        item.Id.Should().Be(julgamento.Id);
        item.Decisao.Should().BeEquivalentTo(ProjecaoDoRecurso.Decisao(julgamento.Contestada));
        item.EncaminhadoEm.Should().Be(BancaDeTeste.Dia(3));
    }

    [Fact(DisplayName = "A página pedida vai ao repositório, e os cursores dele voltam na resposta")]
    public async Task Pagina_RepassadaNosDoisSentidos()
    {
        (string, Guid) anterior = ("antes", Guid.CreateVersion7());
        (string, Guid) proximo = ("depois", Guid.CreateVersion7());
        NaBanca([], anterior, proximo);

        ListarJulgamentosDeRecursoDaBancaResult resultado = await ListarAsync();

        resultado.Items.Should().BeEmpty();
        resultado.Anterior.Should().Be(anterior);
        resultado.Proximo.Should().Be(proximo);
        await _julgamentos.Received(1).ListarDaBancaAsync(Consulta.ProcessoSeletivoId, Consulta.BancaId, Consulta.AfterSortKey,
            Consulta.AfterId, Consulta.Limit, Consulta.Direction, Arg.Any<CancellationToken>());
    }

    private static JulgamentoDeRecurso Aberto() => JulgamentoDeRecurso.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(),
        RecursoContraAClassificacaoDoPsr.DecisaoDaClassificacao, BancaDeTeste.Dia(0));

    private JulgamentoDeRecurso ComRecursos(JulgamentoDeRecurso julgamento, params DateTimeOffset[] fins)
    {
        foreach (DateTimeOffset fim in fins)
        {
            DecisaoContestadaNoRecurso recorrida = DecisaoRecorridaDeTeste.Do(julgamento);
            _prazoDasDecisoes[recorrida.Id] = new(fim, Guid.CreateVersion7());
            julgamento.Receber(recorrida);
        }

        julgamento.Encaminhar(Guid.CreateVersion7(), Guid.CreateVersion7(), null, BancaDeTeste.Dia(1));
        return julgamento;
    }

    private void NaBanca(params JulgamentoDeRecurso[] julgamentos) => NaBanca(julgamentos, anterior: null, proximo: null);

    private void NaBanca(JulgamentoDeRecurso[] julgamentos, (string, Guid)? anterior, (string, Guid)? proximo) =>
        _julgamentos.ListarDaBancaAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<string?>(), Arg.Any<Guid?>(), Arg.Any<int>(),
            Arg.Any<PaginationDirection>(), Arg.Any<CancellationToken>()).Returns((julgamentos, anterior, proximo));

    private Task<ListarJulgamentosDeRecursoDaBancaResult> ListarAsync() =>
        ListarJulgamentosDeRecursoDaBancaQueryHandler.Handle(Consulta, _julgamentos, _prazos, _relogio, CancellationToken.None);
}
