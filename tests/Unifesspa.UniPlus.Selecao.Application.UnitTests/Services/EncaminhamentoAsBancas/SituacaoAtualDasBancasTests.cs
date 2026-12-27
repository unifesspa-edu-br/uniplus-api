namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.EncaminhamentoAsBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class SituacaoAtualDasBancasTests
{
    private static readonly DateTimeOffset Agora = new(2027, 2, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly Guid _processo = Guid.CreateVersion7();
    private readonly Guid _fase = Guid.CreateVersion7();
    private readonly IComposicaoDaBancaRepository _composicoes = Substitute.For<IComposicaoDaBancaRepository>();
    private readonly IDesignacoesDeQuemAvaliaRepository _designacoes = Substitute.For<IDesignacoesDeQuemAvaliaRepository>();
    private readonly ICadastroDaBancaRepository _cadastros = Substitute.For<ICadastroDaBancaRepository>();

    private readonly List<ComposicaoDaBanca> _lidas = [];

    public SituacaoAtualDasBancasTests()
    {
        _composicoes.ListarParaLeituraAsync(_processo, _fase, Arg.Any<Guid?>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(chamada => _lidas.Where(lida => chamada.Arg<IReadOnlyCollection<Guid>>().Contains(lida.BancaId))
                .ToDictionary(static lida => lida.BancaId));
        _designacoes.ListarEmExercicioAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Agora, Arg.Any<CancellationToken>())
            .Returns(chamada => [.. _lidas.Where(lida => chamada.Arg<IReadOnlyCollection<Guid>>().Contains(lida.BancaId))
                .SelectMany(static lida => lida.Designacoes)]);
    }

    [Fact(DisplayName = "Mostra só quem as designações em exercício dizem, e a banca pronta continua pronta")]
    public async Task Ler_BancaCompleta()
    {
        BancaDaAnalise banca = Completa();
        IReadOnlyList<DesignacaoNaBanca> titulares = _lidas.Single().Designacoes;
        _designacoes.ListarEmExercicioAsync(default!, default, default).ReturnsForAnyArgs([titulares[1], titulares[0]]);

        SituacaoDaBancaAgora situacao = (await LerAsync(Analise(null, banca)))[banca.Id];

        situacao.Pronta.Should().BeTrue();
        situacao.Integrantes.Should().Equal(
            new(titulares[0].Id, "Pessoa a", FuncaoNaBanca.Presidencia),
            new IntegranteEmExercicio(titulares[1].Id, "Pessoa b", FuncaoNaBanca.Integrante));
    }

    [Fact(DisplayName = "A banca sem composição não está pronta e vem sem ninguém, sem alterar as demais")]
    public async Task Ler_BancaSemComposicao()
    {
        BancaDaAnalise completa = Completa();
        BancaDaAnalise semComposicao = Banca();

        IReadOnlyDictionary<Guid, SituacaoDaBancaAgora> situacoes = await LerAsync(Analise(null, completa, semComposicao));

        situacoes[semComposicao.Id].Should().BeEquivalentTo(new SituacaoDaBancaAgora(false, []));
        situacoes[completa.Id].Integrantes.Should().HaveCount(3);
    }

    [Fact(DisplayName = "A banca encerrada não está pronta, mesmo completa, e mostra quem está em exercício nela")]
    public async Task Ler_BancaEncerrada()
    {
        BancaDaAnalise aberta = Completa();
        BancaDaAnalise encerrada = Completa();
        _cadastros.ListarEncerradasAsync(_processo, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid> { encerrada.Id });

        IReadOnlyDictionary<Guid, SituacaoDaBancaAgora> situacoes = await LerAsync(Analise(null, aberta, encerrada));

        situacoes[aberta.Id].Pronta.Should().BeTrue();
        situacoes[encerrada.Id].Pronta.Should().BeFalse();
        situacoes[encerrada.Id].Integrantes.Should().HaveCount(3);
    }

    [Theory(DisplayName = "Uma leitura das designações, uma dos encerramentos e uma da composição por lugar, quantas forem as análises e as bancas")]
    [InlineData(1, 1)]
    [InlineData(4, 10)]
    public async Task Ler_MuitasBancas_NaoAumentaAsLeituras(int analisesPorLugar, int bancasPorAnalise)
    {
        Guid?[] lugares = [null, Guid.CreateVersion7()];
        AnaliseComBancas[] analises = [.. lugares.SelectMany(etapa => Enumerable.Range(0, analisesPorLugar)
            .Select(_ => Analise(etapa, [.. Enumerable.Range(0, bancasPorAnalise).Select(_ => Completa())])))];

        IReadOnlyDictionary<Guid, SituacaoDaBancaAgora> situacoes = await LerAsync(analises);

        situacoes.Should().HaveCount(2 * analisesPorLugar * bancasPorAnalise);
        situacoes.Values.Should().OnlyContain(static situacao => situacao.Pronta && situacao.Integrantes.Count == 3);
        _composicoes.ReceivedCalls().Should().HaveCount(lugares.Length);
        _designacoes.ReceivedCalls().Should().ContainSingle();
        _cadastros.ReceivedCalls().Should().ContainSingle();
    }

    private Task<IReadOnlyDictionary<Guid, SituacaoDaBancaAgora>> LerAsync(params AnaliseComBancas[] analises) =>
        new SituacaoAtualDasBancas(_composicoes, _designacoes, _cadastros).LerAsync(_processo, _fase, analises, Agora, CancellationToken.None);

    private static AnaliseComBancas Analise(Guid? etapa, params BancaDaAnalise[] bancas) =>
        new(etapa, bancas, AceitaFormaDeEncaminhamento: true)
        {
            NomeDaFase = "Habilitação",
            PeriodoDoCronograma = new(Agora.AddDays(-30), Agora.AddDays(30)),
        };

    private BancaDaAnalise Completa()
    {
        BancaDaAnalise banca = Banca();
        _lidas.Add(new(banca.Id, TitularesDeTeste.Tres(banca.Id, Agora), []));
        return banca;
    }

    private static BancaDaAnalise Banca() => new(Guid.CreateVersion7(), TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista), [],
        FiltroDeModalidades.Ausente, new ComposicaoDeclarada(3, 3, 0, ExigePresidencia: true, AdmiteVice: false));
}
