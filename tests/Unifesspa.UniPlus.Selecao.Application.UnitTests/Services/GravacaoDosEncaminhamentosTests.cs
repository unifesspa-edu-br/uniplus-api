namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class GravacaoDosEncaminhamentosTests
{
    private static readonly DateTimeOffset Instante = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private static readonly ChamadaDosConvocados Chamada = new(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());

    private readonly IEncaminhamentosDaConvocacaoRepository _repositorio = Substitute.For<IEncaminhamentosDaConvocacaoRepository>();
    private readonly TimeProvider _relogio = Substitute.For<TimeProvider>();
    private readonly List<(EncaminhamentoDaConvocacao Encaminhamento, AvaliacaoDaConvocacao Avaliacao)> _incluidos = [];

    public GravacaoDosEncaminhamentosTests()
    {
        _relogio.GetUtcNow().Returns(Instante, Instante.AddMinutes(1));
        _repositorio.AdicionarAsync(Arg.Do<EncaminhamentoDaConvocacao>(e => _incluidos.Add((e, null!))),
            Arg.Do<AvaliacaoDaConvocacao>(a => _incluidos[^1] = (_incluidos[^1].Encaminhamento, a)), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
    }

    [Fact]
    public async Task IncluirAsync_ConvocacoesComBancas_IncluiUmEncaminhamentoEUmaAvaliacaoPorBanca()
    {
        Guid documental = Guid.CreateVersion7();
        Guid heteroidentificacao = Guid.CreateVersion7();
        ConvocacaoComBancas ampla = ComBancas("AC", documental);
        ConvocacaoComBancas cota = ComBancas("LB_PPI", documental, heteroidentificacao);

        await new GravacaoDosEncaminhamentos(_repositorio, _relogio).IncluirAsync(Chamada, [ampla, cota], CancellationToken.None);

        _incluidos.Select(i => (i.Encaminhamento.ConvocacaoId, i.Encaminhamento.BancaId, i.Encaminhamento.ModalidadeDeOrigemCodigo)).Should().Equal(
            (ampla.Convocacao.Id, documental, "AC"), (cota.Convocacao.Id, documental, "LB_PPI"), (cota.Convocacao.Id, heteroidentificacao, "LB_PPI"));
        _incluidos.Should().OnlyContain(i => i.Avaliacao.EncaminhamentoId == i.Encaminhamento.Id && i.Encaminhamento.ChamadaId == Chamada.Id);
        _incluidos.Should().OnlyContain(i => i.Encaminhamento.EncaminhadaEm == Instante, "o conjunto inteiro tem um só instante");
    }

    [Fact]
    public async Task IncluirAsync_ConvocacaoSemBanca_NaoIncluiNada()
    {
        await new GravacaoDosEncaminhamentos(_repositorio, _relogio).IncluirAsync(Chamada, [ComBancas("AC")], CancellationToken.None);

        _incluidos.Should().BeEmpty();
    }

    [Fact]
    public async Task IncluirAsync_UmaConvocacaoInvalida_NaoIncluiNenhuma()
    {
        GravacaoDosEncaminhamentos gravacao = new(_repositorio, _relogio);
        ConvocacaoComBancas invalida = ComBancas("AC", Guid.Empty);

        await FluentActions.Awaiting(() => gravacao.IncluirAsync(Chamada, [ComBancas("AC", Guid.CreateVersion7()), invalida], CancellationToken.None))
            .Should().ThrowAsync<ArgumentException>();

        _incluidos.Should().BeEmpty();
    }

    private static ConvocacaoComBancas ComBancas(string modalidade, params Guid[] bancas) =>
        new(new(Guid.CreateVersion7(), Guid.CreateVersion7(), 1, modalidade), bancas);
}
