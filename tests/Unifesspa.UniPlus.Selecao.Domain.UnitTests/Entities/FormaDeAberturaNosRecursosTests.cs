namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

/// <summary>A forma de abertura é guardada no recurso da fase e no da etapa, ou recusada com o mesmo código nos dois.</summary>
public sealed class FormaDeAberturaNosRecursosTests
{
    private static readonly ReferenciaRegra Regra = ReferenciaRegra.De(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "v1", new string('a', 64));
    private static readonly Guid Ancora = Guid.CreateVersion7();

    private static ParametrosDeclaradosDoRecurso Declarados(string? forma) =>
        ParametrosDoRecursoDeTeste.Declarados() with { FormaDeAberturaDoRecurso = forma };

    [Fact(DisplayName = "O recurso da fase e o da etapa guardam a forma declarada")]
    public void Valida_GuardadaNasDuasEntidades()
    {
        RegraRecursoFase fase = RegraRecursoFase.Criar(Regra, Declarados("RESULTADO_PRELIMINAR_CONSOLIDADO"), Ancora).Value!;
        RecursoDaEtapa etapa = RecursoDaEtapa.Criar(Regra, Declarados("RESULTADO_PRELIMINAR_CONSOLIDADO"), Ancora).Value!;

        fase.Parametros.FormaDeAbertura.Should().Be(FormaDeAberturaDoRecurso.ResultadoPreliminarConsolidado);
        etapa.Parametros.FormaDeAbertura.Should().Be(FormaDeAberturaDoRecurso.ResultadoPreliminarConsolidado);
    }

    [Fact(DisplayName = "O recurso da fase e o da etapa guardam a forma declarada")]
    public void Valida_GuardadaNasDuasEntidades_PorBanca()
    {
        RegraRecursoFase fase = RegraRecursoFase.Criar(Regra, Declarados("RESULTADO_POR_BANCA"), Ancora).Value!;
        RecursoDaEtapa etapa = RecursoDaEtapa.Criar(Regra, Declarados("RESULTADO_POR_BANCA"), Ancora).Value!;

        fase.Parametros.FormaDeAbertura.Should().Be(FormaDeAberturaDoRecurso.ResultadoPorBanca);
        etapa.Parametros.FormaDeAbertura.Should().Be(FormaDeAberturaDoRecurso.ResultadoPorBanca);
    }

    [Fact(DisplayName = "O recurso legado sem a forma é criado sem ela")]
    public void Ausente_CriadoSemForma()
    {
        RegraRecursoFase.Criar(Regra, Declarados(null), Ancora).Value!.Parametros.FormaDeAbertura.Should().BeNull();
        RecursoDaEtapa.Criar(Regra, Declarados(null), Ancora).Value!.Parametros.FormaDeAbertura.Should().BeNull();
    }

    [Theory(DisplayName = "A forma desconhecida é recusada com o mesmo código e o mesmo campo nos dois recursos")]
    [InlineData("OUTRA_FORMA")]
    public void Desconhecida_RecusadaComOMesmoCodigo(string forma)
    {
        Result<RegraRecursoFase> fase = RegraRecursoFase.Criar(Regra, Declarados(forma), Ancora);
        Result<RecursoDaEtapa> etapa = RecursoDaEtapa.Criar(Regra, Declarados(forma), Ancora);

        fase.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("formaDeAberturaDoRecurso", AberturaDoRecursoErrorCodes.FormaDeAberturaDesconhecida));
        etapa.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("formaDeAberturaDoRecurso", AberturaDoRecursoErrorCodes.FormaDeAberturaDesconhecida));
    }

    [Fact(DisplayName = "A forma desconhecida acumula com as demais recusas, na ordem, nos dois recursos")]
    public void Desconhecida_AcumulaNaOrdem()
    {
        ParametrosDeclaradosDoRecurso declarados = Declarados("OUTRA_FORMA") with { EfeitoSuspensivo = null, PrazoDeInterposicao = new PrazoDeclarado(0m, "HORAS") };
        string[] campos = ["prazoValor", "efeitoSuspensivo", "formaDeAberturaDoRecurso"];

        RegraRecursoFase.Criar(Regra, declarados, Ancora).Errors.Select(static e => e.Field).Should().Equal(campos);
        RecursoDaEtapa.Criar(Regra, declarados, Ancora).Errors.Select(static e => e.Field).Should().Equal(campos);
    }

    [Fact(DisplayName = "A reidratação mantém a forma, e o recurso da etapa reidratado conserva a mesma forma e o mesmo id")]
    public void Reidratar_MantemAForma()
    {
        RegraRecursoFase fase = RegraRecursoFase.Reidratar(Regra, Declarados("RESULTADO_PRELIMINAR_CONSOLIDADO"), Ancora, ProcedimentosDeRecurso.Nenhum).Value!;
        Guid id = Guid.CreateVersion7();
        RecursoDaEtapa etapa = RecursoDaEtapa.Reidratar(id, Regra, Declarados("RESULTADO_PRELIMINAR_CONSOLIDADO"), Ancora, ProcedimentosDeRecurso.Nenhum).Value!;

        fase.Parametros.FormaDeAbertura.Should().Be(FormaDeAberturaDoRecurso.ResultadoPreliminarConsolidado);
        etapa.Id.Should().Be(id);
        etapa.Parametros.FormaDeAbertura.Should().Be(FormaDeAberturaDoRecurso.ResultadoPreliminarConsolidado);
    }

    [Fact(DisplayName = "A reidratação mantém a forma, e o recurso da etapa reidratado conserva a mesma forma e o mesmo id")]
    public void Reidratar_MantemAForma_PorBanca()
    {
        RegraRecursoFase fase = RegraRecursoFase.Reidratar(Regra, Declarados("RESULTADO_POR_BANCA"), Ancora, ProcedimentosDeRecurso.Nenhum).Value!;
        Guid id = Guid.CreateVersion7();
        RecursoDaEtapa etapa = RecursoDaEtapa.Reidratar(id, Regra, Declarados("RESULTADO_POR_BANCA"), Ancora, ProcedimentosDeRecurso.Nenhum).Value!;

        fase.Parametros.FormaDeAbertura.Should().Be(FormaDeAberturaDoRecurso.ResultadoPorBanca);
        etapa.Id.Should().Be(id);
        etapa.Parametros.FormaDeAbertura.Should().Be(FormaDeAberturaDoRecurso.ResultadoPorBanca);
    }
}
