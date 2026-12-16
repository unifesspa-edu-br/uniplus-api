namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A forma de abertura do recurso, nos parâmetros do recurso da fase e no da etapa: chave obrigatória na versão 0.0.60, com null
/// explícito e sem rótulo quando não declarada, recusada na versão 0.0.59 e com o rótulo congelado em contexto.
/// </summary>
public sealed class FormaDeAberturaDoRecursoNoEnvelopeTests
{
    private const string Chave = FormaDeAberturaDoRecursoNoEnvelope.Chave;
    private const string Codigo = "RESULTADO_PRELIMINAR_CONSOLIDADO";

    private static readonly Guid Ancora = Guid.Parse("0197a0c1-0000-7000-8000-000000000001");
    private static readonly ReferenciaRegra Regra = ReferenciaRegra.De(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "v1", new string('a', 64));

    private static ParametrosDeclaradosDoRecurso Declarados(string? forma) =>
        ParametrosDoRecursoDeTeste.Declarados(48m, UnidadePrazo.Horas) with { FormularioCodigo = "RECURSO", FormaDeAberturaDoRecurso = forma };

    private static JsonObject DaFase(string? forma) => Reler(SerializacaoDoCronograma.SerializarRegraRecursoFase(
        RegraRecursoFase.Criar(Regra, Declarados(forma), Ancora).Value!));

    private static JsonObject DaEtapa(string? forma) => Reler(SerializacaoDasEtapas.SerializarRecurso(
        RecursoDaEtapa.Criar(Regra, Declarados(forma), Ancora).Value!));

    private static JsonObject Reler(JsonObject recurso) => JsonNode.Parse(recurso.ToJsonString())!.AsObject();

    private static JsonObject FaseCom(JsonObject regra) => new() { ["regraRecurso"] = regra };

    private static JsonObject EtapaCom(JsonObject recurso) => new() { ["recursos"] = new JsonArray(recurso) };

    private static RegraRecursoFase? LerFase(LeitorEnvelope leitor, JsonObject regra) =>
        LeituraDosPrazosDeRecurso.LerRegraRecursoFase(leitor, FaseCom(regra), "fases[0]");

    private static List<RecursoDaEtapa>? LerEtapa(LeitorEnvelope leitor, JsonObject recurso) =>
        LeituraDosRecursosDaEtapa.Ler(leitor, EtapaCom(recurso), "etapas[0]");

    [Fact(DisplayName = "A fase com a forma escreve código e rótulo e volta igual")]
    public void Fase_ComForma_EscreveCodigoERotuloEVoltaIgual()
    {
        JsonObject regra = DaFase(Codigo);
        JsonObject parametros = regra["parametros"]!.AsObject();
        parametros[Chave]!.GetValue<string>().Should().Be(Codigo);
        parametros["contexto"]![$"{Chave}Rotulo"]!.GetValue<string>().Should().Be("Resultado preliminar consolidado");
        LeitorEnvelope leitor = new();

        RegraRecursoFase? lida = LerFase(leitor, regra);

        leitor.Falhou.Should().BeFalse();
        lida!.Parametros.FormaDeAbertura.Should().Be(FormaDeAberturaDoRecurso.ResultadoPreliminarConsolidado);
    }

    [Fact(DisplayName = "A fase com a forma escreve código e rótulo e volta igual")]
    public void Fase_ComForma_EscreveCodigoERotuloEVoltaIgual_PorBanca()
    {
        JsonObject regra = DaFase("RESULTADO_POR_BANCA");
        JsonObject parametros = regra["parametros"]!.AsObject();
        parametros[Chave]!.GetValue<string>().Should().Be("RESULTADO_POR_BANCA");
        parametros["contexto"]![$"{Chave}Rotulo"]!.GetValue<string>().Should().Be("Resultado por banca");
        LeitorEnvelope leitor = new();

        RegraRecursoFase? lida = LerFase(leitor, regra);

        leitor.Falhou.Should().BeFalse();
        lida!.Parametros.FormaDeAbertura.Should().Be(FormaDeAberturaDoRecurso.ResultadoPorBanca);
    }

