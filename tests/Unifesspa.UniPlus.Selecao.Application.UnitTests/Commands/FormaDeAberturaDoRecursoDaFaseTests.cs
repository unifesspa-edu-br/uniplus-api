namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.FasesDoCronogramaDeTeste;

/// <summary>A forma de abertura do recurso da fase é opcional e entra na gravação integral: a omitida retira a declaração, o código desconhecido é recusado no campo do recurso e acumula com as demais recusas.</summary>
public sealed class FormaDeAberturaDoRecursoDaFaseTests
{
    private const string Codigo = "RESULTADO_PRELIMINAR_CONSOLIDADO";
    private const string Campo = "fases[0].regraRecurso.formaDeAberturaDoRecurso";

    private static CenarioDoCronogramaDeFases Cenario() =>
        CenarioDoCronogramaDeFases.EmRascunho().ComTipoDeAto(TipoAtoDaClassificacao()).ComRegraNoCatalogo(RegraDePrazoDeRecurso());

    private static FaseCronogramaInput Fase(CenarioDoCronogramaDeFases cenario, RegraRecursoFaseInput recurso) =>
        cenario.CadastrarFase(TipoFaseRecorrivel()) with { Produtos = [ProdutoDaClassificacao("PRELIMINAR")], RegraRecurso = recurso };

    private static (string? Campo, string Codigo)[] Recusas(Result resultado) =>
        [.. resultado.Errors.Select(static e => (e.Field, e.Error.Code))];

    [Fact(DisplayName = "O código oficial grava a forma e a leitura a devolve com código e rótulo")]
    public async Task Handle_CodigoOficial_GravaEDevolve()
    {
        CenarioDoCronogramaDeFases cenario = Cenario();

        Result resultado = await cenario.DefinirFasesAsync(Fase(cenario, RecursoAncoradoNaClassificacao() with { FormaDeAberturaDoRecurso = Codigo }));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        FaseCronogramaDto dto = ApoioDaProjecaoDasBancas.ProjetarFase(cenario.Processo.CronogramaFases.Single(), QuantidadesDeTeste.Nenhuma);
        (dto.Publicacoes.RegraRecurso!.Parametros.FormaDeAberturaDoRecurso!.Codigo, dto.Publicacoes.RegraRecurso.Parametros.FormaDeAberturaDoRecurso.Rotulo)
            .Should().Be((Codigo, "Resultado preliminar consolidado"));
    }

    [Fact(DisplayName = "O código oficial grava a forma e a leitura a devolve com código e rótulo")]
    public async Task Handle_CodigoOficial_GravaEDevolve_PorBanca()
    {
        CenarioDoCronogramaDeFases cenario = Cenario();

        Result resultado = await cenario.DefinirFasesAsync(Fase(cenario, RecursoAncoradoNaClassificacao() with { FormaDeAberturaDoRecurso = "RESULTADO_POR_BANCA" }));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        FaseCronogramaDto dto = ApoioDaProjecaoDasBancas.ProjetarFase(cenario.Processo.CronogramaFases.Single(), QuantidadesDeTeste.Nenhuma);
        (dto.Publicacoes.RegraRecurso!.Parametros.FormaDeAberturaDoRecurso!.Codigo, dto.Publicacoes.RegraRecurso.Parametros.FormaDeAberturaDoRecurso.Rotulo)
            .Should().Be(("RESULTADO_POR_BANCA", "Resultado por banca"));
    }

    [Fact(DisplayName = "O código devolvido pela leitura, reenviado na gravação seguinte, mantém a mesma forma")]
    public async Task Handle_IdaEVolta_MantemAForma()
    {
        CenarioDoCronogramaDeFases cenario = Cenario();
        (await cenario.DefinirFasesAsync(Fase(cenario, RecursoAncoradoNaClassificacao() with { FormaDeAberturaDoRecurso = Codigo }))).IsSuccess.Should().BeTrue();
        string devolvido = ApoioDaProjecaoDasBancas.ProjetarFase(cenario.Processo.CronogramaFases.Single(), QuantidadesDeTeste.Nenhuma)
            .Publicacoes.RegraRecurso!.Parametros.FormaDeAberturaDoRecurso!.Codigo;

        Result resultado = await cenario.DefinirFasesAsync(Fase(cenario, RecursoAncoradoNaClassificacao() with { FormaDeAberturaDoRecurso = devolvido }));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        cenario.Processo.CronogramaFases.Single().RegraRecurso!.Parametros.FormaDeAbertura.Should().Be(FormaDeAberturaDoRecurso.ResultadoPreliminarConsolidado);
    }

