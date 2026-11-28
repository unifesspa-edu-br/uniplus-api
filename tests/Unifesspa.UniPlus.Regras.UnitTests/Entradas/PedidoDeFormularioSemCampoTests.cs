namespace Unifesspa.UniPlus.Regras.UnitTests.Entradas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Os elementos de formulário que a Configuração e a Seleção compartilham, lidos do corpo JSON: o campo que o contrato
/// publica como obrigatório continua recusado, ausente ou nulo, com o código de sempre, e o campo que o contrato não exige
/// continua aceito, ausente ou nulo, com o mesmo resultado.
/// </summary>
public sealed class PedidoDeFormularioSemCampoTests
{
    private const string Condicao = """{ "fato": "RENDA", "operador": "IGUAL", "valor": true }""";
    private const string Impedimento = $$"""{ "quando": [[{{Condicao}}]], "mensagem": "Não pode." }""";
    private const string Ocorrencias = """{ "minimo": 1, "incluiCandidato": false, "maximo": 3 }""";
    private const string Pagina = """{ "codigo": "DADOS", "ordem": 0, "tipo": "SECAO", "apresentacao": { "titulo": "Dados", "descricao": "D", "aviso": "A" } }""";

    public static TheoryData<string, bool> CamposDaCondicaoRecusados => ComAusenteENulo("operador");

    public static TheoryData<string, bool> CamposDasOcorrenciasRecusados => ComAusenteENulo("minimo", "incluiCandidato");

    public static TheoryData<string, bool> CamposDoImpedimentoRecusados => ComAusenteENulo("quando", "mensagem");

    public static TheoryData<string, bool> CamposDaApresentacaoDaPaginaAceitos => ComAusenteENulo("descricao", "aviso");

    private static TheoryData<string, bool> ComAusenteENulo(params string[] campos)
    {
        TheoryData<string, bool> dados = [];
        foreach (string campo in campos)
        {
            dados.Add(campo, false);
            dados.Add(campo, true);
        }

        return dados;
    }

    private static T Ler<T>(string corpo, string campo, bool nulo) =>
        nulo ? CorpoJsonDeTeste.LerComNulo<T>(corpo, campo) : CorpoJsonDeTeste.LerSem<T>(corpo, campo);

    [Theory(DisplayName = "A condição sem operador continua recusada com o código de operador inválido")]
    [MemberData(nameof(CamposDaCondicaoRecusados))]
    public void Condicao_SemOperador_RecusaComOCodigoDeSempre(string campo, bool nulo)
    {
        CondicaoPrecondicaoInput condicao = Ler<CondicaoPrecondicaoInput>(Condicao, campo, nulo);

        Result<PredicadoDnf?> lido = EntradaDeRegras.Predicado([[condicao]]);

        lido.Errors.Should().ContainSingle(e => e.Field != null && e.Field.EndsWith(campo, StringComparison.Ordinal) && e.Error.Code == "CondicaoDnf.OperadorInvalido");
    }

    [Theory(DisplayName = "A obrigatoriedade sem tipo continua sem leitura, e quem chama a recusa com o código da sua entidade")]
    [InlineData(false)]
    [InlineData(true)]
    public void Obrigatoriedade_SemTipo_NaoEhLida(bool nulo)
    {
        ObrigatoriedadeInput obrigatoriedade = Ler<ObrigatoriedadeInput>("""{ "tipo": "SEMPRE" }""", "tipo", nulo);

        EntradaDeRegras.Obrigatoriedade(obrigatoriedade.Tipo, null).Should().BeNull();
    }

    [Theory(DisplayName = "A apresentação do campo sem rótulo continua recusada com o código do rótulo obrigatório")]
    [InlineData(false)]
    [InlineData(true)]
    public void Apresentacao_SemRotulo_RecusaComOCodigoDeSempre(bool nulo)
    {
        ApresentacaoDoCampoInput apresentacao = Ler<ApresentacaoDoCampoInput>(
            """{ "rotulo": "Renda", "tipoDeCampo": "NUMERO" }""", "rotulo", nulo);

        FormaDoItem.ValidarFormaBasica("RENDA", 0, apresentacao.Rotulo).Should().ContainSingle(
            e => e.Field == "apresentacao.rotulo" && e.Error.Code == ItemFormularioErrorCodes.RotuloObrigatorio);
    }