    [Fact(DisplayName = "A etapa com a forma escreve código e rótulo e volta igual")]
    public void Etapa_ComForma_EscreveCodigoERotuloEVoltaIgual()
    {
        JsonObject recurso = DaEtapa(Codigo);
        JsonObject parametros = recurso["parametros"]!.AsObject();
        parametros[Chave]!.GetValue<string>().Should().Be(Codigo);
        parametros["contexto"]![$"{Chave}Rotulo"]!.GetValue<string>().Should().Be("Resultado preliminar consolidado");
        LeitorEnvelope leitor = new();

        List<RecursoDaEtapa>? lidos = LerEtapa(leitor, recurso);

        leitor.Falhou.Should().BeFalse();
        lidos!.Single().Parametros.FormaDeAbertura.Should().Be(FormaDeAberturaDoRecurso.ResultadoPreliminarConsolidado);
    }

    [Fact(DisplayName = "A etapa com a forma escreve código e rótulo e volta igual")]
    public void Etapa_ComForma_EscreveCodigoERotuloEVoltaIgual_PorBanca()
    {
        JsonObject recurso = DaEtapa("RESULTADO_POR_BANCA");
        JsonObject parametros = recurso["parametros"]!.AsObject();
        parametros[Chave]!.GetValue<string>().Should().Be("RESULTADO_POR_BANCA");
        parametros["contexto"]![$"{Chave}Rotulo"]!.GetValue<string>().Should().Be("Resultado por banca");
        LeitorEnvelope leitor = new();

        List<RecursoDaEtapa>? lidos = LerEtapa(leitor, recurso);

        leitor.Falhou.Should().BeFalse();
        lidos!.Single().Parametros.FormaDeAbertura.Should().Be(FormaDeAberturaDoRecurso.ResultadoPorBanca);
    }

    [Fact(DisplayName = "Sem a forma, os dois recursos escrevem null explícito, sem rótulo, e leem como ausente")]
    public void SemForma_EscreveNuloExplicitoELeAusente()
    {
        foreach (JsonObject recurso in new[] { DaFase(null), DaEtapa(null) })
        {
            JsonObject parametros = recurso["parametros"]!.AsObject();
            parametros.ContainsKey(Chave).Should().BeTrue();
            parametros[Chave].Should().BeNull();
            parametros["contexto"]!.AsObject().ContainsKey($"{Chave}Rotulo").Should().BeFalse();
        }

        LeitorEnvelope daFase = new();
        LeitorEnvelope daEtapa = new();
        LerFase(daFase, DaFase(null))!.Parametros.FormaDeAbertura.Should().BeNull();
        LerEtapa(daEtapa, DaEtapa(null))!.Single().Parametros.FormaDeAbertura.Should().BeNull();
        (daFase.Falhou || daEtapa.Falhou).Should().BeFalse();
    }

    [Fact(DisplayName = "A chave ausente na versão atual é malformada, na fase e na etapa")]
    public void ChaveAusenteNaVersaoAtual_EhMalformada()
    {
        JsonObject daFase = DaFase(Codigo);
        daFase["parametros"]!.AsObject().Remove(Chave);
        JsonObject daEtapa = DaEtapa(Codigo);
        daEtapa["parametros"]!.AsObject().Remove(Chave);
        LeitorEnvelope leitorDaFase = new();
        LeitorEnvelope leitorDaEtapa = new();

        LerFase(leitorDaFase, daFase);
        LerEtapa(leitorDaEtapa, daEtapa);

        leitorDaFase.Falhou.Should().BeTrue();
        leitorDaFase.Erro.Message.Should().Contain(Chave).And.Contain("está ausente");
        leitorDaEtapa.Falhou.Should().BeTrue();
        leitorDaEtapa.Erro.Message.Should().Contain(Chave).And.Contain("está ausente");
    }

