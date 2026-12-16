namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class BancasRetiradasNaOrigemDaRetificacaoTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Conferir_DocumentoAplicado_UsaBancasRetiradasMesmoSemBaseReidratada(bool baseReidratada)
    {
        CenarioDoCicloNovoNaConferencia cenario = CenarioDoCicloNovoNaConferencia.ComPreliminarAberto();
        BancaRequerida banca = BancasDeTeste.DaFase(TipoDeBanca.Entrevista);
        cenario.Processo.CronogramaFases.Single().IncluirBancas([banca]);
        cenario.Processo.AplicarDocumentoDaRetificacao(PlanoDaRetificacao.DosPeriodos(new([], []))).IsSuccess.Should().BeTrue();
        RetificacaoPeloDocumento origem = Origem(cenario, banca, baseReidratada);
        cenario.Servicos.ComposicaoDasBancas.ResumirAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(new Dictionary<Guid, ResumoDaComposicaoDaBanca> { [banca.Id] = new(true, false, 0, 0) });
        InstanteDoComando instante = new(DateTimeOffset.UtcNow, DateOnly.FromDateTime(DateTime.UtcNow));
        Result<OrigemDoCongelamento> aplicada = await origem.AplicarAoProcessoAsync(Aplicacao(), cenario.Processo, instante, CancellationToken.None);
        aplicada.IsSuccess.Should().BeTrue();
        RetificacaoPeloDocumento aplicadaComoRetificacao = (RetificacaoPeloDocumento)aplicada.Value!;
        aplicadaComoRetificacao.BancasRetiradas.Should().ContainSingle(retirada => retirada.Id == banca.Id);
        CondicoesConferidas conferidas = await new ConferenciaDasCondicoesDaRetificacao(cenario.Servicos.DadosDaExecucao(), cenario.Servicos.Comparacao)
            .ConferirAsync(cenario.Processo, aplicadaComoRetificacao, instante, CancellationToken.None);
        conferidas.Alteracoes.Should().Contain(erro => erro.Error.Code == RetificacaoErrorCodes.BancaComDesignacaoNaoSai);
    }

    private static AplicacaoDoDocumentoDaRetificacao Aplicacao()
    {
        CenarioDoRascunho cadastros = new();
        ComparacaoComAVersaoBase comparacao = new(ProjecaoVaziaDeTeste.Criar(), ServicosDoCongelamentoDeTeste.EsquemaVazio());
        return new(new LeituraDasExigenciasDaRetificacao(cadastros.CadastrosCitados), new LeituraDasInclusoesDaRetificacao(cadastros.CadastrosCitados),
            new ReinclusoesDaRetificacao(new ExigenciasEFormulariosJaPublicados(Substitute.For<IProcessoSeletivoRepository>(), Substitute.For<IRegistroCodecsEnvelope>()), comparacao), comparacao);
    }

    private static RetificacaoPeloDocumento Origem(CenarioDoCicloNovoNaConferencia cenario, BancaRequerida banca, bool baseReidratada)
    {
        RetificacaoPeloDocumento origem = cenario.OrigemCom();
        FaseCronograma fase = cenario.Processo.CronogramaFases.Single();
        JsonArray bancas = new(fase.BancasRequeridas.Where(item => item.Id != banca.Id)
            .Select(item => (JsonNode)new JsonObject { ["chave"] = item.Chave.Valor }).ToArray());
        JsonObject documento = new() { ["cronograma"] = new JsonObject { ["fases"] = new JsonArray(new JsonObject { ["chave"] = fase.Chave.Valor, ["bancasRequeridas"] = bancas }) } };
        AlteracoesDoDocumento alteracoes = new([new("/cronograma/fases", fase.Chave.Valor, "bancasRequeridas", "/cronograma/fases/0/bancasRequeridas", TipoDaAlteracao.ParteRetirada)]);
        BaseDaRetificacao baseDaRetificacao = baseReidratada ? origem.Base : origem.Base with { VersaoReidratada = Result<EnvelopeReidratado>.Failure(new DomainError("Envelope.Indisponivel", "Versão indisponível.")) };
        return origem with { Base = baseDaRetificacao, Documento = origem.Documento with { Declaracoes = DeclaracoesDoDocumentoLidas.De(documento), Alteracoes = alteracoes } };
    }
}
