namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization.ApoioDoGrupoNoEnvelope;

public sealed class RecusasAcumuladasDoGrupoNoEnvelopeTests
{
    private const string CodigoDoDadoRecusado = "EXEMPLO_DADO_RECUSADO";
    private const string OutroFormulario = "OUTRO_FORMULARIO";
    private static readonly string[] ValoresInjetados = ["VALOR_FICTICIO_X", OutroFormulario, "codigo-fora-do-formato", CodigoDoDadoRecusado, "OUTRA_SECAO"];
    private static readonly DomainError FormularioDesconhecido = new(ErrosCodecEnvelope.EnvelopeMalformado, $"'{Grupo}.formularioCodigo' não é o código de um formulário do documento.");
    private static readonly DomainError CampoDeOutroFormulario = new(ErrosCodecEnvelope.EnvelopeMalformado, $"'{Grupo}.subitens': um campo tem formulário próprio, mas o campo do grupo segue o formulário do grupo.");
    private static readonly DomainError CondicaoIncoerente = new("CondicaoDnf.FormaIncoerenteComOperador", "Os operadores IGUAL, DIFERENTE, MAIOR_IGUAL e MENOR_IGUAL exigem um valor JSON escalar não branco.");
    private static readonly DomainError SecaoPropria = new(GrupoFormularioErrorCodes.CampoComSecaoPropria, "O campo segue a seção do grupo e não declara seção própria.");

    [Fact]
    public void LerGruposColetados_ExibicaoInvalidaEOrdemNegativa_PropagaAmbasCadaUmaNoSeuCaminho()
    {
        JsonObject grupo = GrupoComExibicaoInvalida();
        grupo["ordem"] = -1;
        Conferir(grupo, [(Grupo + ".exibicao[0][0].valor", CondicaoIncoerente), (Grupo + ".ordem", OrdemNegativa)], ValoresInjetados);
    }

    [Fact]
    public void LerGruposColetados_ExibicaoInvalidaELimiteDeOcorrenciasIncoerente_PropagaAmbas()
    {
        JsonObject grupo = GrupoComExibicaoInvalida();
        grupo["minimo"] = 3;
        grupo["maximo"] = 2;
        Conferir(grupo, [(Grupo + ".exibicao[0][0].valor", CondicaoIncoerente), (Grupo, DoDominio(GrupoFormularioErrorCodes.ContagemIncoerente))], ValoresInjetados);
    }

    [Fact]
    public void LerGruposColetados_ExibicaoInvalidaECodigoForaDoFormato_PropagaAmbas()
    {
        JsonObject grupo = GrupoComExibicaoInvalida();
        grupo["codigo"] = "codigo-fora-do-formato";
        Conferir(grupo, [(Grupo + ".exibicao[0][0].valor", CondicaoIncoerente), (Grupo + ".codigo", DoDominio(GrupoFormularioErrorCodes.CodigoInvalido))], ValoresInjetados);
    }

    [Fact]
    public void LerGruposColetados_ExibicaoEObrigatoriedadeInvalidas_PropagaAmbasCadaUmaNoSeuCaminho()
    {
        JsonObject grupo = GrupoComExibicaoInvalida();
        grupo["obrigatoriedade"] = new JsonObject { ["tipo"] = "QUANDO", ["quando"] = CondicoesNoEnvelope.Invalidas(false, true) };
        Conferir(grupo, [(Grupo + ".exibicao[0][0].valor", CondicaoIncoerente), (Grupo + ".obrigatoriedade.quando[0][0].valor", CondicaoIncoerente)], ValoresInjetados);
    }

    [Fact]
    public void LerGruposColetados_SoObrigatoriedadeInvalida_NaoAcusaRegraQueCitaOGrupo()
    {
        JsonObject grupo = GrupoNoEnvelope.Grupo(GrupoNoEnvelope.Campo());
        grupo["obrigatoriedade"] = new JsonObject { ["tipo"] = "QUANDO", ["quando"] = CondicoesNoEnvelope.Invalidas(false, true) };
        Conferir(grupo, [(Grupo + ".obrigatoriedade.quando[0][0].valor", CondicaoIncoerente)], ValoresInjetados);
    }

    [Fact]
    public void LerGruposColetados_SoExibicaoInvalida_NaoGeraRecusaExtra()
    {
        Conferir(GrupoComExibicaoInvalida(), [(Grupo + ".exibicao[0][0].valor", CondicaoIncoerente)], ValoresInjetados);
    }

