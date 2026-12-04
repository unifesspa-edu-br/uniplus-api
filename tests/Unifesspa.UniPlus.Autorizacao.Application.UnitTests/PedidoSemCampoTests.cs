namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Os pedidos do módulo, lidos do corpo JSON: o campo que o contrato publica como obrigatório chega ao domínio como nulo, e o
/// domínio o recusa com o código de sempre; o campo que o contrato não exige continua aceito ausente, igual a enviá-lo nulo.
/// </summary>
public sealed class PedidoSemCampoTests
{
    private const string Emissor = "https://idp.test/realms/unifesspa";
    private const string ContaIdDiogo = "0e6b9a40-1c11-4f8e-9d52-6a1f0b2c0002";
    private const string ContaIdIsabella = "0e6b9a40-1c11-4f8e-9d52-6a1f0b2c0003";
    private const string TextoDoTermo = "Declaro que usarei o acesso apenas para as atividades da minha função na universidade.";

    private static readonly JsonSerializerOptions Opcoes = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset Agora = new(2026, 6, 22, 17, 10, 0, TimeSpan.Zero);
    private static readonly Guid IdQualquer = Guid.Parse("0e6b9a40-1c11-4f8e-9d52-6a1f0b2c0099");
    private static readonly string[] Permissoes = ["PERMISSAO_QUALQUER"];

    private static readonly Dictionary<string, (Type Tipo, Func<JsonObject> Corpo)> Pedidos = new()
    {
        ["AprovarEtapaDaVersaoRequest"] = (typeof(AprovarEtapaDaVersaoRequest), () => new() { ["etapa"] = "GESTAO_DE_ACESSOS" }),
        ["AtenderProvidenciaRequest"] = (typeof(AtenderProvidenciaRequest), () => new() { ["motivo"] = "Motivo.", ["confirmacaoEmail"] = "a@b.c" }),
        ["CancelarVersaoDoPerfilRequest"] = (typeof(CancelarVersaoDoPerfilRequest), () => new() { ["motivo"] = "Motivo." }),
        ["ConfirmarAnexoDoPedidoRequest"] = (typeof(ConfirmarAnexoDoPedidoRequest), () => new() { ["etag"] = "abc" }),
        ["ConfirmarDocumentoDaInstalacaoRequest"] = (typeof(ConfirmarDocumentoDaInstalacaoRequest), () => new() { ["etag"] = "abc" }),
        ["ConfirmarDocumentoDaVersaoRequest"] = (typeof(ConfirmarDocumentoDaVersaoRequest), () => new() { ["etag"] = "abc" }),
        ["ConfirmarInstalacaoRequest"] = (typeof(ConfirmarInstalacaoRequest), () => new() { ["codigo"] = "12345678" }),
        ["CriarPedidoDeConcessaoRequest"] = (typeof(CriarPedidoDeConcessaoRequest), CorpoDoPedidoDeConcessao),
        ["DadosDaVersaoRequest"] = (typeof(DadosDaVersaoRequest), CorpoDosDadosDaVersao),
        ["DecidirEtapaDaProtecaoRequest"] = (typeof(DecidirEtapaDaProtecaoRequest), () => new() { ["decisoes"] = new JsonArray(), ["confirmacaoDeExclusao"] = false }),
        ["DecidirReclassificacaoRequest"] = (typeof(DecidirReclassificacaoRequest), CorpoDaReclassificacao),
        ["DecidirRetidaRequest"] = (typeof(DecidirRetidaRequest), () => new() { ["decisao"] = "MIGRAR", ["confirmacaoDeExclusao"] = false }),
        ["DecisaoDaMigracaoRequest"] = (typeof(DecisaoDaMigracaoRequest), () => new() { ["concessaoId"] = IdQualquer, ["decisao"] = "MIGRAR" }),
        ["EncerrarRevisaoRequest"] = (typeof(EncerrarRevisaoRequest), () => new() { ["motivo"] = "Motivo.", ["confirmacaoDeExclusao"] = true }),
        ["EnviarDecisoesDaRevisaoRequest"] = (typeof(EnviarDecisoesDaRevisaoRequest), () => new() { ["decisoes"] = new JsonArray(), ["confirmacaoDeExclusao"] = false }),
        ["IdentidadeInformadaDto"] = (typeof(IdentidadeInformadaDto), () => new() { ["emissor"] = Emissor, ["contaId"] = ContaIdDiogo }),
        ["IniciarInstalacaoRequest"] = (typeof(IniciarInstalacaoRequest), CorpoDoInicioDaInstalacao),
        ["MotivoDaContencaoRequest"] = (typeof(MotivoDaContencaoRequest), () => new() { ["motivo"] = "Motivo." }),
        ["ProporVersaoRequest"] = (typeof(ProporVersaoRequest), CorpoDaProposta),
        ["PublicarVersaoDoTermoRequest"] = (typeof(PublicarVersaoDoTermoRequest), () => new() { ["texto"] = TextoDoTermo, ["ato"] = "Portaria 1/2026", ["exigeNovoAceiteDeQuemJaTemAcesso"] = true, ["versaoVigenteEsperadaId"] = null }),
        ["RecusarEtapaDaVersaoRequest"] = (typeof(RecusarEtapaDaVersaoRequest), () => new() { ["etapa"] = "GESTAO_DE_ACESSOS", ["motivo"] = "Motivo." }),
        ["RecusarPedidoDeConcessaoRequest"] = (typeof(RecusarPedidoDeConcessaoRequest), () => new() { ["motivo"] = "Motivo." }),
        ["RemoverPermissoesRequest"] = (typeof(RemoverPermissoesRequest), () => new() { ["permissoes"] = new JsonArray("A"), ["motivo"] = "Motivo.", ["categoria"] = "ERRO_DE_COMPOSICAO" }),
        ["ResponderProvidenciaRequest"] = (typeof(ResponderProvidenciaRequest), () => new() { ["motivo"] = "Motivo." }),
        ["RetomadaDaSuspensaoRequest"] = (typeof(RetomadaDaSuspensaoRequest), () => new() { ["etapa"] = "GESTAO_DE_ACESSOS", ["motivo"] = "Motivo." }),
        ["RevogarConcessaoRequest"] = (typeof(RevogarConcessaoRequest), () => new() { ["motivo"] = "Motivo.", ["confirmacaoEmail"] = "a@b.c" }),
        ["RevogarItemDaRevisaoRequest"] = (typeof(RevogarItemDaRevisaoRequest), () => new() { ["motivo"] = "Motivo." }),
        ["SolicitarProvidenciaRequest"] = (typeof(SolicitarProvidenciaRequest), () => new() { ["concessaoId"] = IdQualquer, ["tipo"] = "RETIRADA", ["fundamento"] = "Fundamento com mais de dez caracteres." }),
    };

