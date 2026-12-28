namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

public sealed class BancasRetiradasNaOrigemDaRetificacaoTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Conferir_DocumentoAplicado_UsaBancasRetiradasMesmoSemBaseReidratada(bool baseReidratada)
    {
        CenarioDoDocumentoDeRetificacaoQueRetiraBanca cenarioDoDocumento = new();
        CenarioDoCicloNovoNaConferencia cenario = cenarioDoDocumento.Ciclo;
        cenario.Processo.AplicarDocumentoDaRetificacao(PlanoDaRetificacao.DosPeriodos(new([], []))).IsSuccess.Should().BeTrue();
        RetificacaoPeloDocumento origem = Origem(cenarioDoDocumento, baseReidratada);
        cenario.Servicos.ComposicaoDasBancas.ResumirAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(new Dictionary<Guid, ResumoDaComposicaoDaBanca> { [cenarioDoDocumento.Banca.Id] = new(true, false, 0, 0) });
        InstanteDoComando instante = new(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow));
        Result<OrigemDoCongelamento> aplicada = await origem.AplicarAoProcessoAsync(ServicosDoCongelamentoDeTeste.ComProjecaoVazia().Aplicacao(), cenario.Processo, instante, CancellationToken.None);
        aplicada.IsSuccess.Should().BeTrue();
        RetificacaoPeloDocumento aplicadaComoRetificacao = (RetificacaoPeloDocumento)aplicada.Value!;
        aplicadaComoRetificacao.Documento.BancasRetiradas.Should().ContainSingle(retirada => retirada.Id == cenarioDoDocumento.Banca.Id);
        CondicoesConferidas conferidas = await new ConferenciaDasCondicoesDaRetificacao(
            cenario.Servicos.DadosDaExecucao(), cenario.Servicos.Comparacao, cenario.Servicos.Portarias())
            .ConferirAsync(cenario.Processo, aplicadaComoRetificacao, instante, CancellationToken.None);
        conferidas.Alteracoes.Should().Contain(erro => erro.Error.Code == RetificacaoErrorCodes.BancaComDesignacaoNaoSai);
    }

    private static RetificacaoPeloDocumento Origem(CenarioDoDocumentoDeRetificacaoQueRetiraBanca cenario, bool baseReidratada)
    {
        RetificacaoPeloDocumento origem = cenario.Ciclo.OrigemCom();
        BaseDaRetificacao baseDaRetificacao = baseReidratada ? origem.Base : origem.Base with { VersaoReidratada = Result<EnvelopeReidratado>.Failure(new DomainError("Envelope.Indisponivel", "Versão indisponível.")) };
        return origem with { Base = baseDaRetificacao, Documento = cenario.PrepararDocumento() };
    }
}
