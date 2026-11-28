namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A leitura da configuração do documento, do JSON à configuração montada pelo domínio: cada código distinto é lido uma vez em seu
/// cadastro, em qualquer parte que o cite, e todos os cadastros são lidos no mesmo instante.
/// </summary>
public sealed class LeituraDaConfiguracaoDoDocumentoTests
{
    private const string Documento = """
        {
          "identificacao": { "nome": "Processo de Teste", "tipoProcessoCodigo": "SISU", "unidadeAdministradoraCodigo": "CEPS", "origemCandidatos": "IMPORTACAO_EXTERNA", "localidadeCodigoIbge": "1504208" },
          "cronograma": { "fases": [
            { "chave": "inscricao", "tipoFaseCodigo": "INSCRICAO", "unidadeResponsavelCodigo": "CEPS" },
            { "chave": "recurso", "tipoFaseCodigo": "RECURSO", "unidadeResponsavelCodigo": "CEPS" },
            { "chave": "fase_recurso_externo", "tipoFaseCodigo": "RECURSO", "unidadeResponsavelCodigo": "CGA" }
          ] }
        }
        """;

    private readonly IUnidadeReader _unidades = Substitute.For<IUnidadeReader>();
    private readonly IConferenciaEnderecoGeo _geo = Substitute.For<IConferenciaEnderecoGeo>();
    private readonly ITipoProcessoReader _tiposDeProcesso = Substitute.For<ITipoProcessoReader>();
    private readonly IFaseCanonicaReader _fasesCanonicas = Substitute.For<IFaseCanonicaReader>();
    private readonly ITipoBancaReader _tiposDeBanca = Substitute.For<ITipoBancaReader>();
    private readonly ICategoriaDocumentoReader _categorias = Substitute.For<ICategoriaDocumentoReader>();
    private readonly ITipoEtapaReader _tiposDeEtapa = Substitute.For<ITipoEtapaReader>();
    private readonly ITipoDocumentoReader _tiposDeDocumento = Substitute.For<ITipoDocumentoReader>();
    private readonly IModeloDeDocumentoRepository _modelos = Substitute.For<IModeloDeDocumentoRepository>();
    private readonly Guid _dono = Guid.CreateVersion7();
    private readonly TimeProvider _relogio = Substitute.For<TimeProvider>();
    private readonly LeituraDaConfiguracaoDoDocumento _leitura;

    public LeituraDaConfiguracaoDoDocumentoTests()
    {
        ITipoAtoPublicadoReader tiposDeAto = Substitute.For<ITipoAtoPublicadoReader>();
        tiposDeAto.ListarVigentesAsync(default!, default, default).ReturnsForAnyArgs([]);
        _unidades.ListarPorCodigosAsync(default!, default).ReturnsForAnyArgs([Unidade("CEPS")]);
        _tiposDeProcesso.ObterAtivoPorCodigoAsync("SISU", Arg.Any<CancellationToken>()).Returns(new TipoProcessoView(Guid.CreateVersion7(), "SISU", "Sistema de Seleção", null));
        _fasesCanonicas.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs([Fase("INSCRICAO"), Fase("RECURSO")]);
        _geo.ConferirMunicipioAsync("1504208", "PA", Arg.Any<CancellationToken>()).Returns(Result<string>.Success("Marabá"));
        SemOutrosItensNosCadastros();
        _leitura = NovaLeitura(tiposDeAto);
    }

    private void SemOutrosItensNosCadastros()
    {
        _tiposDeBanca.ListarVivosPorCodigosAsync(default!, default).ReturnsForAnyArgs([]);
        _categorias.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs([]);
        _tiposDeEtapa.ListarAtivosPorCodigosAsync(default!, default).ReturnsForAnyArgs([]);
        _tiposDeDocumento.ListarVivosPorCodigosAsync(default!, default).ReturnsForAnyArgs([]);
        _relogio.GetUtcNow().Returns(new DateTimeOffset(2026, 11, 17, 12, 0, 0, TimeSpan.Zero));
    }