    [Theory(DisplayName = "A chave na versão anterior é malformada, com valor ou com null, na fase e na etapa")]
    [InlineData(null)]
    [InlineData(Codigo)]
    public void ChaveNaVersaoAnterior_EhMalformada(string? valor)
    {
        JsonObject daFase = DaFase(null);
        daFase["parametros"]![Chave] = valor;
        JsonObject daEtapa = DaEtapa(null);
        daEtapa["parametros"]![Chave] = valor;
        LeitorEnvelope leitorDaFase = new("0.0.59");
        LeitorEnvelope leitorDaEtapa = new("0.0.59");

        LerFase(leitorDaFase, daFase);
        LerEtapa(leitorDaEtapa, daEtapa);

        leitorDaFase.Falhou.Should().BeTrue();
        leitorDaFase.Erro.Message.Should().Contain(Chave).And.Contain("não pertence a esta versão");
        leitorDaEtapa.Falhou.Should().BeTrue();
        leitorDaEtapa.Erro.Message.Should().Contain(Chave).And.Contain("não pertence a esta versão");
    }

    [Fact(DisplayName = "A versão anterior sem a chave lê como ausente, na fase e na etapa")]
    public void VersaoAnteriorSemAChave_LeComoAusente()
    {
        JsonObject daFase = DaFase(null);
        daFase["parametros"]!.AsObject().Remove(Chave);
        JsonObject daEtapa = DaEtapa(null);
        daEtapa["parametros"]!.AsObject().Remove(Chave);
        LeitorEnvelope leitorDaFase = new("0.0.59");
        LeitorEnvelope leitorDaEtapa = new("0.0.59");

        RegraRecursoFase? fase = LerFase(leitorDaFase, daFase);
        List<RecursoDaEtapa>? etapa = LerEtapa(leitorDaEtapa, daEtapa);

        (leitorDaFase.Falhou || leitorDaEtapa.Falhou).Should().BeFalse();
        fase!.Parametros.FormaDeAbertura.Should().BeNull();
        etapa!.Single().Parametros.FormaDeAbertura.Should().BeNull();
    }

    [Theory(DisplayName = "O código desconhecido no envelope é recusado na leitura, na fase e na etapa")]
    [InlineData("resultado_preliminar_consolidado")]
    [InlineData("")]
    public void CodigoDesconhecidoNoEnvelope_EhRecusado(string codigo)
    {
        JsonObject daFase = DaFase(null);
        daFase["parametros"]![Chave] = codigo;
        JsonObject daEtapa = DaEtapa(null);
        daEtapa["parametros"]![Chave] = codigo;
        LeitorEnvelope leitorDaFase = new();
        LeitorEnvelope leitorDaEtapa = new();

        LerFase(leitorDaFase, daFase);
        LerEtapa(leitorDaEtapa, daEtapa);

        leitorDaFase.Falhou.Should().BeTrue();
        leitorDaEtapa.Falhou.Should().BeTrue();
    }

    [Fact(DisplayName = "A forma diferente muda o resumo do documento congelado")]
    public void FormaDiferente_MudaOResumo()
    {
        PerfilCanonicoV1 perfil = PerfilCanonicoV1.Instancia;
        JsonObject com = DaFase(Codigo);
        JsonObject sem = DaFase(null);

        perfil.HashHex(perfil.Serializar(com)).Should().NotBe(perfil.HashHex(perfil.Serializar(sem)));
    }

    [Fact(DisplayName = "A chave pertence só à versão atual")]
    public void Chaves_PorVersao_SoAAtualAGuarda()
    {
        FormaDeAberturaDoRecursoNoEnvelope.ChavesDaVersao("0.0.59").Should().BeEmpty();
        FormaDeAberturaDoRecursoNoEnvelope.ChavesDaVersao("0.0.60").Should().Equal(Chave);
        FormaDeAberturaDoRecursoNoEnvelope.ChavesDaVersao("0.0.61").Should().Equal(Chave);
    }
}
