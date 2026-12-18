namespace Unifesspa.UniPlus.Configuracao.IntegrationTests;

using System.Text.Json;

using AwesomeAssertions;

using Infrastructure;

/// <summary>
/// Lê o documento <c>/openapi/configuracao.json</c> e confere, em cada pedido, o que o contrato diz de cada campo: o que a API
/// recusa ausente consta em <c>required</c> e não aceita nulo; o que a API aceita ausente não consta em <c>required</c>.
/// </summary>
public sealed class CamposDoPedidoNoContratoTests : IClassFixture<ConfiguracaoApiFactory>
{
    private const string RotaDaEspecificacao = "/openapi/configuracao.json";

    private static readonly Dictionary<string, string[]> Recusados = new()
    {
        ["AtualizarBaseLegalDoFadaCommand"] = ["descricao", "identificacao", "municipios", "tipoInstrumento"],
        ["AtualizarCampusCommand"] = ["cidadeCodigoIbge", "cidadeNome", "cidadeUf", "nome", "sigla"],
        ["AtualizarCategoriaDocumentoCommand"] = ["codigo", "nome"],
        ["AtualizarCondicaoAtendimentoCommand"] = ["codigo", "nome"],
        ["AtualizarCursoCommand"] = ["codigo", "grau", "nivelEnsino", "nome"],
        ["AtualizarLocalOfertaCommand"] = ["cidadeCodigoIbge", "cidadeNome", "cidadeUf", "tipo"],
        ["AtualizarOfertaCursoCommand"] = ["codigo", "programaDeOferta", "regimeDeFuncionamento", "regimeDeTurno", "turnos"],
        ["AtualizarPesoAreaEnemCommand"] = ["areas", "baseLegal"],
        ["AtualizarRecursoAcessibilidadeCommand"] = ["codigo", "nome"],
        ["AtualizarReferenciaReservaDemograficaCommand"] = ["baseLegal", "censoReferencia"],
        ["AtualizarTipoConceitoCommand"] = ["definicao"],
        ["AtualizarTipoDeficienciaCommand"] = ["codigo", "descricao", "nome"],
        ["AtualizarTipoDocumentoCommand"] = ["categoria", "codigo", "formatosAceitos", "nome", "tamanhoMaximoBytes"],
        ["AtualizarTipoEtapaCommand"] = ["avaliacao", "nome"],
        ["AtualizarTipoProcessoCommand"] = ["nome"],
        ["AvaliacaoDasEtapasInput"] = ["admiteEliminacao", "admitePontuacao", "conceitosAdmitidos", "exigeCorrecaoIndependente"],
        ["CidadeReferenciaInput"] = ["codigoIbge", "nome", "uf"],
        ["CondicaoDoPredicadoInput"] = ["operador"],
        ["ConfirmacaoDeArquivoDoModelo"] = ["etag"],
        ["ConteudoDoModeloInput"] = ["grupos", "itens", "paginas", "pressupostos", "termos"],
        ["CriarBaseLegalDoFadaCommand"] = ["descricao", "identificacao", "municipios", "tipoInstrumento"],
        ["CriarCalendarioDiasUteisCommand"] = ["diasNaoUteis", "versaoDoCalendario"],
        ["CriarCampusCommand"] = ["cidadeCodigoIbge", "cidadeNome", "cidadeUf", "nome", "sigla"],
        ["CriarCategoriaDocumentoCommand"] = ["codigo", "nome"],
        ["CriarCondicaoAtendimentoCommand"] = ["codigo", "nome"],
        ["CriarCursoCommand"] = ["codigo", "grau", "nivelEnsino", "nome"],
        ["CriarTipoFaseCommand"] = ["codigo", "nome", "origemData"],
        ["CriarDadoAgregadoCommand"] = ["descricao"],
        ["CriarDadoCandidatoCommand"] = ["descricao"],
        ["CriarDadoDerivadoCommand"] = ["descricao"],
        ["CriarLocalOfertaCommand"] = ["cidadeCodigoIbge", "cidadeNome", "cidadeUf", "tipo"],
        ["CriarModalidadeCommand"] = ["codigo", "nome"],
        ["CriarModeloFormularioCommand"] = ["conteudo", "declaracao", "descritivo"],
        ["CriarMunicipioDaBaseLegalDoFadaCommand"] = ["codigoIbge", "nome", "uf"],
        ["CriarOfertaCursoCommand"] = ["codigo", "programaDeOferta", "regimeDeFuncionamento", "regimeDeTurno", "turnos"],
        ["CriarPesoAreaEnemCommand"] = ["areas", "baseLegal", "grupoCurso", "resolucao"],
        ["CriarPrecedenciaFaseCommand"] = ["antecessoraCodigo", "permiteSobreposicao", "sucessoraCodigo"],
        ["CriarRecursoAcessibilidadeCommand"] = ["codigo", "nome"],
        ["CriarReferenciaReservaDemograficaCommand"] = ["baseLegal", "censoReferencia"],
        ["CriarTermoConsentimentoCommand"] = ["nome"],
        ["CriarTipoBancaCommand"] = ["codigo", "encerraRecursoNaPrimeiraInstancia", "exigeDuasOuMaisBancas", "tiposDeDecisaoJulgados"],
        ["CriarTipoConceitoCommand"] = ["codigo", "definicao"],
        ["CriarTipoDeficienciaCommand"] = ["codigo", "descricao", "nome"],
        ["CriarTipoDocumentoCommand"] = ["categoria", "codigo", "formatosAceitos", "nome", "tamanhoMaximoBytes"],
        ["CriarTipoEtapaCommand"] = ["avaliacao", "codigo", "nome"],
        ["CriarTipoProcessoCommand"] = ["codigo", "nome"],
        ["DataDeReferenciaDoDocumentoDoModeloInput"] = ["tipo"],
        ["DecidirProtecaoDoCatalogoRequest"] = ["cadastro", "ciclo", "classificacaoProtecao", "decisao", "finalidadeTratamento", "hipoteseLegal", "manifestacoesNoCiclo"],
        ["DeclaracaoDaTurmaDeIngresso"] = ["numero", "nome", "anoDeIngresso", "periodoDeIngresso", "totalDeVagas", "identificadorDoCurriculoNoSistemaAcademico"],
        ["DeclaracaoDoModeloInput"] = ["obrigatorio", "serveAFaseDeInscricao"],
        ["DefinicaoDoTipoConceitoInput"] = ["natureza", "nome"],
        ["DescritivoDoDadoInput"] = ["descricao"],
        ["DescritivoDoModeloInput"] = ["nome"],
        ["DiaNaoUtilCommandItem"] = ["abrangencia", "descricao"],
        ["DocumentoExigidoDoModeloInput"] = ["indeferimento"],
        ["EdicaoDoModeloInput"] = ["conteudo", "descritivo"],
        ["EnderecoGeoInput"] = ["cep", "cidade", "nivelResolucao", "origem"],
        ["EscalaNumericaCommand"] = ["casasDecimais", "escalaMaxima", "escalaMinima"],
        ["IndeferimentoDoDocumentoDoModeloInput"] = ["obrigatorio"],
        ["ItemParaSolicitarRequest"] = ["cadastro"],
        ["PesoAreaEnemAreaCommand"] = ["codigo", "peso"],
        ["PrazoDeEmissaoDoModeloInput"] = ["escolha"],
        ["RegistrarManifestacaoDaProtecaoRequest"] = ["cadastro", "ciclo", "parecer"],
        ["SolicitarAprovacaoDaProtecaoRequest"] = ["itens"],
        ["ValidadeDoDocumentoDoModeloInput"] = ["escolha"],
        ["ValorCategoricoCommand"] = ["codigo", "contaComoAprovacao", "rotulo"],
        ["ValorDominioInput"] = ["ordem"],
    };