    private static readonly Dictionary<string, string[]> Recusados = new()
    {
        ["AprovarEtapaDaVersaoRequest"] = ["etapa"],
        ["AtenderProvidenciaRequest"] = ["motivo", "confirmacaoEmail"],
        ["CancelarVersaoDoPerfilRequest"] = ["motivo"],
        ["ConfirmarAnexoDoPedidoRequest"] = ["etag"],
        ["ConfirmarDocumentoDaInstalacaoRequest"] = ["etag"],
        ["ConfirmarDocumentoDaVersaoRequest"] = ["etag"],
        ["ConfirmarInstalacaoRequest"] = ["codigo"],
        ["CriarPedidoDeConcessaoRequest"] = ["justificativa"],
        ["DadosDaVersaoRequest"] = ["descricao", "nome", "permissoes", "protocolo"],
        ["DecidirEtapaDaProtecaoRequest"] = ["decisoes"],
        ["DecidirReclassificacaoRequest"] = ["etapa", "resultado"],
        ["DecidirRetidaRequest"] = ["decisao"],
        ["DecisaoDaMigracaoRequest"] = ["decisao"],
        ["EncerrarRevisaoRequest"] = ["motivo"],
        ["IdentidadeInformadaDto"] = ["contaId", "email", "emissor"],
        ["IniciarInstalacaoRequest"] = ["numeroDoDocumento"],
        ["MotivoDaContencaoRequest"] = ["motivo"],
        ["ProporVersaoRequest"] = ["descricao", "nome", "permissoes", "protocolo"],
        ["PublicarVersaoDoTermoRequest"] = ["ato", "texto", "exigeNovoAceiteDeQuemJaTemAcesso"],
        ["RecusarEtapaDaVersaoRequest"] = ["etapa", "motivo"],
        ["RecusarPedidoDeConcessaoRequest"] = ["motivo"],
        ["RemoverPermissoesRequest"] = ["motivo", "permissoes"],
        ["ResponderProvidenciaRequest"] = ["motivo"],
        ["RetomadaDaSuspensaoRequest"] = ["etapa", "motivo"],
        ["RevogarConcessaoRequest"] = ["confirmacaoEmail", "motivo"],
        ["RevogarItemDaRevisaoRequest"] = ["motivo"],
        ["SolicitarProvidenciaRequest"] = ["fundamento", "tipo"],
    };