    [Fact]
    public void LerGruposColetados_ExibicaoInvalidaECampoRecusado_PropagaAsCausasDoGrupoAntesDasDoCampo()
    {
        JsonObject campo = GrupoNoEnvelope.Campo();
        campo["tipoDeCampo"] = "TIPO_INEXISTENTE";
        JsonObject grupo = GrupoNoEnvelope.Grupo(campo);
        grupo["exibicao"] = CondicoesNoEnvelope.Invalidas(false, true);
        JsonObject documento = GrupoNoEnvelope.Documento(grupo);
        IReadOnlyList<FieldError> causas = Ler(documento);

        causas.Should().HaveCount(2);
        causas[0].Should().Be(new FieldError(Grupo + ".exibicao[0][0].valor", CondicaoIncoerente));
        causas[1].Error.Code.Should().Be(ErrosCodecEnvelope.EnvelopeMalformado);
        causas[1].Error.Message.Should().Contain("subitens[0].tipoDeCampo");
        causas[1].Error.Message.Should().NotContain("TIPO_INEXISTENTE");
    }

    [Fact]
    public void LerGruposColetados_CampoComSecaoPropria_RecusaUmaVezSoNoCampo()
    {
        JsonObject campo = GrupoNoEnvelope.Campo(CodigoDoDadoRecusado);
        campo["paginaCodigo"] = "OUTRA_SECAO";
        Conferir(GrupoNoEnvelope.Grupo(campo), [(Grupo + ".subitens[0].paginaCodigo", SecaoPropria)], ValoresInjetados);
    }

    [Fact]
    public void LerGruposColetados_CampoComImpedimento_RecusaUmaVezSoNoImpedimentoDoCampo()
    {
        JsonObject campo = GrupoNoEnvelope.Campo(CodigoDoDadoRecusado);
        campo["tipoDeCampo"] = "SIM_OU_NAO";
        campo["formato"] = null;
        JsonObject condicao = CondicoesNoEnvelope.Condicao("IGUAL", JsonValue.Create(true));
        condicao["codigoDoDado"] = CodigoDoDadoRecusado;
        campo["impedimento"] = new JsonObject { ["mensagem"] = "Mensagem", ["quando"] = new JsonArray(new JsonArray(condicao)) };
        Conferir(GrupoNoEnvelope.Grupo(campo), [(Grupo + ".subitens[0].impedimento", ApoioDoGrupoNoEnvelope.DoDominio(GrupoFormularioErrorCodes.CampoComImpedimento))], ValoresInjetados);
    }

    [Fact]
    public void LerGruposColetados_OpcoesDeParentescoSemOProprioCandidato_RecusaUmaVezSoNasRestricoesDoCampo()
    {
        JsonObject parentesco = GrupoNoEnvelope.Campo("PARENTESCO_MEMBRO_FAMILIA");
        parentesco["tipoDeCampo"] = "ESCOLHA_UNICA";
        parentesco["formato"] = null;
        parentesco["valoresSelecionaveis"] = new JsonArray(
            new JsonObject { ["valorCodigo"] = "PAI", ["descricao"] = null, ["orientacao"] = null, ["ordem"] = 0 });
        parentesco["restricoes"] = new JsonArray(new JsonObject
        {
            ["tipo"] = "OPCOES_PERMITIDAS",
            ["entradas"] = new JsonArray(new JsonObject { ["quando"] = null, ["valores"] = new JsonArray("PAI") }),
        });
        JsonObject grupo = GrupoNoEnvelope.Grupo(parentesco);
        grupo["incluiCandidato"] = true;
        Conferir(grupo, [(Grupo + ".subitens[0].restricoes", ApoioDoGrupoNoEnvelope.DoDominio(GrupoFormularioErrorCodes.CandidatoComoMembroIncompleto))], ValoresInjetados);
    }

    [Fact]
    public void LerGruposColetados_CampoDeOutroFormulario_RecusaSemExcecaoEPodeSairComAExibicao()
    {
        JsonObject campo = GrupoNoEnvelope.Campo();
        campo["formularioCodigo"] = FormulariosDoDocumentoDeTeste.CodigoDaHabilitacao;
        JsonObject grupo = GrupoNoEnvelope.Grupo(campo);
        grupo["exibicao"] = CondicoesNoEnvelope.Invalidas(false, true);
        DomainError esperado = new(ErrosCodecEnvelope.EnvelopeMalformado, $"'{Grupo}.subitens': um campo tem formulário próprio, mas o campo do grupo segue o formulário do grupo.");
        Conferir(grupo, [(Grupo + ".exibicao[0][0].valor", CondicaoIncoerente), (Grupo + ".subitens", esperado)], ValoresInjetados);
    }