    private static readonly Dictionary<string, string[]> Aceitos = new()
    {
        ["AtualizarCampusCommand"] = ["codigoEmec", "endereco"],
        ["AtualizarOfertaCursoCommand"] = ["identificadorDoCursoNoSistemaAcademico"],
        ["CriarOfertaCursoCommand"] = ["identificadorDoCursoNoSistemaAcademico"],
        ["AtualizarLocalOfertaCommand"] = ["campusResponsavelId", "codigoEmec", "endereco"],
        ["AvaliacaoSemCadastroInput"] = ["grupos", "paginasConcluidas", "pressupostos", "respostas"],
        ["BaseLegalDoModeloInput"] = ["observacao"],
        ["ConjuntoDeDocumentosDoModeloInput"] = ["documentosExigidos", "gruposDeDocumentos"],
        ["ConteudoDoModeloInput"] = ["titulo"],
        ["CorrecaoDeValorDominioInput"] = ["descricao", "orientacao"],
        ["CriarCampusCommand"] = ["codigoEmec", "endereco"],
        ["CriarDadoCandidatoCommand"] = ["fonteValores", "formato"],
        ["CriarLocalOfertaCommand"] = ["campusResponsavelId", "codigoEmec", "endereco"],
        ["CriarTermoConsentimentoCommand"] = ["baseLegalRascunho", "textoRascunho"],
        ["DataDeReferenciaDoDocumentoDoModeloInput"] = ["data", "faseCodigo"],
        ["DefinicaoDoTipoConceitoInput"] = ["descricao", "numerico", "valores"],
        ["DescritivoDoModeloInput"] = ["descricao", "tipoProcessoCodigo"],
        ["DiaNaoUtilCommandItem"] = ["municipioIbge", "municipioNome", "municipioUf"],
        ["DocumentoExigidoDoModeloInput"] = ["quando"],
        ["EditarRascunhoTermoConsentimentoCommand"] = ["baseLegalRascunho", "textoRascunho"],
        ["EnderecoGeoInput"] = ["bairro", "complemento", "distrito", "latitude", "logradouro", "longitude", "numero"],
        ["ExigenciaPorOpcaoInput"] = ["exceto"],
        ["GrupoDeDocumentosDoModeloInput"] = ["documentos", "indeferimento", "quantidadeMinima"],
        ["IndeferimentoDoDocumentoDoModeloInput"] = ["basesLegais", "consequenciaDoDescumprimento"],
        ["IndeferimentoDoGrupoDeDocumentosDoModeloInput"] = ["basesLegais", "consequenciaDoDescumprimento"],
        ["PrazoDeEmissaoDoModeloInput"] = ["efeitoForaDoPrazo", "referencia", "unidade", "valor"],
        ["PreVisualizacaoDoModeloInput"] = ["paginasConcluidas", "pressupostos", "respostas"],
        ["RegraPadraoInput"] = ["contribui", "quando"],
        ["RemanejamentoDasVagasInformado"] = ["regra"],
        ["RequisitosDoDocumentoDoModeloInput"] = ["prazoDeEmissao", "validade"],
        ["ValidadeDoDocumentoDoModeloInput"] = ["efeitoDoVencimento", "referencia"],
        ["ValorDominioInput"] = ["descricao"],
    };

    private readonly ConfiguracaoApiFactory _factory;

    public CamposDoPedidoNoContratoTests(ConfiguracaoApiFactory factory)
    {
        _factory = factory;
    }

    public static TheoryData<string, string> CamposRecusados => Combinar(Recusados);

    public static TheoryData<string, string> CamposAceitos => Combinar(Aceitos);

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
        using HttpClient client = _factory.CreateClient();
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
