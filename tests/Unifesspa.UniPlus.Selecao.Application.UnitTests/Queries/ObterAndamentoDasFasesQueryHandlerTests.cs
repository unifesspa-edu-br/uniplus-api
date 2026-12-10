namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CenarioDosProdutosPrevistos;

public sealed class ObterAndamentoDasFasesQueryHandlerTests
{
    private readonly CenarioDosProdutosPrevistos _cenario = new();
    private readonly ServicosDoCongelamentoDeTeste _servicos = new();

    [Theory]
    [InlineData(false, false, "POR_COMECAR")]
    [InlineData(true, false, "EM_ANDAMENTO")]
    [InlineData(true, true, "CONCLUIDA")]
    public async Task Consultar_ExecucaoEPeriodoDeterminamAndamento(bool iniciada, bool terminou, string codigo)
    {
        FaseCronograma fase = FaseComFim(terminou ? Agora.AddDays(-1) : Agora.AddDays(1));
        _cenario.Cronograma([fase]);
        if (iniciada)
            _servicos.LeitorDeFasesIniciadas.ObterAsync(_cenario.ProcessoId, Agora, Arg.Any<CancellationToken>())
                .Returns(new FasesIniciadas([new KeyValuePair<Guid, Guid?>(fase.TipoFaseOrigemId, null)]));
        Result<AndamentoFasesDto> resultado = await ConsultarAsync();
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Fases.Should().ContainSingle().Which.Andamento.Codigo.Should().Be(codigo);
    }

    [Fact]
    public async Task Consultar_ProcessoSemPublicacao_RecusaSemLerExecucao()
    {
        Result<AndamentoFasesDto> resultado = await ConsultarAsync();
        resultado.Error!.Code.Should().Be("Snapshot.VigenteAusente");
        await _servicos.LeitorDeFasesIniciadas.DidNotReceive().ObterAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Consultar_AposRetificacao_UsaVersaoVigente()
    {
        _cenario.Cronograma([FaseComFim(Agora.AddDays(1))]);
        VersaoConfiguracao anterior = (await _cenario.Processos.ObterVersaoVigenteAsync(_cenario.ProcessoId, Agora, CancellationToken.None))!;
        Result<Unifesspa.UniPlus.Selecao.Application.Abstractions.EnvelopeReidratado> envelope = _cenario.Codecs.Reidratar(anterior);
        DocumentoCongelado documento = new([2], Versao, "canonical-json/sha256@v1", new string('b', 64));
        VersaoConfiguracao nova = VersaoConfiguracao.Suceder(anterior, documento, Guid.CreateVersion7(), "sub", Agora);
        _cenario.Processos.ObterVersaoVigenteAsync(_cenario.ProcessoId, Agora, Arg.Any<CancellationToken>()).Returns(nova);
        _cenario.Codecs.Reidratar(nova).Returns(envelope);
        Result<AndamentoFasesDto> resultado = await ConsultarAsync();
        resultado.Value!.NumeroDaVersao.Should().Be(2);
    }

    private static FaseCronograma FaseComFim(DateTimeOffset fim)
    {
        FaseCronograma fase = Fase("PROVA", 1);
        return FaseCronograma.Reidratar(fase.Chave, fase.Id,
            OrigensDoTipoDeFaseDeTeste.Da(fase.TipoFaseOrigemId, fase.Codigo, fase.OrigemData, false, false, false, false),
            new DecisoesDeCronogramaDaFase(1, Agora.AddDays(-5), fim, fase.UnidadeResponsavel),
            new PublicacoesDaFase([], null), []);
    }

    private Task<Result<AndamentoFasesDto>> ConsultarAsync() =>
        new ObterAndamentoDasFasesQueryHandler(new ConfiguracaoVigenteDoProcesso(_cenario.Processos, _cenario.Codecs),
            _servicos.DadosDaExecucao(), new RelogioFixo(Agora)).Handle(new ObterAndamentoDasFasesQuery(_cenario.ProcessoId), CancellationToken.None);
}