    private LeituraDaConfiguracaoDoDocumento NovaLeitura(ITipoAtoPublicadoReader tiposDeAto) => new(
        new(
            _unidades,
            _geo,
            new(Substitute.For<IRegraCatalogoReader>(), tiposDeAto, new(Substitute.For<IFatoCandidatoReader>()), new(Substitute.For<ITermoConsentimentoReader>())),
            new(_tiposDeProcesso, _fasesCanonicas, _tiposDeBanca, _categorias, _tiposDeEtapa, Substitute.For<IPesoAreaEnemReader>(), _tiposDeDocumento),
            CadastrosDasVagasSemDados(),
            new(Substitute.For<IMotivoDeDecisaoRepository>()),
            new(_relogio, new ResolvedorFusoDeTeste())),
        new(_modelos),
        Options.Create(new ProvaPresencialOptions { LimiteDeMunicipios = 100 }));

    private static LeituraDosCadastrosDasVagasCitados CadastrosDasVagasSemDados() => new(
        Substitute.For<IOfertaCursoReader>(),
        Substitute.For<IModalidadeReader>(),
        Substitute.For<IReferenciaReservaDemograficaReader>(),
        Substitute.For<ICondicaoAtendimentoReader>(),
        Substitute.For<IRecursoAcessibilidadeReader>(),
        Substitute.For<ITipoDeficienciaReader>(),
        Substitute.For<IBaseLegalDoFadaReader>());

    private static UnidadeView Unidade(string codigo) =>
        new(Guid.CreateVersion7(), codigo, codigo, codigo.ToLowerInvariant(), $"Unidade {codigo}", null, "ADMINISTRATIVA", false, null);

    private static FaseCanonicaView Fase(string codigo) => new(Guid.CreateVersion7(), codigo, $"Fase {codigo}", null, false, false, null, false, false, false, "NO_EDITAL");

    private Task<Result<ConfiguracaoLida>> Ler(string documento = Documento) =>
        _leitura.LerAsync(JsonNode.Parse(documento)!.AsObject(), _dono, VersaoConfiguracao.NumeroDaAbertura, CancellationToken.None);

    [Fact(DisplayName = "O documento lido entrega a identificação, a localidade e as fases adotadas, uma por fase do documento")]
    public async Task Documento_EntregaIdentificacaoLocalidadeEFases()
    {
        Result<ConfiguracaoLida> lidos = await Ler();

        lidos.IsSuccess.Should().BeTrue();
        lidos.Value!.Configuracao.Identidade.Nome.Should().Be("Processo de Teste");
        lidos.Value.Configuracao.Identidade.TipoProcesso!.Codigo.Should().Be("SISU");
        lidos.Value.Configuracao.Identidade.UnidadeAdministradora!.Codigo.Should().Be("CEPS");
        lidos.Value.Configuracao.Cronograma.Localidade!.CodigoIbge.Should().Be("1504208");
        lidos.Value.Configuracao.Cronograma.CronogramaFases.Should().HaveCount(3);
    }

    [Fact(DisplayName = "Com o instante já lido pelo comando, a leitura vale esse instante e não consulta o relógio")]
    public async Task ComInstanteJaLido_NaoConsultaORelogio()
    {
        InstanteDoComando instante = new(new DateTimeOffset(2026, 12, 1, 15, 0, 0, TimeSpan.Zero), new DateOnly(2026, 12, 1));

        Result<ConfiguracaoLida> lidos = await _leitura.LerAsync(
            JsonNode.Parse(Documento)!.AsObject(), _dono, VersaoConfiguracao.NumeroDaAbertura, instante, CancellationToken.None);

        lidos.IsSuccess.Should().BeTrue();
        _relogio.DidNotReceive().GetUtcNow();
    }

