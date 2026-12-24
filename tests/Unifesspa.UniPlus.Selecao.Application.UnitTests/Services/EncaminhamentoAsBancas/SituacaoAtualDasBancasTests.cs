namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.EncaminhamentoAsBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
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

        SituacaoDaBancaAgora situacao = (await LerAsync(new AnaliseComBancas(null, [banca], true)))[banca.Id];

        situacao.Pronta.Should().BeTrue();
        situacao.Integrantes.Should().Equal(new("Pessoa a", FuncaoNaBanca.Presidencia), new IntegranteEmExercicio("Pessoa b", FuncaoNaBanca.Integrante));
    }

    [Fact(DisplayName = "A banca sem composição não está pronta e vem sem ninguém, sem alterar as demais")]
    public async Task Ler_BancaSemComposicao()
    {
        BancaDaAnalise completa = Completa();
        BancaDaAnalise semComposicao = Banca();

        IReadOnlyDictionary<Guid, SituacaoDaBancaAgora> situacoes = await LerAsync(new AnaliseComBancas(null, [completa, semComposicao], true));

        situacoes[semComposicao.Id].Should().BeEquivalentTo(new SituacaoDaBancaAgora(false, []));
        situacoes[completa.Id].Integrantes.Should().HaveCount(3);
    }

    [Theory(DisplayName = "Uma leitura das designações e uma da composição por lugar, quantas forem as análises e as bancas")]
    [InlineData(1, 1)]
    [InlineData(4, 10)]
    public async Task Ler_MuitasBancas_NaoAumentaAsLeituras(int analisesPorLugar, int bancasPorAnalise)
    {
        Guid?[] lugares = [null, Guid.CreateVersion7()];
        AnaliseComBancas[] analises = [.. lugares.SelectMany(etapa => Enumerable.Range(0, analisesPorLugar)
            .Select(_ => new AnaliseComBancas(etapa, [.. Enumerable.Range(0, bancasPorAnalise).Select(_ => Completa())], true)))];

        IReadOnlyDictionary<Guid, SituacaoDaBancaAgora> situacoes = await LerAsync(analises);

        situacoes.Should().HaveCount(2 * analisesPorLugar * bancasPorAnalise);
        situacoes.Values.Should().OnlyContain(static situacao => situacao.Pronta && situacao.Integrantes.Count == 3);
        _composicoes.ReceivedCalls().Should().HaveCount(lugares.Length);
        _designacoes.ReceivedCalls().Should().ContainSingle();
    }

    private Task<IReadOnlyDictionary<Guid, SituacaoDaBancaAgora>> LerAsync(params AnaliseComBancas[] analises) =>
        new SituacaoAtualDasBancas(_composicoes, _designacoes).LerAsync(_processo, _fase, analises, Agora, CancellationToken.None);

    private BancaDaAnalise Completa()
    {
        BancaDaAnalise banca = Banca();
        _lidas.Add(new(banca.Id, [Titular(banca.Id, "a", FuncaoNaBanca.Presidencia), Titular(banca.Id, "b"), Titular(banca.Id, "c")], []));
        return banca;
    }

    private static BancaDaAnalise Banca() => new(Guid.CreateVersion7(), TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista), [],
        FiltroDeModalidades.Ausente, new ComposicaoDeclarada(3, 3, 0, ExigePresidencia: true, AdmiteVice: false));

    private static DesignacaoNaBanca Titular(Guid banca, string conta, FuncaoNaBanca funcao = FuncaoNaBanca.Integrante)
    {
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(
            banca, new("emissor", conta, $"Pessoa {conta}"), TitularidadeNaBanca.Titular, funcao, Agora.AddDays(-30));
        designacao.Designar(Guid.CreateVersion7(), Guid.CreateVersion7(), new("emissor", "autora"), Agora.AddDays(-30));
        return designacao;
    }
}