    private static readonly Dictionary<string, string[]> Aceitos = new()
    {
        ["CriarPedidoDeConcessaoRequest"] = ["beneficiarioEmail", "unidadeId"],
        ["DecidirReclassificacaoRequest"] = ["concessoes", "motivo"],
        ["EnviarDecisoesDaRevisaoRequest"] = ["decisoes"],
        ["ProporVersaoRequest"] = ["categoriaDaRemocao", "motivoDaRemocao"],
        ["RemoverPermissoesRequest"] = ["categoria"],
    };

    public static TheoryData<string, string> CamposRecusados => Combinar(Recusados);

    public static TheoryData<string, string> CamposAceitos => Combinar(Aceitos);

    [Theory(DisplayName = "O pedido sem o campo que o contrato exige chega ao domínio com o campo nulo, igual a enviá-lo nulo")]
    [MemberData(nameof(CamposRecusados))]
    public void CampoRecusado_AusenteChegaComoNulo(string pedido, string campo) =>
        Serializar(Ausente(pedido, campo)).Should().Be(Serializar(ComNulo(pedido, campo)));

    [Theory(DisplayName = "O pedido sem o campo que o contrato não exige é lido e igual a enviá-lo nulo")]
    [MemberData(nameof(CamposAceitos))]
    public void CampoAceito_AusenteEIgualAEnviarNulo(string pedido, string campo) =>
        Serializar(Ausente(pedido, campo)).Should().Be(Serializar(ComNulo(pedido, campo)));

    [Fact(DisplayName = "Solicitar providência sem o tipo e sem o fundamento recusa os dois campos com o código de sempre")]
    public void SolicitarProvidencia_SemTipoENemFundamento_RecusaOsDois()
    {
        var pedido = (SolicitarProvidenciaRequest)Ausente("SolicitarProvidenciaRequest", "tipo", "fundamento");

        Result<Providencia> resultado = Providencia.RecusarSemConcessao(new SolicitacaoDaProvidencia(pedido.Tipo, pedido.Fundamento));

        Resumo(resultado.Errors).Should().Contain(
            [("tipo", ProvidenciaErrorCodes.TipoInvalido), ("fundamento", ProvidenciaErrorCodes.FundamentoInvalido)]);
    }

    [Fact(DisplayName = "Publicar versão do termo sem o texto e sem o ato recusa os dois campos com o código de sempre")]
    public void PublicarTermo_SemTextoENemAto_RecusaOsDois()
    {
        var pedido = (PublicarVersaoDoTermoRequest)Ausente("PublicarVersaoDoTermoRequest", "texto", "ato");

        Result<ConteudoDoTermo> resultado = ConteudoDoTermo.Criar(pedido.Texto, pedido.Ato, pedido.ExigeNovoAceiteDeQuemJaTemAcesso, new Autorizacao.Application.TextoFormatado.ConferenciaDoTextoFormatado());

        Resumo(resultado.Errors).Should().Equal(("texto", TermoErrorCodes.TextoInvalido), ("ato", TermoErrorCodes.AtoInvalido));
    }

    [Fact(DisplayName = "Iniciar a instalação sem o número do documento recusa o número com o código de sempre")]
    public void IniciarInstalacao_SemNumeroDoDocumento_RecusaONumero()
    {
        var pedido = (IniciarInstalacaoRequest)Ausente("IniciarInstalacaoRequest", "numeroDoDocumento");

        Result<Instalacao> resultado = Instalacao.Iniciar(
            new Identidade(Emissor, "0e6b9a40-1c11-4f8e-9d52-6a1f0b2c0001"), Gestores(), Emissor, pedido.NumeroDoDocumento, pedido.TamanhoDoPdf, Agora);

        Resumo(resultado.Errors).Should().Equal(("numeroDoDocumento", InstalacaoErrorCodes.DocumentoInvalido));
    }

    [Theory(DisplayName = "Gestor sem o emissor ou sem o contaId é recusado como gestores inválidos")]
    [InlineData("emissor")]
    [InlineData("contaId")]
    public void IniciarInstalacao_GestorSemEmissorOuContaId_RecusaGestoresInvalidos(string campo)
    {
        var semCampo = (IdentidadeInformadaDto)Ausente("IdentidadeInformadaDto", campo);
        IdentidadeInformada[] gestores = [.. Gestores().Skip(1), new(semCampo.Emissor, semCampo.ContaId, "gestor@uniplus-test.local")];

        Result<Instalacao> resultado = Instalacao.Iniciar(
            new Identidade(Emissor, "0e6b9a40-1c11-4f8e-9d52-6a1f0b2c0001"), gestores, Emissor, "123", 1024, Agora);

        Resumo(resultado.Errors).Should().Equal(("gestores", InstalacaoErrorCodes.GestoresInvalidos));
    }