    [Theory(DisplayName = "A apresentação do campo sem tipo de campo continua recusada com o código do tipo obrigatório")]
    [InlineData(false)]
    [InlineData(true)]
    public void Apresentacao_SemTipoDeCampo_RecusaComOCodigoDeSempre(bool nulo)
    {
        ApresentacaoDoCampoInput apresentacao = Ler<ApresentacaoDoCampoInput>(
            """{ "rotulo": "Renda", "tipoDeCampo": "NUMERO" }""", "tipoDeCampo", nulo);

        TipoDeCampoDaEntrada.Ler(apresentacao.TipoDeCampo).Error!.Code.Should().Be(ItemFormularioErrorCodes.TipoDeCampoObrigatorio);
    }

    [Theory(DisplayName = "As ocorrências do grupo sem o mínimo ou sem a inclusão do candidato continuam recusadas")]
    [MemberData(nameof(CamposDasOcorrenciasRecusados))]
    public void Ocorrencias_SemCampoObrigatorio_RecusaComOCodigoDeSempre(string campo, bool nulo)
    {
        OcorrenciasDoGrupoInput ocorrencias = Ler<OcorrenciasDoGrupoInput>(Ocorrencias, campo, nulo);

        OcorrenciasLidasDoGrupo.Ler(ocorrencias).Recusas.Should().ContainSingle(
            e => e.Field == $"ocorrencias.{campo}" && e.Error.Code == GrupoFormularioErrorCodes.OcorrenciasObrigatorias);
    }

    [Theory(DisplayName = "As ocorrências do grupo sem o máximo continuam aceitas, como o grupo sem limite")]
    [InlineData(false)]
    [InlineData(true)]
    public void Ocorrencias_SemMaximo_ContinuaAceito(bool nulo)
    {
        OcorrenciasDoGrupoInput ocorrencias = Ler<OcorrenciasDoGrupoInput>(Ocorrencias, "maximo", nulo);

        OcorrenciasLidasDoGrupo lidas = OcorrenciasLidasDoGrupo.Ler(ocorrencias);

        lidas.Recusas.Should().BeEmpty();
        lidas.Declaradas!.Maximo.Should().BeNull();
    }

    [Theory(DisplayName = "O impedimento sem a condição ou sem a mensagem continua recusado")]
    [MemberData(nameof(CamposDoImpedimentoRecusados))]
    public void Impedimento_SemCampoObrigatorio_RecusaComOCodigoDeSempre(string campo, bool nulo)
    {
        ImpedimentoInput impedimento = Ler<ImpedimentoInput>(Impedimento, campo, nulo);

        (string? Campo, string Codigo)[] recusas = [.. RecusasDoImpedimento(impedimento)];

        recusas.Should().ContainSingle().Which.Should().Be(campo == "quando"
            ? ((string?)null, ItemFormularioErrorCodes.ImpedimentoSemCondicao)
            : ("impedimento.mensagem", ItemFormularioErrorCodes.ImpedimentoMensagemInvalida));
    }

    private static IEnumerable<(string? Campo, string Codigo)> RecusasDoImpedimento(ImpedimentoInput impedimento)
    {
        Result<Impedimento?> lido = EntradaDeRegras.Impedimento(impedimento);
        if (lido.IsFailure)
        {
            return lido.Errors.Select(static e => (e.Field, e.Error.Code));
        }

        return new RegrasLidasDoCampo(null, Obrigatoriedade.Sempre, [], lido.Value).ConferirNoCampo("RENDA", TipoDeCampo.Numero)
            .Select(static e => (e.Field, e.Error.Code));
    }

    [Theory(DisplayName = "A apresentação da página sem título continua recusada com o código do título inválido")]
    [InlineData(false)]
    [InlineData(true)]
    public void ApresentacaoDaPagina_SemTitulo_RecusaComOCodigoDeSempre(bool nulo)
    {
        ApresentacaoDaPaginaInput apresentacao = Ler<ApresentacaoDaPaginaInput>("""{ "titulo": "Dados" }""", "titulo", nulo);

        FormaDaPagina.Conferir("DADOS", 0, TipoPaginaFormulario.Secao, apresentacao.Titulo, apresentacao.Descricao, apresentacao.Aviso, false)
            .Should().ContainSingle(e => e.Field == "apresentacao.titulo" && e.Error.Code == EstruturaFormularioErrorCodes.PaginaTituloInvalido);
    }

