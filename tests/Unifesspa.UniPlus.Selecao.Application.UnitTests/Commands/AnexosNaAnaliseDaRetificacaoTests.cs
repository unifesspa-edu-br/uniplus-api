namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.AnexosDoEdital;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.DublesDoCongelamentoDeTeste;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.EnvelopeCongeladoDeTeste;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

public sealed class AnexosNaAnaliseDaRetificacaoTests
{
    private const string NaoInformavel = "ProcessoSeletivo.PeriodoInscricaoNaoInformavel";
    private const string UnidadeExcluida = "FaseCronograma.UnidadeResponsavelNaoEncontrada";
    private const string DocumentoDasCondicoes = """{"cronograma":{"fases":[{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-20T00:00:00Z"}]},"classificacao":{"regra":"outra"}}""";
    private const string BaseDasCondicoes = """{"cronograma":{"fases":[{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-31T00:00:00Z"}]}}""";

    [Fact]
    public async Task Analisar_SemEditalComHerdadosRepetidos_NaoLeAnexosNemRecusa()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComHerdados(repetidos: true);
        Result<AnaliseDaRetificacaoDto> analise = await AnalisarAsync(cenario, Comando(cenario.Processo.Id), edital: null);
        analise.IsSuccess.Should().BeTrue(analise.Error?.Message);
        analise.Value!.Errors.Should().BeEmpty();
        await cenario.Servicos.Documentos.DidNotReceiveWithAnyArgs().ListarDoProcessoAsync(default, default!, default);
        await AfirmarDescarteAsync(cenario.Servicos);
    }

    [Fact]
    public async Task Analisar_NomeRepetidoEmDocumentosDiferentes_RecusaOSegundoNome()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        DocumentoAPublicar[] documentos = AnexosConfirmados(cenario.Processo.Id, 2);
        cenario.Servicos.ComDocumentos(RepositorioDeDocumento(cenario.Processo.Id, documentos));
        AnexoSolicitadoDoEdital[] anexos = [new(documentos[0].Id, "Quadro de vagas"), new(documentos[1].Id, "Quadro de vagas")];
        await ConferirAnaliseAsync(cenario, Comando(cenario.Processo.Id, anexos), [("anexos[1].nome", AtoDoProcessoErrorCodes.AnexoNomeRepetido)]);
    }

    [Fact]
    public async Task Analisar_NomesQueSoDiferemNaExtensaoEOuNosEspacos_RecusaOSegundoNome()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        DocumentoAPublicar[] documentos = AnexosConfirmados(cenario.Processo.Id, 2);
        cenario.Servicos.ComDocumentos(RepositorioDeDocumento(cenario.Processo.Id, documentos));
        AnexoSolicitadoDoEdital[] anexos = [new(documentos[0].Id, "quadro"), new(documentos[1].Id, " quadro.pdf ")];
        await ConferirAnaliseAsync(cenario, Comando(cenario.Processo.Id, anexos), [("anexos[1].nome", AtoDoProcessoErrorCodes.AnexoNomeRepetido)]);
    }

    [Fact]
    public async Task Analisar_ListaNulaComHerdadosRepetidos_RecusaAHeranca()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComHerdados(repetidos: true);
        await ConferirAnaliseAsync(cenario, Comando(cenario.Processo.Id, anexos: null), [("anexos", AtoDoProcessoErrorCodes.AnexoNomeRepetido)]);
    }

    [Fact]
    public async Task Analisar_ListaNulaComHerdadosValidos_AceitaAHeranca()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComHerdados(repetidos: false);
        await ConferirAnaliseAsync(cenario, Comando(cenario.Processo.Id, anexos: null), []);
    }

    [Fact]
    public async Task Analisar_ListaVaziaComHerdadosRepetidos_AceitaARetirada()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComHerdados(repetidos: true);
        await ConferirAnaliseAsync(cenario, Comando(cenario.Processo.Id, anexos: []), []);
    }

    [Fact]
    public async Task Analisar_HerdadosRepetidosEPeriodoInformado_RecusaAnexosEPeriodo()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComHerdados(repetidos: true);
        await ConferirAnaliseAsync(cenario, Comando(cenario.Processo.Id, anexos: null, Agora, Agora.AddDays(1)),
            [("anexos", AtoDoProcessoErrorCodes.AnexoNomeRepetido), ("periodoInscricaoInicio", NaoInformavel), ("periodoInscricaoFim", NaoInformavel)]);
    }

    [Fact]
    public async Task Analisar_UnidadeExcluidaComAnexosEPeriodo_AcumulaAsRecusasNaOrdem()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComHerdados(repetidos: true);
        cenario.ComPreliminarPublicadoJuntoDoCronogramaDoProcesso();
        cenario.ComUnidadesVivas();
        RetificarProcessoSeletivoCommand comando = Comando(cenario.Processo.Id, null, Agora, Agora.AddDays(1),
            [new("prova", null, "RESULTADO_PROVA", "DEFINITIVO")], DocumentoDasCondicoes);
        await ConferirAnaliseAsync(cenario, comando, [("/cronograma/fases/0/unidadeResponsavelCodigo", UnidadeExcluida), .. CondicoesEsperadas()],
            EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave(), BaseDasCondicoes);
    }

    [Fact]
    public async Task Analisar_TipoDoAtoRecusadoComHerdadosRepetidos_AcumulaNaOrdem()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComHerdados(repetidos: true);
        cenario.Servicos.TiposDeAto.ObterVigenteAsync("EDITAL_ABERTURA", Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<TipoAtoPublicadoView?>(null));
        await ConferirAnaliseAsync(cenario, Comando(cenario.Processo.Id, anexos: null),
            [("ato.tipoAtoCodigo", ProcessoSeletivoErrorCodes.TipoDeAtoSemVersaoVigente), ("anexos", AtoDoProcessoErrorCodes.AnexoNomeRepetido)]);
    }

    [Fact]
    public async Task Analisar_AnexoSemDocumentoENomesRepetidos_RecusaAusenciaENome()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        DocumentoAPublicar[] documentos = AnexosConfirmados(cenario.Processo.Id, 2);
        cenario.Servicos.ComDocumentos(RepositorioDeDocumento(cenario.Processo.Id, documentos));
        AnexoSolicitadoDoEdital[] anexos = [new(null, "Primeiro"), new(documentos[0].Id, "Quadro de vagas"), new(documentos[1].Id, "Quadro de vagas")];
        await ConferirAnaliseAsync(cenario, Comando(cenario.Processo.Id, anexos),
            [("anexos[0].documentoId", CodigosDeValidacao.Obrigatorio), ("anexos[2].nome", AtoDoProcessoErrorCodes.AnexoNomeRepetido)]);
    }

    [Fact]
    public async Task Analisar_DocumentoDeOutroProcesso_RecusaODocumento()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        cenario.Servicos.ComDocumentos(RepositorioDeDocumento(cenario.Processo.Id));
        AnexoSolicitadoDoEdital[] anexos = [new(Guid.CreateVersion7(), "Quadro")];
        await ConferirAnaliseAsync(cenario, Comando(cenario.Processo.Id, anexos), [("anexos[0].documentoId", AnexoDoEditalErrorCodes.NaoEncontrado)]);
    }

    [Fact]
    public async Task Analisar_UnidadeExcluidaEBlocoDeAnexosIlegivel_RecusaSomenteAUnidade()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComBlocoDeAnexosIlegivel();
        cenario.ComUnidadesVivas();
        await ConferirAnaliseAsync(cenario, Comando(cenario.Processo.Id, anexos: null), [("/cronograma/fases/0/unidadeResponsavelCodigo", UnidadeExcluida)]);
    }

    [Fact]
    public async Task Analisar_FusoAusenteComHerdadosRepetidos_InterrompeSemAnexos()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioComHerdados(repetidos: true);
        cenario.Servicos.ComFusoDaConferencia(new ResolvedorFusoIndisponivelDeTeste());
        await ConferirInterrupcaoAsync(cenario, "ProcessoSeletivo.FusoInstitucionalNaoReconhecido");
    }

    [Fact]
    public async Task Analisar_GeoIndisponivelComHerdadosRepetidos_InterrompeSemAnexos()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        processo.DefinirProvaPresencial(true, [new("1504208", "PA")], 100).IsSuccess.Should().BeTrue();
        processo.DefinirItens([DadoColetadoDeTeste.Coletando("CIDADE_DE_PROVA", 0).DoTipo(TipoDeCampo.EscolhaUnica)
            .ComObrigatoriedade(Obrigatoriedade.Sempre).ComOrigem(OrigemValoresColeta.MunicipiosDaProvaPresencial).Construir()]).IsSuccess.Should().BeTrue();
        MunicipiosConferidosNoGeo municipios = MunicipiosConferidosNoGeo.De(new Dictionary<string, ResultadoDoMunicipioNoGeo>
        { ["1504208"] = ResultadoDoMunicipioNoGeo.Conferido("Marabá") });
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo,
            Publicar(processo, EnvelopeComAnexos(repetidos: true), CadastrosDeTeste.Para(processo).ComMunicipios(municipios)));
        cenario.Servicos.Geo.ConferirMunicipioAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Result<string>.Failure(new DomainError(ConferenciaEnderecoGeoErrorCodes.GeoIndisponivel, "Geo indisponível")));
        await ConferirInterrupcaoAsync(cenario, ConferenciaEnderecoGeoErrorCodes.GeoIndisponivel);
    }

    [Fact]
    public async Task Analisar_FormaRecusadaComAnexosRepetidos_NaoLeProcessoNemAnexos()
    {
        ServicosDoCongelamentoDeTeste servicos = new();
        AnalisarRetificacaoQuery consulta = Consulta(default(JsonElement)) with
        { Edital = new EditalDaAnalise([new(Guid.CreateVersion7(), "Quadro"), new(Guid.CreateVersion7(), "Quadro")]) };
        Result<AnaliseDaRetificacaoDto> analise = await Criar(servicos).AnalisarAsync(consulta, CancellationToken.None);
        analise.Value!.Errors.Should().NotBeEmpty();
        analise.Value.PartesAlteradas.Should().BeEmpty();
        await servicos.Repositorio.DidNotReceiveWithAnyArgs().ObterComConfiguracaoAsync(default, default);
        await servicos.Documentos.DidNotReceiveWithAnyArgs().ListarDoProcessoAsync(default, default!, default);
        await AfirmarDescarteAsync(servicos);
    }

    [Fact]
    public async Task Analisar_AplicacaoDoDocumentoRecusada_DevolveIgualAoEnvioSemRecusaDeAnexo()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar(chaves: [CenarioDasExigenciasNaRetificacao.ChaveDaPublicada]);
        JsonObject enviado = (JsonObject)cenario.Documento.DeepClone();
        CenarioDasExigenciasNaRetificacao.IncluirSemArquivoDeclarado(enviado, 1, "nova", "LAUDO_MEDICO");
        AnexoSolicitadoDoEdital[] anexos = ComAnexosRepetidosEAplicacaoRecusada(cenario);
        EditalDeclarado edital = new("001/2026-R1", null, null, Guid.CreateVersion7(), anexos);
        Result envio = await cenario.RetificarAsync(enviado, edital);
        RetificarProcessoSeletivoCommand comando = ComandoDasExigencias(cenario.Processo.Id, enviado.ToJsonString(), edital);
        Result<AnaliseDaRetificacaoDto> analise = await AnalisarAsync(cenario.Servicos, cenario.Processo, comando, anexos);
        envio.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(((string?)null, "EnvelopeCodec.VersaoDesconhecida"));
        analise.Value!.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(envio.Errors.Select(static erro => (erro.Field, erro.Error.Code)));
        await AfirmarDescarteAsync(cenario.Servicos);
    }

    [Fact]
    public async Task Analisar_AnexosValidos_DescartaAlteracoesENaoGrava()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        DocumentoAPublicar[] documentos = AnexosConfirmados(cenario.Processo.Id, 1);
        cenario.Servicos.ComDocumentos(RepositorioDeDocumento(cenario.Processo.Id, documentos));
        await ConferirAnaliseAsync(cenario, Comando(cenario.Processo.Id, [new(documentos[0].Id, "Quadro")]), []);
    }

    private static async Task ConferirAnaliseAsync(CenarioDeRetificacaoPublicada cenario, RetificarProcessoSeletivoCommand comando,
        (string?, string)[] esperadas, IEsquemaDoDocumentoDaConfiguracao? esquema = null, string? baseDocumento = null)
    {
        Result envio = await EnviarAsync(cenario, comando, esquema, baseDocumento);
        Result<AnaliseDaRetificacaoDto> analise = await AnalisarAsync(cenario, comando,
            new EditalDaAnalise(comando.Edital.Anexos), esquema, baseDocumento);
        envio.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(esperadas);
        analise.Value!.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(esperadas);
        analise.Value.Errors.Select(static erro => (erro.Field, erro.Error.Code))
            .Should().Equal(envio.Errors.Select(static erro => (erro.Field, erro.Error.Code)));
        await AfirmarDescarteAsync(cenario.Servicos);
    }

    private static async Task ConferirInterrupcaoAsync(CenarioDeRetificacaoPublicada cenario, string codigo)
    {
        Result envio = await EnviarAsync(cenario, Comando(cenario.Processo.Id), null, null);
        Result<AnaliseDaRetificacaoDto> analise = await AnalisarAsync(cenario, Comando(cenario.Processo.Id), new EditalDaAnalise(null));
        envio.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(codigo);
        analise.IsFailure.Should().BeTrue();
        analise.Errors.Select(static erro => (erro.Field, erro.Error.Code))
            .Should().Equal(envio.Errors.Select(static erro => (erro.Field, erro.Error.Code)));
        await AfirmarDescarteAsync(cenario.Servicos);
    }

    private static async Task<Result> EnviarAsync(CenarioDeRetificacaoPublicada cenario, RetificarProcessoSeletivoCommand comando,
        IEsquemaDoDocumentoDaConfiguracao? esquema, string? baseDocumento)
    {
        if (esquema is null)
        {
            (Result envio, _) = await cenario.Servicos.RetificarAsync(comando);
            return envio;
        }
        (Result comEsquema, _) = await cenario.Servicos.RetificarAsync(comando, esquema, (JsonObject)JsonNode.Parse(baseDocumento ?? "{}")!);
        return comEsquema;
    }

    private static async Task<Result<AnaliseDaRetificacaoDto>> AnalisarAsync(CenarioDeRetificacaoPublicada cenario,
        RetificarProcessoSeletivoCommand comando, EditalDaAnalise? edital, IEsquemaDoDocumentoDaConfiguracao? esquema = null, string? baseDocumento = null)
    {
        ServicosDoCongelamentoDeTeste servicos = cenario.Servicos;
        IProjecaoDaVersaoPublicada projecao = Substitute.For<IProjecaoDaVersaoPublicada>();
        projecao.Projetar(Arg.Any<VersaoPublicada>()).Returns(Result<JsonObject>.Success((JsonObject)JsonNode.Parse(baseDocumento ?? "{}")!));
        servicos.Comparacao = new(projecao, esquema ?? ServicosDoCongelamentoDeTeste.EsquemaVazio());
        servicos.Repositorio.ObterComConfiguracaoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns(cenario.Processo);
        LimparChamadas(servicos);
        return await Criar(servicos, esquema).AnalisarAsync(Consulta(comando) with { Edital = edital }, CancellationToken.None);
    }

    private static async Task<Result<AnaliseDaRetificacaoDto>> AnalisarAsync(ServicosDoCongelamentoDeTeste servicos, ProcessoSeletivo processo,
        RetificarProcessoSeletivoCommand comando, IReadOnlyList<AnexoSolicitadoDoEdital> anexos)
    {
        servicos.Repositorio.ObterComConfiguracaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        LimparChamadas(servicos);
        return await Criar(servicos, new EsquemaDoDocumentoDaConfiguracao()).AnalisarAsync(
            Consulta(comando) with { Edital = new EditalDaAnalise(anexos) }, CancellationToken.None);
    }

    private static async Task AfirmarDescarteAsync(ServicosDoCongelamentoDeTeste servicos)
    {
        servicos.UnitOfWork.Received(1).DescartarAlteracoesNaoSalvas();
        await servicos.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync();
        await servicos.MotivosEscolhidos.DidNotReceiveWithAnyArgs().AdicionarAsync(default!);
        await servicos.NadaFoiGravadoAsync();
    }

    private static void LimparChamadas(ServicosDoCongelamentoDeTeste servicos)
    {
        servicos.UnitOfWork.ClearReceivedCalls();
        servicos.MotivosEscolhidos.ClearReceivedCalls();
        servicos.Canonicalizer.ClearReceivedCalls();
        servicos.Repositorio.ClearReceivedCalls();
        servicos.Atos.ClearReceivedCalls();
    }

    private static CenarioDeRetificacaoPublicada CenarioComHerdados(bool repetidos)
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        return CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, Publicar(processo, EnvelopeComAnexos(repetidos)));
    }

    private static CenarioDeRetificacaoPublicada CenarioComBlocoDeAnexosIlegivel()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        JsonNode envelope = JsonNode.Parse(SemAnexos())!;
        envelope["hashesEdital"]!["anexos"] = "ilegível";
        return CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, Publicar(processo, Encoding.UTF8.GetBytes(envelope.ToJsonString())));
    }

    private static AnexoSolicitadoDoEdital[] ComAnexosRepetidosEAplicacaoRecusada(CenarioDasExigenciasNaRetificacao cenario)
    {
        DocumentoAPublicar[] documentos = AnexosConfirmados(cenario.Processo.Id, 2);
        cenario.Servicos.ComDocumentos(RepositorioDeDocumento(cenario.Processo.Id, documentos));
        cenario.Servicos.Codecs.Reidratar(Arg.Any<VersaoConfiguracao>())
            .Returns(Result<EnvelopeReidratado>.Failure(new DomainError("EnvelopeCodec.VersaoDesconhecida", "Codec desconhecido.")));
        return [new(documentos[0].Id, "Quadro"), new(documentos[1].Id, "Quadro")];
    }

    private static DocumentoAPublicar[] AnexosConfirmados(Guid processoId, int quantidade) =>
        [.. Enumerable.Range(0, quantidade).Select(i => AnexoConfirmado(processoId, $"anexo-{i}.pdf"))];

    private static (string?, string)[] CondicoesEsperadas() =>
    [
        ("anexos", AtoDoProcessoErrorCodes.AnexoNomeRepetido),
        ("periodoInscricaoInicio", NaoInformavel),
        ("periodoInscricaoFim", NaoInformavel),
        ("/cronograma/fases/0/fim", RetificacaoErrorCodes.TerminoDaInscricaoAntecipado),
        ("/cronograma/fases", ProcessoSeletivoErrorCodes.RetificacaoDesfazCicloRecursalAberto),
        ("ciclosNovos[0]", RetificacaoErrorCodes.CicloNovoDeItemSemPreliminarAberto),
        ("/classificacao", RetificacaoErrorCodes.AlteracaoAindaNaoAceita),
    ];

    private static RetificarProcessoSeletivoCommand Comando(Guid id, IReadOnlyList<AnexoSolicitadoDoEdital>? anexos = null,
        DateTimeOffset? inicio = null, DateTimeOffset? fim = null, IReadOnlyList<CicloNovoNoPedido?>? ciclos = null, string? documento = null) =>
        new(id, PrecondicaoIfMatch.Curinga, documento ?? ConfiguracaoDeTeste.SemMudancas, "Correção do prazo",
            new EditalDeclarado("001/2026-R1", inicio, fim, Guid.CreateVersion7(), anexos), NovoAto(), ciclos);

    private static RetificarProcessoSeletivoCommand ComandoDasExigencias(Guid id, string documento, EditalDeclarado edital) =>
        new(id, PrecondicaoIfMatch.Curinga, documento, "Ajuste das exigências", edital, NovoAto());

    private static AnalisarRetificacaoQuery Consulta(RetificarProcessoSeletivoCommand comando) =>
        new(comando.ProcessoSeletivoId, comando.Precondicao, JsonSerializer.Deserialize<JsonElement>(comando.Configuracao!),
            comando.CiclosNovos, comando.Edital.PeriodoInscricaoInicio, comando.Edital.PeriodoInscricaoFim, comando.Ato!.TipoAtoCodigo);

    private static AnalisarRetificacaoQuery Consulta(JsonElement documento) =>
        new(Guid.NewGuid(), PrecondicaoIfMatch.Curinga, documento, null, null, null, null);

    private static AnaliseDaRetificacao Criar(ServicosDoCongelamentoDeTeste servicos, IEsquemaDoDocumentoDaConfiguracao? esquema = null)
    {
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        verificador.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
        ConferenciaDaAnaliseDaRetificacao conferencia = new(servicos.Comparacao, servicos.LeituraDoInstante(), servicos.AtoEDocumento(), servicos.Repositorio, servicos.Aplicacao(), servicos.Conferencia(), servicos.AssinantesDasFasesNaAnalise());
        return new(servicos.Repositorio, verificador, servicos.UnitOfWork, servicos.LeituraDoPedido(esquema ?? ServicosDoCongelamentoDeTeste.EsquemaVazio()), servicos.LeituraDaBase(), conferencia);
    }
}
