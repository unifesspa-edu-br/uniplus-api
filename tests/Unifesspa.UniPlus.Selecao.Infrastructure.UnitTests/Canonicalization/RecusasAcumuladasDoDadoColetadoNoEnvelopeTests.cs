namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class RecusasAcumuladasDoDadoColetadoNoEnvelopeTests
{
    private const string Item = "dadosDosFormularios[0]";
    private const string CondicaoIncoerente = "CondicaoDnf.FormaIncoerenteComOperador";
    private const string Malformado = ErrosCodecEnvelope.EnvelopeMalformado;
    private static readonly string[] ValoresInjetados = ["VALOR_FICTICIO_X", "TIPO_INEXISTENTE", "HIPOTESE_FORA", "OUTRO_FORMULARIO", "COMPONENTE_FORA", "CLASSIFICACAO_FORA", "FORMATO_FORA"];

    [Fact]
    public void LerDadosColetados_ExibicaoObrigatoriedadeSegundaRestricaoEImpedimentoInvalidos_PropagaTodasNaOrdem()
    {
        JsonObject campo = ComExibicaoInvalida();
        campo["obrigatoriedade"] = new JsonObject { ["tipo"] = "QUANDO", ["quando"] = CondicoesNoEnvelope.Invalidas(false, true) };
        campo["restricoes"] = new JsonArray(Tamanho(1, 5), OpcoesComCondicaoInvalida());
        campo["impedimento"] = ImpedimentoComCondicaoInvalida();
        Conferir(
            Padrao,
            campo,
            (Item + ".exibicao[0][0].valor", CondicaoIncoerente),
            (Item + ".obrigatoriedade.quando[0][0].valor", CondicaoIncoerente),
            (Item + ".restricoes[1].entradas[0].quando[0][0].valor", CondicaoIncoerente),
            (Item + ".impedimento.quando[0][0].valor", CondicaoIncoerente));
    }

    [Fact]
    public void LerDadosColetados_ExibicaoInvalidaETamanhoComMinimoMaiorQueOMaximo_PropagaAmbas()
    {
        JsonObject campo = ComExibicaoInvalida();
        campo["restricoes"] = new JsonArray(Tamanho(5, 2));
        Conferir(Padrao, campo, (Item + ".exibicao[0][0].valor", CondicaoIncoerente), (Item + ".restricoes[0]", "RestricaoValor.LimitesIncoerentes"));
    }

    [Fact]
    public void LerDadosColetados_ExibicaoEImpedimentoInvalidos_PropagaAmbasSemAcusarOTipoDoCampo()
    {
        JsonObject campo = ComExibicaoInvalida();
        campo["impedimento"] = ImpedimentoComCondicaoInvalida();
        Conferir(Padrao, campo, (Item + ".exibicao[0][0].valor", CondicaoIncoerente), (Item + ".impedimento.quando[0][0].valor", CondicaoIncoerente));
    }

    [Fact]
    public void LerDadosColetados_ExibicaoInvalidaEImpedimentoForaDaInscricao_PropagaAmbas()
    {
        JsonObject campo = ComExibicaoInvalida();
        campo["tipoDeCampo"] = "SIM_OU_NAO";
        campo["formato"] = null;
        campo["formularioCodigo"] = FormulariosDoDocumentoDeTeste.CodigoDaHabilitacao;
        campo["impedimento"] = new JsonObject { ["mensagem"] = "Mensagem", ["quando"] = new JsonArray(new JsonArray(CondicoesNoEnvelope.Condicao("IGUAL", JsonValue.Create(true)))) };
        Conferir(FormulariosDoDocumentoDeTeste.ComFormularioForaDaInscricao(), campo, (Item + ".exibicao[0][0].valor", CondicaoIncoerente), (Item + ".impedimento", Malformado));
    }

    [Fact]
    public void LerDadosColetados_MunicipioComMunicipiosDaUfRecusada_NaoAcusaMunicipioSemUf()
    {
        JsonObject campo = Campo();
        campo["tipoDeCampo"] = "MUNICIPIO";
        campo["formato"] = null;
        campo["restricoes"] = new JsonArray(new JsonObject { ["tipo"] = "MUNICIPIOS_DA_UF", ["codigosDosDados"] = new JsonArray() });
        Conferir(Padrao, campo, (Item + ".restricoes[0]", "RestricaoValor.DadosVazios"));
    }

    [Fact]
    public void LerDadosColetados_MunicipioSemRestricaoDeUf_AcusaMunicipioSemUf()
    {
        JsonObject campo = Campo();
        campo["tipoDeCampo"] = "MUNICIPIO";
        campo["formato"] = null;
        Conferir(Padrao, campo, (Item, ItemFormularioErrorCodes.MunicipioSemUf));
    }

    [Fact]
    public void LerDadosColetados_HipoteseLegalETipoDeCampoForaDoVocabulario_PropagaAmbas()
    {
        JsonObject campo = Campo();
        campo["hipoteseLegal"] = "HIPOTESE_FORA";
        campo["tipoDeCampo"] = "TIPO_INEXISTENTE";
        Conferir(Padrao, campo, (Item + ".hipoteseLegal", Malformado), (Item + ".tipoDeCampo", Malformado));
    }

    [Fact]
    public void LerDadosColetados_TipoDeCampoForaDoVocabularioEOrdemNegativa_PropagaAmbasNaOrdem()
    {
        JsonObject campo = ComTipoDeCampoDesconhecido();
        campo["ordem"] = -1;
        Conferir(Padrao, campo, (Item + ".tipoDeCampo", Malformado), (Item + ".ordem", ItemFormularioErrorCodes.OrdemInvalida));
    }

    [Fact]
    public void LerDadosColetados_TipoDeCampoForaDoVocabularioEClassificacaoDeProtecaoInvalida_PropagaAmbas()
    {
        JsonObject campo = ComTipoDeCampoDesconhecido();
        campo["classificacaoProtecao"] = "CLASSIFICACAO_FORA";
        Conferir(Padrao, campo, (Item + ".tipoDeCampo", Malformado), (Item + ".classificacaoProtecao", DadoColetadoErrorCodes.ClassificacaoProtecaoInvalida));
    }

    [Fact]
    public void LerDadosColetados_ClassificacaoNoLimite_ConfereValor()
    {
        JsonObject campo = Campo();
        campo["classificacaoProtecao"] = new string('A', CodigoDaClassificacaoDeProtecao.TamanhoMaximo);
        Conferir(Padrao, campo, (Item + ".classificacaoProtecao", DadoColetadoErrorCodes.ClassificacaoProtecaoInvalida));
    }

    [Fact]
    public void LerDadosColetados_ClassificacaoAcimaDoLimite_RecusaTamanho()
    {
        int limite = CodigoDaClassificacaoDeProtecao.TamanhoMaximo;
        JsonObject campo = Campo();
        campo["classificacaoProtecao"] = new string('A', limite + 1);
        IReadOnlyList<FieldError> causas = Conferir(Padrao, campo, (null, Malformado));
        causas[0].Error.Message.Should().Contain("dadosDosFormularios[0].classificacaoProtecao").And.Contain($"{limite + 1} caracteres").And.Contain($"no máximo {limite}");
    }

    [Fact]
    public void LerDadosColetados_TipoDeCampoForaDoVocabularioEExibicaoInvalida_PropagaAmbasCadaUmaNoSeuCaminho()
    {
        JsonObject campo = ComTipoDeCampoDesconhecido();
        campo["exibicao"] = CondicoesNoEnvelope.Invalidas(false, true);
        Conferir(Padrao, campo, (Item + ".tipoDeCampo", Malformado), (Item + ".exibicao[0][0].valor", CondicaoIncoerente));
    }

    [Fact]
    public void LerDadosColetados_TipoDeCampoForaDoVocabularioEExibicaoQueCitaOProprioDado_PropagaAmbas()
    {
        JsonObject campo = ComTipoDeCampoDesconhecido();
        campo["exibicao"] = new JsonArray(new JsonArray(CondicoesNoEnvelope.Condicao("IGUAL", JsonValue.Create("A"))));
        Conferir(Padrao, campo, (Item + ".tipoDeCampo", Malformado), (Item, ItemFormularioErrorCodes.RegraAutorreferente));
    }

    [Fact]
    public void LerDadosColetados_TipoDeCampoForaDoVocabularioComRestricoesEImpedimentoValidos_NaoGeraRecusaExtra()
    {
        JsonObject campo = ComTipoDeCampoDesconhecido();
        campo["restricoes"] = new JsonArray(Tamanho(1, 5), new JsonObject { ["tipo"] = "FAIXA_NUMERICA", ["minimo"] = "1.0000", ["maximo"] = "2.0000" });
        campo["impedimento"] = new JsonObject { ["mensagem"] = "Mensagem", ["quando"] = new JsonArray(new JsonArray(CondicoesNoEnvelope.Condicao("IGUAL", JsonValue.Create(true)))) };
        Conferir(Padrao, campo, (Item + ".tipoDeCampo", Malformado));
    }

    [Fact]
    public void LerDadosColetados_SoTipoDeCampoForaDoVocabulario_DevolveCodigoETextoDeSempre()
    {
        IReadOnlyList<FieldError> causas = Conferir(Padrao, ComTipoDeCampoDesconhecido(), (Item + ".tipoDeCampo", Malformado));
        causas[0].Error.Message.Should().StartWith($"'{Item}.tipoDeCampo' fora dos tipos de campo aceitos: ");
    }

    [Fact]
    public void LerDadosColetados_TipoDeCampoForaDoVocabularioEFormatoInvalido_NaoConfereOFormato()
    {
        JsonObject campo = ComTipoDeCampoDesconhecido();
        campo["formato"] = "FORMATO_FORA";
        Conferir(Padrao, campo, (Item + ".tipoDeCampo", Malformado));
    }

    [Fact]
    public void LerDadosColetados_TipoDeCampoForaDoVocabularioEValoresSelecionaveisNumericos_PropagaAmbas()
    {
        JsonObject campo = ComTipoDeCampoDesconhecido();
        campo["valoresSelecionaveis"] = 7;
        IReadOnlyList<FieldError> causas = Conferir(Padrao, campo, (Item + ".tipoDeCampo", Malformado), (null, Malformado));
        causas[1].Error.Message.Should().Contain($"{Item}.valoresSelecionaveis");
    }

    [Fact]
    public void LerDadosColetados_TipoDeCampoForaDoVocabularioEOpcoesDeLista_NaoLeAsOpcoes()
    {
        JsonObject campo = ComTipoDeCampoDesconhecido();
        campo["valoresSelecionaveis"] = new JsonArray();
        Conferir(Padrao, campo, (Item + ".tipoDeCampo", Malformado));
    }

    [Fact]
    public void LerDadosColetados_ComponenteForaDaFormaCanonica_RecusaUmaVezSo()
    {
        JsonObject campo = Campo();
        campo["componenteExibicao"] = " COMPONENTE_FORA";
        Conferir(Padrao, campo, (Item + ".componenteExibicao", Malformado));
    }

    [Fact]
    public void LerDadosColetados_ExibicaoInvalidaEValoresSelecionaveisInvalidos_RecusaDeFormatoPorUltimo()
    {
        JsonObject campo = ComExibicaoInvalida();
        campo["tipoDeCampo"] = "ESCOLHA_UNICA";
        campo["formato"] = null;
        IReadOnlyList<FieldError> causas = Conferir(Padrao, campo, (Item + ".exibicao[0][0].valor", CondicaoIncoerente), (null, Malformado));
        causas[1].Error.Message.Should().Contain($"{Item}.valoresSelecionaveis");
    }

    [Fact]
    public void LerDadosColetados_SoExibicaoInvalida_NaoGeraRecusaExtra()
    {
        Conferir(Padrao, ComExibicaoInvalida(), (Item + ".exibicao[0][0].valor", CondicaoIncoerente));
    }

    [Fact]
    public void LerDadosColetados_ExibicaoInvalidaETipoDaObrigatoriedadeForaDoFormato_EncerraOItemComAExibicaoAntes()
    {
        JsonObject campo = ComExibicaoInvalida();
        campo["obrigatoriedade"] = new JsonObject { ["tipo"] = "TIPO_INEXISTENTE", ["quando"] = null };
        IReadOnlyList<FieldError> causas = Conferir(Padrao, campo, (Item + ".exibicao[0][0].valor", CondicaoIncoerente), (null, Malformado));
        causas[1].Error.Message.Should().Contain($"{Item}.obrigatoriedade.tipo");
    }

    [Fact]
    public void LerDadosColetados_RestricaoRecusadaEDepoisRestricaoForaDoFormato_EncerraSemLerOImpedimento()
    {
        JsonObject campo = Campo();
        campo["restricoes"] = new JsonArray(Tamanho(5, 2), new JsonObject { ["tipo"] = "TIPO_INEXISTENTE" });
        campo["impedimento"] = ImpedimentoComCondicaoInvalida();
        IReadOnlyList<FieldError> causas = Conferir(Padrao, campo, (Item + ".restricoes[0]", "RestricaoValor.LimitesIncoerentes"), (null, Malformado));
        causas[1].Error.Message.Should().Contain($"{Item}.restricoes[1].tipo");
    }

    [Theory]
    [InlineData("hipoteseLegal", "HIPOTESE_FORA", "'dadosDosFormularios[0].hipoteseLegal' fora do vocabulário de hipóteses legais.")]
    [InlineData("formularioCodigo", "OUTRO_FORMULARIO", "'dadosDosFormularios[0].formularioCodigo' não é o código de um formulário do documento.")]
    [InlineData("componenteExibicao", " COMPONENTE_FORA", "'dadosDosFormularios[0].componenteExibicao' não está na forma canônica: sem espaço nas pontas e não vazio.")]
    public void LerDadosColetados_ItemComUmSoDefeitoDeVocabulario_DevolveCodigoETextoDeSempre(string chave, string valor, string mensagem)
    {
        JsonObject campo = Campo();
        campo[chave] = valor;
        IReadOnlyList<FieldError> causas = Conferir(Padrao, campo, ($"{Item}.{chave}", Malformado));
        causas[0].Error.Message.Should().Be(mensagem);
    }

    [Fact]
    public void LerDadosColetados_ImpedimentoForaDaInscricaoSozinho_DevolveCodigoETextoDeSempre()
    {
        JsonObject campo = Campo();
        campo["tipoDeCampo"] = "SIM_OU_NAO";
        campo["formato"] = null;
        campo["formularioCodigo"] = FormulariosDoDocumentoDeTeste.CodigoDaHabilitacao;
        campo["impedimento"] = new JsonObject { ["mensagem"] = "Mensagem", ["quando"] = new JsonArray(new JsonArray(CondicoesNoEnvelope.Condicao("IGUAL", JsonValue.Create(true)))) };
        IReadOnlyList<FieldError> causas = Conferir(FormulariosDoDocumentoDeTeste.ComFormularioForaDaInscricao(), campo, (Item + ".impedimento", Malformado));
        causas[0].Error.Message.Should().Be($"'{Item}.impedimento': Só o formulário de inscrição tem impedimento: ele impede a inscrição do candidato.");
    }

    [Fact]
    public void LerDadosColetados_ExibicaoQueCitaOProprioDado_RecusaPeloDominioNoItem()
    {
        JsonObject campo = Campo();
        campo["exibicao"] = new JsonArray(new JsonArray(CondicoesNoEnvelope.Condicao("IGUAL", JsonValue.Create("A"))));
        Conferir(Padrao, campo, (Item, ItemFormularioErrorCodes.RegraAutorreferente));
    }

    private static FormulariosDoDocumento Padrao => FormulariosDoDocumentoDeTeste.ComFormularios();

    private static JsonObject Campo() => GrupoNoEnvelope.Campo();

    private static JsonObject ComExibicaoInvalida()
    {
        JsonObject campo = Campo();
        campo["exibicao"] = CondicoesNoEnvelope.Invalidas(false, true);
        return campo;
    }

    private static JsonObject ComTipoDeCampoDesconhecido()
    {
        JsonObject campo = Campo();
        campo["tipoDeCampo"] = "TIPO_INEXISTENTE";
        return campo;
    }

    private static JsonObject Tamanho(int minimo, int maximo) => new() { ["tipo"] = "TAMANHO_TEXTO", ["minimo"] = minimo, ["maximo"] = maximo };

    private static JsonObject OpcoesComCondicaoInvalida() => new()
    {
        ["tipo"] = "OPCOES_PERMITIDAS",
        ["entradas"] = new JsonArray(new JsonObject { ["quando"] = CondicoesNoEnvelope.Invalidas(false, true), ["valores"] = new JsonArray("A") }),
    };

    private static JsonObject ImpedimentoComCondicaoInvalida() => new() { ["mensagem"] = "Mensagem", ["quando"] = CondicoesNoEnvelope.Invalidas(false, true) };

    private static IReadOnlyList<FieldError> Conferir(FormulariosDoDocumento formularios, JsonObject campo, params (string? Campo, string Codigo)[] esperadas)
    {
        JsonObject documento = new() { ["dadosDosFormularios"] = new JsonArray(campo) };
        LeitorEnvelope leitor = new();
        LeituraDosDados.LerDadosColetados(leitor, documento, formularios);
        IReadOnlyList<FieldError> causas = leitor.Falha<object>().Errors;

        causas.Select(static causa => (causa.Field, causa.Error.Code)).Should().Equal(esperadas.Select(static e => (e.Campo, e.Codigo)));
        causas.Should().OnlyHaveUniqueItems();
        causas.Where(static causa => causa.Field is not null).Should().OnlyContain(causa => CaminhoNoDocumento.Existe(documento, causa.Field!));
        foreach (string valor in ValoresInjetados)
        {
            causas.Should().OnlyContain(causa => !causa.Error.Message.Contains(valor) && (causa.Field == null || !causa.Field.Contains(valor)));
        }

        return causas;
    }
}
