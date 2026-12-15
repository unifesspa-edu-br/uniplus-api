namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

/// <summary>A forma de abertura do recurso é opcional, tem um valor reconhecido e o desconhecido é recusado citando o valor escrito.</summary>
public sealed class FormaDeAberturaDoRecursoDeclaradaTests
{
    private const string Codigo = "RESULTADO_PRELIMINAR_CONSOLIDADO";

    private static readonly ParametrosDeclaradosDoRecurso Valido = ParametrosDoRecursoDeTeste.Declarados();

    [Fact(DisplayName = "O código oficial é conferido, com o rótulo congelado")]
    public void CodigoOficial_Conferido()
    {
        (ParametrosRegraPrazoRecurso? conferidos, IReadOnlyList<RecusaDosParametrosDoRecurso> recusas) = (Valido with { FormaDeAberturaDoRecurso = Codigo }).Conferir();

        recusas.Should().BeEmpty();
        conferidos!.FormaDeAbertura.Should().Be(FormaDeAberturaDoRecurso.ResultadoPreliminarConsolidado);
        FormaDeAberturaDoRecurso.ResultadoPreliminarConsolidado.Codigo().Should().Be(Codigo);
        FormaDeAberturaDoRecurso.ResultadoPreliminarConsolidado.Rotulo().Should().Be("Resultado preliminar consolidado");
    }

    [Fact(DisplayName = "O código oficial é conferido, com o rótulo congelado")]
    public void CodigoOficial_Conferido_PorBanca()
    {
        (ParametrosRegraPrazoRecurso? conferidos, IReadOnlyList<RecusaDosParametrosDoRecurso> recusas) = (Valido with { FormaDeAberturaDoRecurso = "RESULTADO_POR_BANCA" }).Conferir();

        recusas.Should().BeEmpty();
        conferidos!.FormaDeAbertura.Should().Be(FormaDeAberturaDoRecurso.ResultadoPorBanca);
        FormaDeAberturaDoRecurso.ResultadoPorBanca.Codigo().Should().Be("RESULTADO_POR_BANCA");
        FormaDeAberturaDoRecurso.ResultadoPorBanca.Rotulo().Should().Be("Resultado por banca");
    }

    [Fact(DisplayName = "A forma ausente mantém a forma anterior, sem recusa")]
    public void Ausente_SemFormaESemRecusa()
    {
        (ParametrosRegraPrazoRecurso? conferidos, IReadOnlyList<RecusaDosParametrosDoRecurso> recusas) = Valido.Conferir();

        recusas.Should().BeEmpty();
        conferidos!.FormaDeAbertura.Should().BeNull();
    }

    [Theory(DisplayName = "O código desconhecido é recusado no campo da forma e nenhum parâmetro é conferido")]
    [InlineData("resultado_preliminar_consolidado")]
    [InlineData("")]
    public void Desconhecido_Recusado(string codigo)
    {
        (ParametrosRegraPrazoRecurso? conferidos, IReadOnlyList<RecusaDosParametrosDoRecurso> recusas) = (Valido with { FormaDeAberturaDoRecurso = codigo }).Conferir();

        conferidos.Should().BeNull();
        RecusaDosParametrosDoRecurso recusa = recusas.Should().ContainSingle().Subject;
        (recusa.Motivo, recusa.Campo).Should().Be((MotivoDaRecusaDosParametros.FormaDeAberturaDesconhecida, "formaDeAberturaDoRecurso"));
        recusa.Mensagem.Should().Contain($"\"{codigo}\"").And.Contain(
            "Escolha uma das formas \"Resultado preliminar consolidado\" ou \"Resultado por banca\", ou retire a declaração.");
    }

    [Fact(DisplayName = "O valor citado na recusa tem no máximo 60 caracteres, contando a reticência")]
    public void ValorLongo_CitadoAbreviado()
    {
        string longo = new('X', 200);

        RecusaDosParametrosDoRecurso recusa = (Valido with { FormaDeAberturaDoRecurso = longo }).Conferir().Recusas.Single();

        recusa.Mensagem.Should().Contain($"\"{new string('X', 59)}…\"").And.NotContain(longo);
    }

    [Fact(DisplayName = "A forma desconhecida acumula com as demais causas dos parâmetros, depois delas")]
    public void Desconhecida_AcumulaDepoisDasDemais()
    {
        ParametrosDeclaradosDoRecurso declarados = Valido with
        {
            PrazoDeInterposicao = new PrazoDeclarado(0m, "HORAS"),
            FormularioCodigo = "invalido",
            FormaDeAberturaDoRecurso = "OUTRA_FORMA",
        };

        declarados.Conferir().Recusas.Select(static recusa => recusa.Motivo).Should().Equal(
            MotivoDaRecusaDosParametros.PrazoNaoPositivo,
            MotivoDaRecusaDosParametros.FormularioDoRecursoComFormatoInvalido,
            MotivoDaRecusaDosParametros.FormaDeAberturaDesconhecida);
    }
}