    [Theory(DisplayName = "Dados da versão sem o campo que o contrato exige recusam o campo com o código de sempre")]
    [InlineData("nome", PerfilErrorCodes.NomeInvalido)]
    [InlineData("descricao", PerfilErrorCodes.DescricaoInvalida)]
    [InlineData("protocolo", PerfilErrorCodes.ProtocoloInvalido)]
    [InlineData("permissoes", PerfilErrorCodes.SemPermissao)]
    public void ConteudoDaVersao_SemCampo_RecusaOCampo(string campo, string codigo)
    {
        var pedido = (DadosDaVersaoRequest)Ausente("DadosDaVersaoRequest", campo);

        ICatalogoDePermissoesConsultavel catalogo = Substitute.For<ICatalogoDePermissoesConsultavel>();
        catalogo.Existe(Arg.Any<string>()).Returns(true);

        Result<ConteudoDaVersao> resultado = ConteudoDaVersao.Validar(
            pedido.Nome, pedido.Descricao, pedido.Permissoes, pedido.Protocolo, pedido.TamanhoDoDocumento, catalogo);

        Resumo(resultado.Errors).Should().Equal((campo, codigo));
    }

    [Fact(DisplayName = "Remover permissões sem a categoria continua aceito pela conferência da categoria")]
    public void RemoverPermissoes_SemCategoria_ContinuaComCategoriaNula()
    {
        var pedido = (RemoverPermissoesRequest)Ausente("RemoverPermissoesRequest", "categoria");

        pedido.Categoria.Should().BeNull();
        pedido.Permissoes.Should().NotBeEmpty();
    }

    [Fact(DisplayName = "Decidir reclassificação com todas as concessões continua aceitando o pedido sem a lista e sem o motivo")]
    public void DecidirReclassificacao_TodasSemListaESemMotivo_LeComoNulos()
    {
        var pedido = (DecidirReclassificacaoRequest)Ausente("DecidirReclassificacaoRequest", "concessoes", "motivo");

        pedido.Todas.Should().BeTrue();
        pedido.Concessoes.Should().BeNull();
        pedido.Motivo.Should().BeNull();
    }

    private static object Ausente(string pedido, params string[] campos)
    {
        (Type tipo, Func<JsonObject> corpo) = Pedidos[pedido];
        JsonObject json = corpo();
        foreach (string campo in campos)
        {
            json.Remove(campo);
        }

        return json.Deserialize(tipo, Opcoes)!;
    }

    private static string Serializar(object pedido) => JsonSerializer.Serialize(pedido, pedido.GetType(), Opcoes);

    private static object ComNulo(string pedido, string campo)
    {
        (Type tipo, Func<JsonObject> corpo) = Pedidos[pedido];
        JsonObject json = corpo();
        json[campo] = null;

        return json.Deserialize(tipo, Opcoes)!;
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

    private static (string? Campo, string Codigo)[] Resumo(IEnumerable<FieldError> recusas) =>
        [.. recusas.Select(static e => (e.Field, e.Error.Code))];

    private static IdentidadeInformada[] Gestores() =>
        [.. new[] { ContaIdDiogo, ContaIdIsabella }.Select(contaId => new IdentidadeInformada(Emissor, contaId, $"{contaId}@uniplus-test.local"))];

    private static JsonObject CorpoDoPedidoDeConcessao() => new()
    {
        ["perfilId"] = IdQualquer,
        ["justificativa"] = "Justificativa com mais de dez caracteres.",
        ["beneficiarioEmail"] = "a@b.c",
        ["unidadeId"] = IdQualquer,
    };

    private static JsonObject CorpoDosDadosDaVersao() => new()
    {
        ["nome"] = "Analista de apoio",
        ["descricao"] = "Descrição do perfil.",
        ["permissoes"] = new JsonArray(Permissoes.Select(static p => (JsonNode)p).ToArray()),
        ["protocolo"] = "2026/1",
        ["tamanhoDoDocumento"] = 1024,
    };

    private static JsonObject CorpoDaProposta()
    {
        JsonObject corpo = CorpoDosDadosDaVersao();
        corpo["motivoDaRemocao"] = "Motivo.";
        corpo["categoriaDaRemocao"] = "ERRO_DE_COMPOSICAO";

        return corpo;
    }

    private static JsonObject CorpoDaReclassificacao() => new()
    {
        ["etapa"] = "PROTECAO_DE_DADOS",
        ["resultado"] = "LIBERADA",
        ["todas"] = true,
        ["concessoes"] = new JsonArray(IdQualquer),
        ["motivo"] = "Motivo.",
    };

    private static JsonObject CorpoDoInicioDaInstalacao() => new()
    {
        ["gestores"] = new JsonArray(),
        ["numeroDoDocumento"] = "123",
        ["tamanhoDoPdf"] = 1024,
    };
}
