namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

public sealed class ChavesDasExigenciasNoEnvelopeTests
{
    internal static JsonObject Exigencia() => JsonNode.Parse("""
        {"chave":"exigencia_identidade_2","exigenciaId":"11111111-1111-4111-8111-111111111111",
         "tipoDocumentoOrigemId":"22222222-2222-4222-8222-222222222222","tipoDocumentoCodigo":"IDENTIDADE",
         "tipoDocumentoNome":"Identidade","tipoDocumentoCategoria":"PESSOAL","classificacaoProtecao":"PESSOAL",
         "finalidadeTratamento":"Comprovação","hipoteseLegal":"Obrigação legal","dadosComprovados":[],
         "exigidoNaFaseId":"33333333-3333-4333-8333-333333333333","exigidoNaEtapaId":null,
         "formularioCodigo":"INSCRICAO","aplicabilidade":"GERAL","obrigatorio":true,"consequenciaDoDescumprimento":null,
         "condicoes":null,"basesLegais":[],"prazoDeEmissao":null,"validade":null,
         "formatosPermitidos":{"qualquer":true,"lista":null},"tamanhoMaximoBytes":null,"modelo":null,"exigenciaDeEnvioChave":null}
        """)!.AsObject();

    internal static IReadOnlyList<DocumentoExigido> Ler(LeitorEnvelope leitor, params JsonObject[] exigencias) =>
        LeituraDasExigencias.LerExigencias(leitor, new JsonObject { ["exigencias"] = new JsonArray(exigencias) });

    [Fact]
    public void Ler_ChaveInformada_PreservaNaExigencia()
    {
        LeitorEnvelope leitor = new();
        IReadOnlyList<DocumentoExigido> exigencias = Ler(leitor, Exigencia());

        leitor.Falhou.Should().BeFalse();
        exigencias.Should().ContainSingle().Which.Chave.Valor.Should().Be("exigencia_identidade_2");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Exigencia")]
    [InlineData("exigencia__identidade")]
    public void Ler_ChaveAusenteOuMalformada_Recusa(string? chave)
    {
        JsonObject exigencia = Exigencia();
        if (chave is null)
        {
            exigencia.Remove("chave");
        }
        else
        {
            exigencia["chave"] = chave;
        }

        LeitorEnvelope leitor = new();
        Ler(leitor, exigencia);
        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain("chave");
    }

    [Theory]
    [InlineData("0.0.59")]
    [InlineData("0.0.65")]
    public void Ler_VersaoAnteriorAoVinculoDeEnvio_LeSemOCampo(string versao)
    {
        JsonObject exigencia = Exigencia();
        exigencia.Remove("exigenciaDeEnvioChave");
        LeitorEnvelope leitor = new(versao);

        IReadOnlyList<DocumentoExigido> lidas = Ler(leitor, exigencia);

        leitor.Falhou.Should().BeFalse();
        lidas.Should().ContainSingle().Which.ExigenciaDeEnvioChave.Should().BeNull();
    }

    [Fact]
    public void Ler_VersaoAnteriorComOCampoDoVinculo_Recusa()
    {
        LeitorEnvelope leitor = new("0.0.65");

        Ler(leitor, Exigencia());

        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain("exigenciaDeEnvioChave");
    }

    [Fact]
    public void Ler_VinculoDeEnvio_PreservaAChaveIndicada()
    {
        JsonObject exigencia = Exigencia();
        exigencia["exigenciaDeEnvioChave"] = "historico_geral";
        LeitorEnvelope leitor = new();

        IReadOnlyList<DocumentoExigido> lidas = Ler(leitor, exigencia);

        leitor.Falhou.Should().BeFalse();
        lidas.Should().ContainSingle().Which.ExigenciaDeEnvioChave!.Value.Valor.Should().Be("historico_geral");
    }

    [Fact]
    public void Ler_VinculoDeEnvioComChaveMalformada_Recusa()
    {
        JsonObject exigencia = Exigencia();
        exigencia["exigenciaDeEnvioChave"] = "Historico";
        LeitorEnvelope leitor = new();

        Ler(leitor, exigencia);

        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Message.Should().Contain("exigenciaDeEnvioChave");
    }

    [Fact]
    public void Ler_ChaveRepetida_Recusa()
    {
        const string valor = "chave_exemplo_repetida";
        JsonObject exigencia = Exigencia();
        exigencia["chave"] = valor;
        LeitorEnvelope leitor = new();
        Ler(leitor, exigencia, exigencia.DeepClone().AsObject());

        leitor.Falhou.Should().BeTrue();
        leitor.Erro.Code.Should().Be("EnvelopeCodec.EnvelopeMalformado");
        leitor.Erro.Message.Should().Contain("exigencias").And.Contain("a chave aparece mais de uma vez").And.NotContain(valor);
        leitor.Falha<object>().Errors.Should().ContainSingle().Which.Field.Should().BeNull();
    }
}
