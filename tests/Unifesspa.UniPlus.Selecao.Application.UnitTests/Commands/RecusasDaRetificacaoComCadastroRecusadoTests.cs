namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

public sealed class RecusasDaRetificacaoComCadastroRecusadoTests
{
    [Fact]
    public async Task Retificar_MunicipiosIndisponiveisECondicoesPendentes_RetornaErroUnico()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        processo.DefinirProvaPresencial(true, [new("1504208", "PA")], 100).IsSuccess.Should().BeTrue();
        processo.DefinirItens([DadoColetadoDeTeste.Coletando("CIDADE_DE_PROVA", 0).DoTipo(TipoDeCampo.EscolhaUnica)
            .ComObrigatoriedade(Obrigatoriedade.Sempre).ComOrigem(OrigemValoresColeta.MunicipiosDaProvaPresencial).Construir()]).IsSuccess.Should().BeTrue();
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, PublicarComMunicipio(processo));
        cenario.ComPreliminarPublicadoEDefinitivoPendente();
        cenario.ComUnidadesVivas();
        cenario.Servicos.Geo.ConferirMunicipioAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Result<string>.Failure(new DomainError(ConferenciaEnderecoGeoErrorCodes.GeoIndisponivel, "Geo indisponível")));
        (Result resposta, _) = await cenario.Servicos.RetificarAsync(Comando(processo.Id));
        resposta.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(ConferenciaEnderecoGeoErrorCodes.GeoIndisponivel);
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    private static VersaoConfiguracao PublicarComMunicipio(ProcessoSeletivo processo)
    {
        MunicipiosConferidosNoGeo municipios = MunicipiosConferidosNoGeo.De(new Dictionary<string, ResultadoDoMunicipioNoGeo>
        { ["1504208"] = ResultadoDoMunicipioNoGeo.Conferido("Marabá") });
        return Publicar(processo, cadastros: CadastrosDeTeste.Para(processo).ComMunicipios(municipios));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retificar_CondicoesPendentesComOuSemCadastroRecusado_AcumulaNaOrdem(bool unidadeExcluida)
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, Publicar(processo, EnvelopeCongeladoDeTeste.EnvelopeComAnexos(repetidos: true)));
        cenario.ComPreliminarPublicadoJuntoDoCronogramaDoProcesso();
        if (unidadeExcluida) cenario.ComUnidadesVivas();
        (Result resposta, IEnumerable<object> eventos) = await RetificarCondicoesAsync(cenario);
        (string?, string)[] condicoes = CondicoesEsperadas();
        resposta.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(unidadeExcluida
            ? [("/cronograma/fases/0/unidadeResponsavelCodigo", "FaseCronograma.UnidadeResponsavelNaoEncontrada"), .. condicoes] : condicoes);
        resposta.Error!.Code.Should().Be(unidadeExcluida ? "FaseCronograma.UnidadeResponsavelNaoEncontrada" : AtoDoProcessoErrorCodes.AnexoNomeRepetido);
        eventos.Should().BeEmpty();
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    private static Task<(Result Resposta, IEnumerable<object> Eventos)> RetificarCondicoesAsync(CenarioDeRetificacaoPublicada cenario)
    {
        const string documento = """{"cronograma":{"fases":[{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-20T00:00:00Z"}]},"classificacao":{"regra":"outra"}}""";
        const string baseDocumento = """{"cronograma":{"fases":[{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-31T00:00:00Z"}]}}""";
        RetificarProcessoSeletivoCommand comando = Comando(cenario.Processo.Id) with
        {
            Configuracao = documento,
            Edital = new("001/2026-R1", Agora, Agora.AddDays(1), Guid.NewGuid(), null),
            CiclosNovos = [new("prova", null, "RESULTADO_PROVA", "DEFINITIVO")]
        };
        return cenario.Servicos.RetificarAsync(comando, EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave(), (JsonObject)JsonNode.Parse(baseDocumento)!);
    }

    private static (string?, string)[] CondicoesEsperadas() =>
    [
        ("anexos", AtoDoProcessoErrorCodes.AnexoNomeRepetido),
        ("periodoInscricaoInicio", "ProcessoSeletivo.PeriodoInscricaoNaoInformavel"),
        ("periodoInscricaoFim", "ProcessoSeletivo.PeriodoInscricaoNaoInformavel"),
        ("/cronograma/fases/0/fim", RetificacaoErrorCodes.TerminoDaInscricaoAntecipado),
        ("/cronograma/fases", ProcessoSeletivoErrorCodes.RetificacaoDesfazCicloRecursalAberto),
        ("ciclosNovos[0]", RetificacaoErrorCodes.CicloNovoDeItemSemPreliminarAberto),
        ("/classificacao", RetificacaoErrorCodes.AlteracaoAindaNaoAceita),
    ];

    [Fact]
    public async Task Retificar_CadastroRecusadoEPrazoEmEncerramento_AcumulaNaOrdem()
    {
        CenarioDoPrazoEmEncerramentoNaConferencia cenario = CenarioDoPrazoEmEncerramentoNaConferencia.ComPrazoVencidoAEncerrar(5);
        (Result resposta, IEnumerable<object> eventos) = await cenario.RetificarComCadastroRecusadoAsync();
        resposta.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("/cronograma/fases/0/unidadeResponsavelCodigo", "FaseCronograma.UnidadeResponsavelNaoEncontrada"),
            ("/cronograma/fases/1/unidadeResponsavelCodigo", "FaseCronograma.UnidadeResponsavelNaoEncontrada"),
            ("/cronograma/fases/0/fim", RetificacaoErrorCodes.ProrrogacaoComFasePosteriorIniciada),
            ("/cronograma/fases/0/fim", RetificacaoErrorCodes.PrazoVencidoAindaEmEncerramento));
        eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Retificar_FusoAusenteECondicoesPendentes_RetornaErroUnico()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, Publicar(processo));
        cenario.ComPreliminarPublicadoEDefinitivoPendente();
        cenario.ComUnidadesVivas();
        cenario.Servicos.ComFusoDaConferencia(new ResolvedorFusoIndisponivelDeTeste());
        (Result resposta, _) = await cenario.Servicos.RetificarAsync(Comando(processo.Id));
        resposta.Errors.Should().ContainSingle().Which.Error.Code.Should().Be("ProcessoSeletivo.FusoInstitucionalNaoReconhecido");
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_CodecIlegivelEAnexosHerdadosRepetidos_AcumulaRecusas()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, Publicar(processo, EnvelopeCongeladoDeTeste.EnvelopeComAnexos(repetidos: true)));
        cenario.Servicos.Codecs.Reidratar(Arg.Any<VersaoConfiguracao>()).Returns(Result<EnvelopeReidratado>.Failure(new DomainError("EnvelopeCodec.VersaoDesconhecida", "Codec desconhecido.")));
        (Result resposta, _) = await cenario.RetificarAsync();
        resposta.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            (null, "EnvelopeCodec.VersaoDesconhecida"), ("anexos", AtoDoProcessoErrorCodes.AnexoNomeRepetido));
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_CadastroRecusadoEBlocoDeAnexosIlegivel_RecusaSomenteCadastro()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        JsonNode envelope = JsonNode.Parse(EnvelopeCongeladoDeTeste.SemAnexos())!;
        envelope["hashesEdital"]!["anexos"] = "ilegível";
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, Publicar(processo, Encoding.UTF8.GetBytes(envelope.ToJsonString())));
        cenario.ComUnidadesVivas();
        (Result resposta, _) = await cenario.RetificarAsync();
        resposta.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("/cronograma/fases/0/unidadeResponsavelCodigo", "FaseCronograma.UnidadeResponsavelNaoEncontrada"));
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_CadastroRecusadoEExigenciaDeFaseConcluida_AcumulaRecusas()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar();
        cenario.ConcluirFase();
        cenario.Servicos.ComUnidades(ResolvedorDeUnidadeDeTeste.Com());
        JsonObject enviado = (JsonObject)cenario.Documento.DeepClone();
        enviado["documentosExigidos"]!["exigencias"]![0]!["obrigatorio"] = false;
        Result resposta = await cenario.RetificarAsync(enviado);
        resposta.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("/cronograma/fases/0/unidadeResponsavelCodigo", "FaseCronograma.UnidadeResponsavelNaoEncontrada"),
            ("/documentosExigidos/exigencias/0/obrigatorio", RetificacaoErrorCodes.AlteracaoAindaNaoAceita),
            ("/documentosExigidos/exigencias/0/obrigatorio", RetificacaoErrorCodes.FaseConcluidaAlterada));
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_CodecIlegivelEAlteracaoNaoAceita_RecusaSemLerExecucao()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        cenario.Servicos.Codecs.Reidratar(Arg.Any<VersaoConfiguracao>()).Returns(Result<EnvelopeReidratado>.Failure(new DomainError("EnvelopeCodec.VersaoDesconhecida", "Codec desconhecido.")));
        RetificarProcessoSeletivoCommand comando = Comando(cenario.Processo.Id) with { Configuracao = "{\"classificacao\":{\"regra\":\"outra\"}}", CiclosNovos = [] };
        (Result resposta, _) = await cenario.Servicos.RetificarAsync(comando);
        resposta.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            (null, "EnvelopeCodec.VersaoDesconhecida"), ("/classificacao", RetificacaoErrorCodes.AlteracaoAindaNaoAceita));
        await cenario.Servicos.Atos.DidNotReceiveWithAnyArgs().ListarDoProcessoAsync(default, default);
        await cenario.Servicos.LeitorDeFasesIniciadas.DidNotReceiveWithAnyArgs().ObterAsync(default, default, default);
    }

    private static RetificarProcessoSeletivoCommand Comando(Guid processoId) => new(processoId, PrecondicaoIfMatch.Curinga,
        ConfiguracaoDeTeste.SemMudancas, "Correção do prazo",
        new EditalDeclarado("001/2026-R1", null, null, Guid.NewGuid(), null), NovoAto(),
        [new CicloNovoNoPedido("fase", null, "RESULTADO_PROVA", "DEFINITIVO")]);
}