    [Fact]
    public void LerGruposColetados_RegraQueCitaOGrupoComExibicaoValida_AcusaSemRepetirOCodigoDoDado()
    {
        JsonObject grupo = GrupoNoEnvelope.Grupo(GrupoNoEnvelope.Campo());
        grupo["exibicao"] = new JsonArray(new JsonArray(CondicoesNoEnvelope.Condicao("IGUAL", JsonValue.Create("A"))));
        JsonObject documento = GrupoNoEnvelope.Documento(grupo);
        IReadOnlyList<FieldError> causas = Ler(documento);

        causas.Should().ContainSingle().Which.Error.Code.Should().Be(GrupoFormularioErrorCodes.RegraAutorreferente);
        causas[0].Error.Message.Should().NotContain("DADO");
        ConferirCausas(documento, causas, ValoresInjetados);
    }

    [Fact]
    public void LerGruposColetados_TipoDaObrigatoriedadeForaDoFormatoComExibicaoInvalida_EncerraOItemComAExibicaoAntes()
    {
        JsonObject grupo = GrupoComExibicaoInvalida();
        grupo["obrigatoriedade"] = new JsonObject { ["tipo"] = "TIPO_INEXISTENTE", ["quando"] = null };
        IReadOnlyList<FieldError> causas = Ler(GrupoNoEnvelope.Documento(grupo));

        causas.Should().HaveCount(2);
        causas[0].Should().Be(new FieldError(Grupo + ".exibicao[0][0].valor", CondicaoIncoerente));
        causas[1].Error.Code.Should().Be(ErrosCodecEnvelope.EnvelopeMalformado);
        causas[1].Error.Message.Should().Contain("obrigatoriedade.tipo");
    }

    [Fact]
    public void LerGruposColetados_FormularioDesconhecidoEOrdemNegativa_PropagaAmbasCadaUmaNoSeuCaminho()
    {
        JsonObject grupo = GrupoComFormularioDesconhecido();
        grupo["ordem"] = -1;
        Conferir(grupo, [(Grupo + ".formularioCodigo", FormularioDesconhecido), (Grupo + ".ordem", OrdemNegativa)], ValoresInjetados);
    }

    [Fact]
    public void LerGruposColetados_FormularioDesconhecidoEExibicaoInvalida_PropagaAmbas()
    {
        JsonObject grupo = GrupoComFormularioDesconhecido();
        grupo["exibicao"] = CondicoesNoEnvelope.Invalidas(false, true);
        Conferir(grupo, [(Grupo + ".formularioCodigo", FormularioDesconhecido), (Grupo + ".exibicao[0][0].valor", CondicaoIncoerente)], ValoresInjetados);
    }

    [Fact]
    public void LerGruposColetados_FormularioDesconhecidoELimiteDeOcorrenciasIncoerente_PropagaAmbas()
    {
        JsonObject grupo = GrupoComFormularioDesconhecido();
        grupo["minimo"] = 3;
        grupo["maximo"] = 2;
        Conferir(grupo, [(Grupo + ".formularioCodigo", FormularioDesconhecido), (Grupo, DoDominio(GrupoFormularioErrorCodes.ContagemIncoerente))], ValoresInjetados);
    }

    [Fact]
    public void LerGruposColetados_FormularioDesconhecidoECampoRecusado_PropagaAsCausasDoGrupoAntesDasDoCampo()
    {
        JsonObject campo = GrupoNoEnvelope.Campo();
        campo["tipoDeCampo"] = "TIPO_INEXISTENTE";
        JsonObject grupo = GrupoNoEnvelope.Grupo(campo);
        grupo["formularioCodigo"] = OutroFormulario;
        IReadOnlyList<FieldError> causas = Ler(GrupoNoEnvelope.Documento(grupo));

        causas.Should().HaveCount(2);
        causas[0].Should().Be(new FieldError(Grupo + ".formularioCodigo", FormularioDesconhecido));
        causas[1].Error.Message.Should().Contain("subitens[0].tipoDeCampo");
        causas[1].Error.Message.Should().NotContain("TIPO_INEXISTENTE");
    }

    [Fact]
    public void LerGruposColetados_FormularioDesconhecidoECampoDeOutroFormulario_RecusaSoOFormularioSemExcecao()
    {
        JsonObject campo = GrupoNoEnvelope.Campo();
        campo["formularioCodigo"] = FormulariosDoDocumentoDeTeste.CodigoDaHabilitacao;
        JsonObject grupo = GrupoNoEnvelope.Grupo(campo);
        grupo["formularioCodigo"] = OutroFormulario;
        Conferir(grupo, [(Grupo + ".formularioCodigo", FormularioDesconhecido)], ValoresInjetados);
    }

