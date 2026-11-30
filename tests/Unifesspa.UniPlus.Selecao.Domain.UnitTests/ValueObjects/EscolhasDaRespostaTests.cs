namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class EscolhasDaRespostaTests
{
    private static readonly DefinicaoDaResposta Definicao = new(TipoDoValorDeResposta.Opcao, true, false)
    {
        PossuiOpcoesDeclaradas = true,
        QuantidadeMaximaDeEscolhas = 2,
        OpcoesPermitidas = new HashSet<string>(["A", "B", "C", "X"], StringComparer.Ordinal),
    };

    private static List<FieldError> Conferir(string json) => PreenchimentoDoCandidato.ConferirValores(
        new Dictionary<string, JsonElement> { ["DADO"] = JsonDocument.Parse(json).RootElement.Clone() },
        new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(),
        new Dictionary<string, DefinicaoDaResposta> { ["DADO"] = Definicao }, new Dictionary<string, IReadOnlySet<string>>());

    [Theory]
    [InlineData("[\"Z\",\"Z\",\"A\"]")]
    [InlineData("[\"Z\",1]")]
    [InlineData("[]")]
    public void ConferirValores_Envio_ResultadoCompletoIgualAoPortavel(string json)
    {
        JsonElement valor = JsonDocument.Parse(json).RootElement.Clone();
        Dictionary<string, JsonElement> respostas = new() { ["DADO"] = valor };
        DefinicaoDaResposta definicao = Definicao with { QuantidadeMinimaDeEscolhas = 5 };
        List<FieldError> servidor = PreenchimentoDoCandidato.ConferirValores(respostas,
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(),
            new Dictionary<string, DefinicaoDaResposta> { ["DADO"] = definicao }, new Dictionary<string, IReadOnlySet<string>>(), envio: true);
        Result<AvaliacaoFormulario> resultado = AvaliarPortavel(respostas);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.RecusasDasEscolhas.Should().Equal(servidor);
    }

    private static Result<AvaliacaoFormulario> AvaliarPortavel(Dictionary<string, JsonElement> respostas)
    {
        ItemPortavel item = new("DADO", new RegrasDoCampoInput(new ObrigatoriedadeInput("NUNCA", null), null, [], null), ["A", "B", "C", "X"])
        { Multivalorado = true, QuantidadeMinimaDeEscolhas = 5, QuantidadeMaximaDeEscolhas = 2 };
        FormularioPortavel formulario = new([new PaginaPortavel("PAGINA", [item], [], null)], [], [], []);
        EntradaAvaliacaoFormulario entrada = EntradaAvaliacaoFormulario.SoComRespostas(respostas) with { Envio = new(DateTimeOffset.UnixEpoch, TimeZoneInfo.Utc) };
        return formulario.Avaliar(entrada);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConferirValores_SemOfertaEOrdemInversa_IgualAoPortavel(bool envio)
    {
        Dictionary<string, JsonElement> respostas = new() { ["SEGUNDO"] = JsonSerializer.SerializeToElement(new object[] { "A", 1 }), ["PRIMEIRO"] = JsonSerializer.SerializeToElement(new object[] { "B", 2 }) };
        RegrasDoCampoInput regras = new(new ObrigatoriedadeInput("NUNCA", null), null, [], null);
        ItemPortavel primeiro = new("PRIMEIRO", regras) { Multivalorado = true, CampoDeEscolha = true };
        ItemPortavel segundo = new("SEGUNDO", regras) { Multivalorado = true, CampoDeEscolha = true };
        FormularioPortavel formulario = new([new PaginaPortavel("PAGINA", [primeiro, segundo], [])], [], [], []);
        EntradaAvaliacaoFormulario entrada = EntradaAvaliacaoFormulario.SoComRespostas(respostas) with { Envio = envio ? new(DateTimeOffset.UnixEpoch, TimeZoneInfo.Utc) : null };
        AvaliacaoFormulario avaliacao = formulario.Avaliar(entrada).Value!;
        List<FieldError> servidor = ConferirSemOferta(respostas, envio);
        List<FieldError> ordenadas = PreenchimentoDoCandidato.SemRecusasDeValoresOcultos(servidor, avaliacao);
        ordenadas.Select(static e => e.Field).Should().Equal("PRIMEIRO", "SEGUNDO");
        avaliacao.RecusasDasEscolhas.Should().Equal(ordenadas);
    }

    private static List<FieldError> ConferirSemOferta(Dictionary<string, JsonElement> respostas, bool envio)
    {
        DefinicaoDaResposta definicao = Definicao with { OpcoesPermitidas = null, PossuiOpcoesDeclaradas = false };
        Dictionary<string, DefinicaoDaResposta> definicoes = new() { ["PRIMEIRO"] = definicao, ["SEGUNDO"] = definicao };
        return PreenchimentoDoCandidato.ConferirValores(respostas, new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(),
            definicoes, new Dictionary<string, IReadOnlySet<string>>(), envio);
    }

    [Fact]
    public void ConferirValores_OpcoesNaoPermitidasERepetidas_RecusaPorPosicaoEmOrdem()
    {
        IReadOnlyList<FieldError> erros = Conferir("[\"Z\",\"Z\",\"A\"]");
        erros.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("DADO[0]", InscricaoErrorCodes.OpcaoNaoPermitida),
            ("DADO[1]", InscricaoErrorCodes.OpcaoNaoPermitida),
            ("DADO[1]", InscricaoErrorCodes.ValorRepetido),
            ("DADO", InscricaoErrorCodes.QuantidadeAcimaDoMaximo));
    }

    [Fact]
    public void ConferirValores_TipoInvalido_CortaDemaisRecusas() =>
        Conferir("[\"X\", 1, \"X\"]").Should().ContainSingle(e => e.Error.Code == InscricaoErrorCodes.ValorForaDoTipo);

    [Fact]
    public void ConferirValores_OpcoesRepetidasEExcesso_RespeitaOrdemEPosicoes()
    {
        IReadOnlyList<FieldError> erros = Conferir("[\"X\",\"X\",\"X\"]");
        erros.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("DADO[1]", InscricaoErrorCodes.ValorRepetido),
            ("DADO[2]", InscricaoErrorCodes.ValorRepetido), ("DADO", InscricaoErrorCodes.QuantidadeAcimaDoMaximo));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("[\"A\"]")]
    [InlineData("[\"A\",\"B\"]")]
    public void ConferirValores_AteOMaximo_Aceita(string json) => Conferir(json).Should().BeEmpty();

    [Fact]
    public void ConferirValores_UmAcimaDoMaximo_Recusa() =>
        Conferir("[\"A\",\"B\",\"C\"]").Should().ContainSingle(e => e.Error.Code == InscricaoErrorCodes.QuantidadeAcimaDoMaximo);

    [Theory]
    [InlineData("null")]
    [InlineData("\"A\"")]
    public void ConferirValores_OpcaoEscalarNulaOuOfertada_Aceita(string json) =>
        ConferirEscalar(json, Definicao with { Multivalorado = false }).Should().BeEmpty();

    [Fact]
    public void ConferirValores_OpcaoEscalarForaDaOferta_Recusa() =>
        ConferirEscalar("\"Z\"", Definicao with { Multivalorado = false })
            .Should().ContainSingle(e => e.Field == "DADO" && e.Error.Code == InscricaoErrorCodes.OpcaoNaoPermitida);

    [Fact]
    public void ConferirValores_SemOfertaDeclarada_AceitaOpcao() =>
        ConferirEscalar("\"Z\"", Definicao with { Multivalorado = false, OpcoesPermitidas = null, PossuiOpcoesDeclaradas = false })
            .Should().BeEmpty();

    [Fact]
    public void ConferirValores_OpcaoForaDaOfertaNoGrupo_RecusaComCaminho()
    {
        OcorrenciaDeGrupoInscricao ocorrencia = new("membro-1", new Dictionary<string, JsonElement> { ["DADO"] = JsonSerializer.SerializeToElement("Z") });
        List<FieldError> erros = PreenchimentoDoCandidato.ConferirValores(new Dictionary<string, JsonElement>(),
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> { ["GRUPO"] = [ocorrencia] },
            new Dictionary<string, DefinicaoDaResposta> { ["DADO"] = Definicao with { Multivalorado = false } },
            new Dictionary<string, IReadOnlySet<string>> { ["GRUPO"] = new HashSet<string>(["DADO"], StringComparer.Ordinal) });
        erros.Should().ContainSingle(e => e.Field == "GRUPO.membro-1.DADO" && e.Error.Code == InscricaoErrorCodes.OpcaoNaoPermitida);
    }

    private static List<FieldError> ConferirEscalar(string json, DefinicaoDaResposta definicao) => PreenchimentoDoCandidato.ConferirValores(
        new Dictionary<string, JsonElement> { ["DADO"] = JsonDocument.Parse(json).RootElement.Clone() },
        new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(),
        new Dictionary<string, DefinicaoDaResposta> { ["DADO"] = definicao }, new Dictionary<string, IReadOnlySet<string>>());
}