    [Fact(DisplayName = "A unidade que é administradora e responsável de fases, e a fase canônica citada por duas fases, são lidas uma vez")]
    public async Task CodigoCitadoEmVariasPartes_ELidoUmaVez()
    {
        await Ler();

        await _unidades.Received(1).ListarPorCodigosAsync(Arg.Is<IReadOnlyCollection<string>>(c => c.SequenceEqual(new[] { "CEPS", "CGA" })), Arg.Any<CancellationToken>());
        await _fasesCanonicas.Received(1).ListarVivasPorCodigosAsync(Arg.Is<IReadOnlyCollection<string>>(c => c.SequenceEqual(new[] { "INSCRICAO", "RECURSO" })), Arg.Any<CancellationToken>());
        await _tiposDeProcesso.Received(1).ObterAtivoPorCodigoAsync("SISU", Arg.Any<CancellationToken>());
        await _geo.Received(1).ConferirMunicipioAsync("1504208", "PA", Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A parte que o domínio recusa viaja na origem do resultado, no ponteiro do campo, sem falhar a leitura")]
    public async Task ParteRecusada_ViajaNaOrigem()
    {
        Result<ConfiguracaoLida> lidos = await Ler();

        lidos.Value!.Configuracao.Origem.PartesRecusadas.Select(static parte => (parte.Causa.Field, parte.Causa.Error.Code)).Should().Equal(
            ("/cronograma/fases/2/unidadeResponsavelCodigo", FaseCronogramaErrorCodes.UnidadeResponsavelNaoEncontrada));
    }

    [Fact(DisplayName = "O documento sem identificação nem cronograma é lido como declaração vazia, sem consultar cadastro")]
    public async Task DocumentoVazio_NaoConsultaCadastro()
    {
        Result<ConfiguracaoLida> lidos = await Ler("{}");

        lidos.IsSuccess.Should().BeTrue();
        lidos.Value!.Configuracao.Cronograma.CronogramaFases.Should().BeEmpty();
        await _unidades.DidNotReceiveWithAnyArgs().ListarPorCodigosAsync(default!, default);
        await _geo.DidNotReceiveWithAnyArgs().ConferirMunicipioAsync(default!, default!, default);
    }

    [Fact(DisplayName = "O Geo fora do ar não impede a leitura: a localidade fica sem conferir, e o restante do documento é lido")]
    public async Task GeoIndisponivel_NaoImpedeALeitura()
    {
        GeoResponde(Result<string>.Failure(new DomainError(ConferenciaEnderecoGeoErrorCodes.GeoIndisponivel, "Geo indisponível (dublê de teste).")));

        Result<ConfiguracaoLida> lidos = await Ler();

        lidos.IsSuccess.Should().BeTrue();
        lidos.Value!.Configuracao.Cronograma.Localidade.Should().BeNull();
        lidos.Value.Configuracao.Cronograma.CronogramaFases.Should().NotBeEmpty();
    }

    [Fact(DisplayName = "O Geo fora do ar aponta uma só causa no campo da localidade: a falta de conferência, nunca município inexistente")]
    public async Task GeoIndisponivel_ApontaAFaltaDeConferenciaEUmaVezSo()
    {
        GeoResponde(Result<string>.Failure(new DomainError(ConferenciaEnderecoGeoErrorCodes.GeoIndisponivel, "Geo indisponível (dublê de teste).")));

        Result<ConfiguracaoLida> lidos = await Ler();

        CausasDaLocalidade(lidos.Value!).Should().Equal(("/identificacao/localidadeCodigoIbge", ConferenciaEnderecoGeoErrorCodes.GeoIndisponivel));
    }

    [Fact(DisplayName = "O município que o Geo diz não existir aponta a causa de município inexistente no campo da localidade")]
    public async Task MunicipioInexistente_ApontaMunicipioNaoEncontrado()
    {
        GeoResponde(Result<string>.Failure(new DomainError(ConferenciaEnderecoGeoErrorCodes.MunicipioNaoEncontrado, "Município inexistente (dublê de teste).")));

        Result<ConfiguracaoLida> lidos = await Ler();

        CausasDaLocalidade(lidos.Value!).Should().Equal(("/identificacao/localidadeCodigoIbge", MunicipioErrorCodes.NaoEncontrado));
    }

    [Fact(DisplayName = "O município que o Geo confirma não deixa causa no campo da localidade")]
    public async Task MunicipioConfirmado_NaoApontaCausa()
    {
        Result<ConfiguracaoLida> lidos = await Ler();

        CausasDaLocalidade(lidos.Value!).Should().BeEmpty();
    }

    private void GeoResponde(Result<string> resposta) =>
        _geo.ConferirMunicipioAsync("1504208", "PA", Arg.Any<CancellationToken>()).Returns(resposta);

    private static IEnumerable<(string? Campo, string Codigo)> CausasDaLocalidade(ConfiguracaoLida lidos) =>
        lidos.Configuracao.Origem.PartesRecusadas
            .Where(static parte => parte.Causa.Field == "/identificacao/localidadeCodigoIbge")
            .Select(static parte => (parte.Causa.Field, parte.Causa.Error.Code));

    private const string DocumentoQueCitaOMesmoCodigoEmVariasPartes = """
        {
          "identificacao": { "nome": "Processo de Teste", "unidadeAdministradoraCodigo": "CEPS" },
          "cronograma": { "fases": [
            { "chave": "inscricao", "tipoFaseCodigo": "INSCRICAO", "unidadeResponsavelCodigo": "CEPS", "bancasRequeridas": [ { "chave": "banca_a", "tipoBancaCodigo": "ANALISE_RECURSOS" } ] },
            { "chave": "recurso", "tipoFaseCodigo": "RECURSO", "unidadeResponsavelCodigo": "CEPS", "bancasRequeridas": [ { "chave": "banca_b", "tipoBancaCodigo": "ANALISE_RECURSOS" } ] }
          ] },
          "etapas": [
            { "chave": "objetiva", "tipoEtapaCodigo": "PROVA_OBJETIVA", "faseChave": "inscricao", "bancas": [ { "chave": "banca_c", "tipoBancaCodigo": "ANALISE_RECURSOS" } ] },
            { "chave": "discursiva", "tipoEtapaCodigo": "PROVA_OBJETIVA", "faseChave": "inscricao" }
          ],
          "documentosExigidos": { "exigencias": [
            { "chave": "identidade", "tipoDocumentoCodigo": "DOCUMENTO_DE_IDENTIDADE" },
            { "chave": "identidade_do_responsavel", "tipoDocumentoCodigo": "DOCUMENTO_DE_IDENTIDADE" }
          ] }
        }
        """;

    private static bool SoOsCodigos(IReadOnlyCollection<string> lidos, params string[] esperados) => lidos.SequenceEqual(esperados);

    [Fact(DisplayName = "Cada cadastro é consultado uma vez, com os códigos distintos do documento inteiro, e não uma vez por parte que os cita")]
    public async Task CadastroCitadoEmVariasPartes_EConsultadoUmaVezComTodosOsCodigos()
    {
        await Ler(DocumentoQueCitaOMesmoCodigoEmVariasPartes);

        await _tiposDeBanca.Received(1).ListarVivosPorCodigosAsync(Arg.Is<IReadOnlyCollection<string>>(c => SoOsCodigos(c, "ANALISE_RECURSOS")), Arg.Any<CancellationToken>());
        await _tiposDeEtapa.Received(1).ListarAtivosPorCodigosAsync(Arg.Is<IReadOnlyCollection<string>>(c => SoOsCodigos(c, "PROVA_OBJETIVA")), Arg.Any<CancellationToken>());
        await _tiposDeDocumento.Received(1).ListarVivosPorCodigosAsync(Arg.Is<IReadOnlyCollection<string>>(c => SoOsCodigos(c, "DOCUMENTO_DE_IDENTIDADE")), Arg.Any<CancellationToken>());
        await _fasesCanonicas.Received(1).ListarVivasPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
        await _unidades.Received(1).ListarPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Todos os cadastros são lidos no mesmo instante: o relógio é lido uma só vez para o documento inteiro")]
    public async Task Cadastros_SaoLidosNoMesmoInstante()
    {
        await Ler(DocumentoQueCitaOMesmoCodigoEmVariasPartes);

        _relogio.Received(1).GetUtcNow();
    }

    [Fact(DisplayName = "O código de tipo de etapa, de banca e de documento que o cadastro não tem recusa a parte que o cita, no campo do código, sem falhar a leitura")]
    public async Task CodigoQueOCadastroNaoTem_RecusaAParteQueOCita()
    {
        Result<ConfiguracaoLida> lidos = await Ler(DocumentoQueCitaOMesmoCodigoEmVariasPartes);

        lidos.IsSuccess.Should().BeTrue();
        lidos.Value!.Configuracao.Origem.PartesRecusadas.Select(static parte => parte.Causa.Field).Should().Contain(
            ["/etapas/0/tipoEtapaCodigo", "/etapas/0/bancas/0/tipoBancaCodigo", "/documentosExigidos/exigencias/0/tipoDocumentoCodigo"]);
    }
}