    [Fact]
    public void LerGruposColetados_FormularioDesconhecidoECamposDeFormulariosDiferentes_RecusaSoOFormularioSemExcecao()
    {
        JsonObject daHabilitacao = GrupoNoEnvelope.Campo("OUTRO_DADO");
        daHabilitacao["formularioCodigo"] = FormulariosDoDocumentoDeTeste.CodigoDaHabilitacao;
        JsonObject grupo = GrupoNoEnvelope.Grupo(GrupoNoEnvelope.Campo(), daHabilitacao);
        grupo["formularioCodigo"] = OutroFormulario;
        Conferir(grupo, [(Grupo + ".formularioCodigo", FormularioDesconhecido)], ValoresInjetados);
    }

    [Fact]
    public void LerGruposColetados_SoFormularioDesconhecido_DevolveUmaRecusaComCodigoETextoDeSempre()
    {
        Conferir(GrupoComFormularioDesconhecido(), [(Grupo + ".formularioCodigo", FormularioDesconhecido)], ValoresInjetados);
    }

    [Fact]
    public void LerGruposColetados_CampoDeOutroFormularioEOrdemNegativa_PropagaAmbasCadaUmaNoSeuCaminho()
    {
        JsonObject grupo = GrupoComCampoDeOutroFormulario();
        grupo["ordem"] = -1;
        Conferir(grupo, [(Grupo + ".subitens", CampoDeOutroFormulario), (Grupo + ".ordem", OrdemNegativa)], ValoresInjetados);
    }

    [Fact]
    public void LerGruposColetados_CampoDeOutroFormularioECodigoForaDoFormato_PropagaAmbas()
    {
        JsonObject grupo = GrupoComCampoDeOutroFormulario();
        grupo["codigo"] = "codigo-fora-do-formato";
        Conferir(grupo, [(Grupo + ".subitens", CampoDeOutroFormulario), (Grupo + ".codigo", DoDominio(GrupoFormularioErrorCodes.CodigoInvalido))], ValoresInjetados);
    }

    [Fact]
    public void LerGruposColetados_CampoDeOutroFormularioELimiteDeOcorrenciasIncoerente_PropagaAmbas()
    {
        JsonObject grupo = GrupoComCampoDeOutroFormulario();
        grupo["minimo"] = 3;
        grupo["maximo"] = 2;
        Conferir(grupo, [(Grupo + ".subitens", CampoDeOutroFormulario), (Grupo, DoDominio(GrupoFormularioErrorCodes.ContagemIncoerente))], ValoresInjetados);
    }

    [Fact]
    public void LerGruposColetados_CampoDeOutroFormularioERegraQueCitaOGrupo_PropagaAmbas()
    {
        JsonObject grupo = GrupoComCampoDeOutroFormulario();
        grupo["exibicao"] = new JsonArray(new JsonArray(CondicoesNoEnvelope.Condicao("IGUAL", JsonValue.Create("A"))));
        Conferir(grupo, [(Grupo + ".subitens", CampoDeOutroFormulario), (Grupo, DoDominio(GrupoFormularioErrorCodes.RegraAutorreferente))], ValoresInjetados);
    }

    [Fact]
    public void LerGruposColetados_CampoDeOutroFormularioEComSecaoPropria_PropagaAmbasCadaUmaNoSeuCaminho()
    {
        JsonObject campo = GrupoNoEnvelope.Campo(CodigoDoDadoRecusado);
        campo["formularioCodigo"] = FormulariosDoDocumentoDeTeste.CodigoDaHabilitacao;
        campo["paginaCodigo"] = "OUTRA_SECAO";
        Conferir(GrupoNoEnvelope.Grupo(campo), [(Grupo + ".subitens", CampoDeOutroFormulario), (Grupo + ".subitens[0].paginaCodigo", SecaoPropria)], ValoresInjetados);
    }

    [Fact]
    public void LerGruposColetados_SoCampoDeOutroFormulario_DevolveUmaRecusaSemExcecao()
    {
        Conferir(GrupoComCampoDeOutroFormulario(), [(Grupo + ".subitens", CampoDeOutroFormulario)], ValoresInjetados);
    }

    private static JsonObject GrupoComFormularioDesconhecido()
    {
        JsonObject grupo = GrupoNoEnvelope.Grupo(GrupoNoEnvelope.Campo());
        grupo["formularioCodigo"] = OutroFormulario;
        return grupo;
    }

    private static JsonObject GrupoComCampoDeOutroFormulario()
    {
        JsonObject campo = GrupoNoEnvelope.Campo();
        campo["formularioCodigo"] = FormulariosDoDocumentoDeTeste.CodigoDaHabilitacao;
        return GrupoNoEnvelope.Grupo(campo);
    }

    private static JsonObject GrupoComExibicaoInvalida()
    {
        JsonObject grupo = GrupoNoEnvelope.Grupo(GrupoNoEnvelope.Campo());
        grupo["exibicao"] = CondicoesNoEnvelope.Invalidas(false, true);
        return grupo;
    }
}