    [Fact(DisplayName = "O código devolvido pela leitura, reenviado na gravação seguinte, mantém a mesma forma")]
    public async Task Handle_IdaEVolta_MantemAForma_PorBanca()
    {
        CenarioDoCronogramaDeFases cenario = Cenario();
        (await cenario.DefinirFasesAsync(Fase(cenario, RecursoAncoradoNaClassificacao() with { FormaDeAberturaDoRecurso = "RESULTADO_POR_BANCA" }))).IsSuccess.Should().BeTrue();
        string devolvido = ApoioDaProjecaoDasBancas.ProjetarFase(cenario.Processo.CronogramaFases.Single(), QuantidadesDeTeste.Nenhuma)
            .Publicacoes.RegraRecurso!.Parametros.FormaDeAberturaDoRecurso!.Codigo;

        Result resultado = await cenario.DefinirFasesAsync(Fase(cenario, RecursoAncoradoNaClassificacao() with { FormaDeAberturaDoRecurso = devolvido }));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        cenario.Processo.CronogramaFases.Single().RegraRecurso!.Parametros.FormaDeAbertura.Should().Be(FormaDeAberturaDoRecurso.ResultadoPorBanca);
    }

    [Fact(DisplayName = "A fase sem a forma grava sem ela, e a gravação seguinte sem a forma retira a declaração")]
    public async Task Handle_AusenteOuOmitida_FicaSemForma()
    {
        CenarioDoCronogramaDeFases cenario = Cenario();
        (await cenario.DefinirFasesAsync(Fase(cenario, RecursoAncoradoNaClassificacao()))).IsSuccess.Should().BeTrue();
        cenario.Processo.CronogramaFases.Single().RegraRecurso!.Parametros.FormaDeAbertura.Should().BeNull();
        (await cenario.DefinirFasesAsync(Fase(cenario, RecursoAncoradoNaClassificacao() with { FormaDeAberturaDoRecurso = Codigo }))).IsSuccess.Should().BeTrue();

        Result resultado = await cenario.DefinirFasesAsync(Fase(cenario, RecursoAncoradoNaClassificacao()));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        cenario.Processo.CronogramaFases.Single().RegraRecurso!.Parametros.FormaDeAbertura.Should().BeNull();
    }

    [Theory(DisplayName = "O código desconhecido é recusado no campo do recurso, citando o valor")]
    [InlineData("OUTRA_FORMA")]
    public async Task Handle_Desconhecido_Recusa(string forma)
    {
        CenarioDoCronogramaDeFases cenario = Cenario();

        Result resultado = await cenario.DefinirFasesAsync(Fase(cenario, RecursoAncoradoNaClassificacao() with { FormaDeAberturaDoRecurso = forma }));

        Recusas(resultado).Should().Equal((Campo, AberturaDoRecursoErrorCodes.FormaDeAberturaDesconhecida));
        resultado.Errors.Single().Error.Message.Should().Contain($"\"{forma}\"");
    }

    [Fact(DisplayName = "A forma desconhecida acumula com as demais recusas do recurso, depois delas")]
    public async Task Handle_DesconhecidaEPrazoInvalido_AcumulaNaOrdem()
    {
        CenarioDoCronogramaDeFases cenario = Cenario();

        Result resultado = await cenario.DefinirFasesAsync(Fase(
            cenario, RecursoAncoradoNaClassificacao() with { PrazoValor = 0m, FormaDeAberturaDoRecurso = "OUTRA_FORMA" }));

        Recusas(resultado).Should().Equal(
            ("fases[0].regraRecurso.prazoValor", "RegraRecursoFase.PrazoNaoPositivo"),
            (Campo, AberturaDoRecursoErrorCodes.FormaDeAberturaDesconhecida));
    }
}