    [Theory(DisplayName = "A apresentação da página sem descrição ou sem aviso continua aceita")]
    [MemberData(nameof(CamposDaApresentacaoDaPaginaAceitos))]
    public void ApresentacaoDaPagina_SemCampoOpcional_ContinuaAceita(string campo, bool nulo)
    {
        ApresentacaoDaPaginaInput apresentacao = Ler<ApresentacaoDaPaginaInput>("""{ "titulo": "Dados", "descricao": "D", "aviso": "A" }""", campo, nulo);

        FormaDaPagina.Conferir("DADOS", 0, TipoPaginaFormulario.Secao, apresentacao.Titulo, apresentacao.Descricao, apresentacao.Aviso, false)
            .Should().BeEmpty();
    }

    [Theory(DisplayName = "A página sem bloco continua aceita como seção")]
    [InlineData(false)]
    [InlineData(true)]
    public void Pagina_SemBloco_ContinuaAceitaComoSecao(bool nulo)
    {
        PaginaDoFormularioInput pagina = Ler<PaginaDoFormularioInput>(Pagina, "bloco", nulo);

        TipoEBlocoDaEntrada.LerBloco(pagina.Bloco).Value.Should().BeNull();
        TipoEBlocoDaEntrada.LerBloco(pagina.Bloco).IsSuccess.Should().BeTrue();
    }

    [Theory(DisplayName = "O grupo de opções sem valores é recusado como obrigatório, junto da condição malformada")]
    [InlineData(false)]
    [InlineData(true)]
    public void OpcoesCondicionadas_SemValores_RecusaComoObrigatorioJuntoDasDemais(bool nulo)
    {
        OpcoesCondicionadasInput opcoes = Ler<OpcoesCondicionadasInput>($$"""{ "quando": [[{ "fato": "RENDA" }]], "valores": ["A"] }""", "valores", nulo);
        RestricaoValorInput restricao = new(TipoRestricaoValor.OpcoesPermitidas.Codigo(), Entradas: [opcoes]);

        Result<RestricaoValor> lida = EntradaDeRegras.Restricao(restricao);

        lida.Errors.Select(static e => e.Field).Should().Equal(
            "entradas[0].valores", "entradas[0].quando[0][0].operador", "entradas[0].quando[0][0].valor");
        lida.Errors[0].Error.Code.Should().Be(CodigosDeValidacao.Obrigatorio);
    }

    [Theory(DisplayName = "O grupo de opções sem a condição continua aceito, e vale sempre")]
    [InlineData(false)]
    [InlineData(true)]
    public void OpcoesCondicionadas_SemCondicao_ContinuaAceito(bool nulo)
    {
        OpcoesCondicionadasInput opcoes = Ler<OpcoesCondicionadasInput>($$"""{ "quando": [[{{Condicao}}]], "valores": ["A"] }""", "quando", nulo);

        RestricoesDeValor.Opcoes([(EntradaDeRegras.Predicado(opcoes.Quando).Value, opcoes.Valores!)]).IsSuccess.Should().BeTrue();
    }

    [Theory(DisplayName = "A ocorrência simulada sem identidade continua recusada com o código informado")]
    [InlineData(false)]
    [InlineData(true)]
    public void OcorrenciaRecebida_SemId_RecusaComOCodigoInformado(bool nulo)
    {
        OcorrenciaRecebida ocorrencia = Ler<OcorrenciaRecebida>("""{ "id": "M1", "respostas": {} }""", "id", nulo);

        (_, List<FieldError> erros) = OcorrenciasRecebidas.Ler([new("FAMILIA", [ocorrencia])], "Formulario.OcorrenciaSemId");

        erros.Should().ContainSingle(e => e.Field == "grupos.FAMILIA[0].id" && e.Error.Code == "Formulario.OcorrenciaSemId");
    }

    [Theory(DisplayName = "A ocorrência simulada sem respostas continua aceita, e igual a sem nenhuma resposta")]
    [InlineData(false)]
    [InlineData(true)]
    public void OcorrenciaRecebida_SemRespostas_ContinuaAceita(bool nulo)
    {
        OcorrenciaRecebida ocorrencia = Ler<OcorrenciaRecebida>("""{ "id": "M1", "respostas": { "NOME": "A" } }""", "respostas", nulo);

        (Dictionary<string, IReadOnlyList<OcorrenciaRespondida>> lidas, List<FieldError> erros) =
            OcorrenciasRecebidas.Ler([new("FAMILIA", [ocorrencia])], "Formulario.OcorrenciaSemId");

        erros.Should().BeEmpty();
        lidas["FAMILIA"].Should().ContainSingle().Which.Respostas.Should().BeEmpty();
    }
}
