namespace Unifesspa.UniPlus.Selecao.IntegrationTests;

using System.Text.Json;

using AwesomeAssertions;

using Outbox.Cascading;

using Unifesspa.UniPlus.IntegrationTests.Fixtures;

/// <summary>
/// Lê o documento <c>/openapi/selecao.json</c> e confere, em cada pedido, o que o contrato diz de cada campo: o que a API
/// recusa ausente consta em <c>required</c> e não aceita nulo; o que a API aceita ausente não consta em <c>required</c>; o que
/// tem sentido de negócio quando nulo continua como estava.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class CamposDoPedidoNoContratoTests
{
    private const string RotaDaEspecificacao = "/openapi/selecao.json";

    private static readonly Dictionary<string, string[]> Recusados = new()
    {
        ["AnexoDoAtoRequest"] = ["nome"],
        ["AnexoDoEditalRequest"] = ["nome"],
        ["AplicabilidadeDaExigenciaInput"] = ["tipo"],
        ["AtualizarMotivoDeDecisaoCommand"] = ["descricao"],
        ["AtualizarObrigatoriedadeLegalCommand"] =
        [
            "baseLegal",
            "categoria",
            "descricaoHumana",
            "predicado",
            "regraCodigo",
            "tipoProcessoCodigo",
            "vigenciaInicio",
        ],
        ["BancaDaEtapaInput"] = ["modalidadesDaConvocacao"],
        ["BancaRequeridaInput"] = ["modalidadesDaConvocacao"],
        ["CadastroDeReservaInformado"] = ["numeroDaChamada", "pessoasDaReservaPorVaga"],
        ["CondicaoGatilhoInput"] = ["clausula", "operador"],
        ["ConfirmacaoDoDocumentoAPublicar"] = ["etag"],
        ["ConfirmarEnvioDeDocumentoDaInscricaoRequest"] = ["etag"],
        ["CriarMotivoDeDecisaoCommand"] = ["codigo", "descricao", "sentido", "tipo"],
        ["CriarObrigatoriedadeLegalCommand"] =
        [
            "baseLegal",
            "categoria",
            "descricaoHumana",
            "predicado",
            "regraCodigo",
            "tipoProcessoCodigo",
            "vigenciaInicio",
        ],
        ["CriarProcessoSeletivoCommand"] = ["identificadorLegivel", "localidadeCodigoIbge", "localidadeNome", "localidadeUf", "origemCandidatos", "tipoProcessoOrigemId", "unidadeAdministradoraOrigemId"],
        ["CriterioDesempateInput"] = ["regra"],
        ["DataDeReferenciaDoDocumentoInput"] = ["tipo"],
        ["DecidirHomologacaoDasInscricoesRequest"] = ["resultado", "motivoId", "inscricaoIds"],
        ["DefinirAlgoritmoContagemPrazoRequest"] = ["codigo", "versao"],
        ["DefinirIdentificadorLegivelRequest"] = ["identificadorLegivel"],
        ["DefinirLocalidadeRequest"] = ["codigoIbge", "nome", "uf"],
        ["EtapaProcessoInput"] = ["carater", "condicaoDoPublico", "ordem"],
        ["GerarEnvioAoInepRequest"] = ["leiauteCodigo", "leiauteVersao"],
        ["IndeferimentoDoDocumentoInput"] = ["obrigatorio"],
        ["IniciarEnvioDeDocumentoDaInscricaoRequest"] = ["tipoDeMidia"],
        ["IniciarEnvioDoDocumentoAPublicarRequest"] = ["finalidade", "nomeArquivo", "tipoDeMidia"],
        ["IniciarEnvioDoDocumentoDaFaseRequest"] = ["nomeArquivo", "tipoDeMidia"],
        ["ItemDocumentoExigidoInput"] = ["aplicabilidade", "indeferimento", "momento", "requisitos", "tipoDocumento"],
        ["MunicipioDeProvaInformado"] = ["codigoIbge", "uf"],
        ["NivelDeAtendimentoInput"] = ["fracao"],
        ["OcorrenciaSimuladaInput"] = ["id"],
        ["PrazoDeEmissaoInput"] = ["escolha"],
        ["ProcedimentoDeRecursoInput"] = ["regraCodigo", "regraVersao", "tipoDeDecisao"],
        ["RecursoDaEtapaInput"] = ["atoAncoraCodigo", "efeitoSuspensivo", "prazoUnidade", "prazoValor", "quemPodeRecorrer"],
        ["ReferenciaRegraInput"] = ["codigo", "versao"],
        ["RegraDeComprovacaoInformada"] = ["forma"],
        ["RegraDeDeliberacaoInput"] = ["modo", "suplentes"],
        ["RegraRecursoFaseInput"] = ["efeitoSuspensivo", "prazoUnidade", "prazoValor", "quemPodeRecorrer"],
        ["ValidadeDoDocumentoInput"] = ["escolha"],
    };

    private static readonly Dictionary<string, string[]> Aceitos = new()
    {
        ["AlvoDoProcedimentoDeRecursoInput"] = ["areaDoEnem", "itemDeAvaliacaoId"],
        ["AplicabilidadeDaExigenciaInput"] = ["condicoes"],
        ["AtualizarObrigatoriedadeLegalCommand"] = ["atoNormativoUrl", "portariaInternaCodigo", "vigenciaFim"],
        ["AvaliacaoDaInscricaoRequest"] = ["grupos", "respostas"],
        ["BaseLegalInput"] = ["observacao"],
        ["CadastroDeReservaInformado"] = ["participacaoDaReserva"],
        ["CancelamentoDaInscricaoRequest"] = ["motivo"],
        ["ConfiguracaoDistribuicaoVagasInput"] =
        [
            "percentualDaReservaLegal",
            "referenciaReservaDemograficaId",
            "regraAjusteCodigo",
            "regraAjusteVersao",
        ],
        ["CriarMotivoDeDecisaoCommand"] = ["subclassificacao"],
        ["CriarObrigatoriedadeLegalCommand"] = ["atoNormativoUrl", "portariaInternaCodigo", "vigenciaFim"],
        ["CriterioDesempateInput"] = ["parametros"],
        ["DataDeReferenciaDoDocumentoInput"] = ["data", "faseId"],
        ["DecidirHomologacaoDasInscricoesRequest"] = ["textoComplementar"],
        ["DefinirClassificacaoRequest"] = ["casasArredondamento", "regraArredondamentoCodigo", "regraArredondamentoVersao"],
        ["DefinirConfiguracaoDivulgacaoRequest"] = ["justificativa"],
        ["DefinirFadaRequest"] = ["baseLegal", "dadoElegibilidadeCodigo", "fator", "regra", "teto"],
        ["DefinirFormularioRequest"] = ["faseId", "titulo"],
        ["DefinirReferenciaTemporalDadosRequest"] = ["data", "faseId"],
        ["DefinirTaxaInscricaoRequest"] = ["fundamentos", "valor"],
        ["DistincaoDasApresentacoesInput"] = ["criterioDeDistincao", "dataReferencia", "ocorrenciasEsperadas"],
        ["EtapaProcessoInput"] = ["notaMinima", "peso"],
        ["FaseCronogramaInput"] = ["fim", "inicio", "regraRecurso"],
        ["IndeferimentoDoDocumentoInput"] = ["basesLegais", "consequenciaDoDescumprimento"],
        ["IniciarEnvioDeDocumentoDaInscricaoRequest"] = ["apresentacaoId", "ocorrenciaId"],
        ["InscricaoRequest"] = ["aceites", "grupos", "ofertaCursoId", "respostas"],
        ["ItemDeAvaliacaoInput"] = ["id"],
        ["OcorrenciaSimuladaInput"] = ["respostas"],
        ["ParametrosDoCriterioDesempateInput"] = ["etapaRef", "dado", "idadeMinima", "operador", "valor"],
        ["PrazoDeEmissaoInput"] = ["efeitoForaDoPrazo", "referencia", "unidade", "valor"],
        ["PreVisualizacaoDoProcessoInput"] = ["grupos", "paginasConcluidas", "pressupostos", "respostas"],
        ["ProcedimentoDeRecursoInput"] = ["alvo"],
        ["ProdutoDaEtapaInput"] = ["papel"],
        ["ProdutoDaFaseInput"] = ["papel"],
        ["PublicarAtoAvulsoDoProcessoRequest"] = ["numero"],
        ["PublicarProcessoSeletivoRequest"] = ["numero"],
        ["PublicarProdutoDoEditalRequest"] = ["numero"],
        ["RecursoDaEtapaInput"] = ["guardaDaVaga", "prazoSegundaInstanciaUnidade", "prazoSegundaInstanciaValor"],
        ["RegraDeDeliberacaoInput"] = ["criterio", "desempate", "encerramento", "faixaDeIntegrantes", "integrantes", "quorum", "semUnanimidade", "temVicePresidente"],
        ["RegraDerivacaoInput"] = ["contribui"],
        ["RegraEliminacaoInput"] = ["areaCodigo", "etapaRef", "minimo", "notaMinima"],
        ["RegraRecursoFaseInput"] = ["guardaDaVaga", "prazoSegundaInstanciaUnidade", "prazoSegundaInstanciaValor"],
        ["RequisitosDoDocumentoInput"] = ["formatosPermitidos", "prazoDeEmissao", "tamanhoMaximoBytes", "validade"],
        ["RetificarProcessoSeletivoRequest"] = ["numero"],
        ["ValidadeDoDocumentoInput"] = ["efeitoDoVencimento", "referencia"],
    };

    private static readonly Dictionary<string, string[]> NuloComSentidoDeNegocio = new()
    {
        ["DefinirConfiguracaoDivulgacaoRequest"] = ["camposPublicos"],
        ["DefinirManifestacaoDeInteresseRequest"] = ["manifestacaoDeInteresse"],
        ["DefinirReferenciaTemporalDadosRequest"] = ["tipo"],
        ["RegraDerivacaoInput"] = ["quando"],
    };

    private readonly CascadingFixture _fixture;

    public CamposDoPedidoNoContratoTests(CascadingFixture fixture)
    {
        _fixture = fixture;
    }

    public static TheoryData<string, string> CamposRecusados => Combinar(Recusados);

    public static TheoryData<string, string> CamposAceitos => Combinar(Aceitos);

    public static TheoryData<string, string> CamposComNuloDeNegocio => Combinar(NuloComSentidoDeNegocio);

    [Theory(DisplayName = "O campo que a API recusa ausente consta em required e não oferece a alternativa nulo")]
    [MemberData(nameof(CamposRecusados))]
    public async Task CampoRecusado_ConstaEmRequiredESemNulo(string pedido, string campo)
    {
        using JsonDocument especificacao = await ObterEspecificacaoAsync();
        JsonElement schema = SchemaDe(especificacao, pedido);

        ObrigatoriosDe(schema).Should().Contain(campo);
        AceitaNulo(schema.GetProperty("properties").GetProperty(campo)).Should().BeFalse();
    }

    [Theory(DisplayName = "O campo que a API aceita ausente não consta em required")]
    [MemberData(nameof(CamposAceitos))]
    public async Task CampoAceito_NaoConstaEmRequired(string pedido, string campo)
    {
        using JsonDocument especificacao = await ObterEspecificacaoAsync();
        JsonElement schema = SchemaDe(especificacao, pedido);

        schema.GetProperty("properties").TryGetProperty(campo, out _).Should().BeTrue();
        ObrigatoriosDe(schema).Should().NotContain(campo);
    }

    [Theory(DisplayName = "O campo em que nulo tem sentido de negócio continua obrigatório e aceitando nulo")]
    [MemberData(nameof(CamposComNuloDeNegocio))]
    public async Task CampoComNuloDeNegocio_ContinuaObrigatorioEAceitandoNulo(string pedido, string campo)
    {
        using JsonDocument especificacao = await ObterEspecificacaoAsync();
        JsonElement schema = SchemaDe(especificacao, pedido);

        ObrigatoriosDe(schema).Should().Contain(campo);
        AceitaNulo(schema.GetProperty("properties").GetProperty(campo)).Should().BeTrue();
    }

    private static TheoryData<string, string> Combinar(Dictionary<string, string[]> camposPorPedido)
    {
        TheoryData<string, string> dados = [];
        foreach ((string pedido, string[] campos) in camposPorPedido)
        {
            foreach (string campo in campos)
            {
                dados.Add(pedido, campo);
            }
        }

        return dados;
    }

    private async Task<JsonDocument> ObterEspecificacaoAsync()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpResponseMessage response = await client.GetAsync(new Uri(RotaDaEspecificacao, UriKind.Relative));
        response.EnsureSuccessStatusCode();

        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }

    private static JsonElement SchemaDe(JsonDocument especificacao, string pedido) =>
        especificacao.RootElement.GetProperty("components").GetProperty("schemas").GetProperty(pedido);

    private static IEnumerable<string?> ObrigatoriosDe(JsonElement schema) =>
        schema.TryGetProperty("required", out JsonElement obrigatorios)
            ? obrigatorios.EnumerateArray().Select(campo => campo.GetString())
            : [];

    private static bool AceitaNulo(JsonElement campo) =>
        TipoNulo(campo)
        || Alternativas(campo, "oneOf").Concat(Alternativas(campo, "anyOf")).Any(AceitaNulo);

    private static bool TipoNulo(JsonElement campo)
    {
        if (!campo.TryGetProperty("type", out JsonElement tipo))
        {
            return false;
        }

        return tipo.ValueKind == JsonValueKind.Array
            ? tipo.EnumerateArray().Any(item => item.GetString() == "null")
            : tipo.GetString() == "null";
    }

    private static JsonElement[] Alternativas(JsonElement campo, string palavra) =>
        campo.TryGetProperty(palavra, out JsonElement alternativas) ? [.. alternativas.EnumerateArray()] : [];
}
