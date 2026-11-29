namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.ProcedimentosDeRecursoParaTestes;

/// <summary>Quais tipos de decisão que o lugar declara ficam sem procedimento: sem alvo cobre o tipo, com alvo só cobre o universo inteiro.</summary>
public sealed class CoberturaDosProcedimentosDeRecursoTests
{
    private static IReadOnlyList<TipoMotivoDeDecisao> SemProcedimento(ContextoDosProcedimentosDeRecurso contexto, params ProcedimentoDeRecursoDeclarado[] declarados) =>
        CoberturaDosProcedimentosDeRecurso.TiposSemProcedimento(
            [.. ProcedimentosDeRecurso.De(declarados).Itens.Select(ProcedimentoDeRecursoInformado.Aceito)], contexto);

    private static IReadOnlyList<TipoMotivoDeDecisao> SemProcedimentoInformado(params ProcedimentoDeRecursoInformado[] informados) =>
        CoberturaDosProcedimentosDeRecurso.TiposSemProcedimento(
            informados, Contexto(tiposDoLugar: [TipoMotivoDeDecisao.Classificacao, TipoMotivoDeDecisao.AnaliseDocumental]));

    [Fact(DisplayName = "Procedimento com a regra recusada cobre o tipo dele: a regra não muda a matéria")]
    public void RegraRecusada_CobreOTipo() =>
        SemProcedimentoInformado(ProcedimentoDeRecursoInformado.De(TipoMotivoDeDecisao.Classificacao, null, null))
            .Should().Equal(TipoMotivoDeDecisao.AnaliseDocumental);

    [Fact(DisplayName = "Procedimento com o tipo recusado deixa todos os tipos do lugar sem julgar")]
    public void TipoRecusado_NenhumTipoJulgado() =>
        SemProcedimentoInformado(ProcedimentoDeRecursoInformado.De(null, null, Procedimento().Regra)).Should().BeEmpty();

    [Fact(DisplayName = "Procedimento com o alvo recusado deixa só o tipo dele sem julgar")]
    public void AlvoRecusado_SoOTipoDeleSemJulgar() =>
        SemProcedimentoInformado(ProcedimentoDeRecursoInformado.ComAlvoRecusado(TipoMotivoDeDecisao.Classificacao, Procedimento().Regra))
            .Should().Equal(TipoMotivoDeDecisao.AnaliseDocumental);

    [Fact(DisplayName = "Procedimento com a regra recusada e alvo de um item só não cobre o tipo quando a etapa tem mais itens")]
    public void RegraRecusadaComAlvoDeParteDosItens_NaoCobre() =>
        CoberturaDosProcedimentosDeRecurso.TiposSemProcedimento(
            [ProcedimentoDeRecursoInformado.De(TipoMotivoDeDecisao.Classificacao, AlvoDoProcedimentoDeRecurso.DoItem(Item), null)],
            Contexto(itens: [Item, OutroItem])).Should().Equal(TipoMotivoDeDecisao.Classificacao);

    [Fact(DisplayName = "Tipo que o lugar declara e nenhum procedimento cobre fica sem procedimento")]
    public void TipoSemDeclaracao_FicaSemProcedimento() =>
        SemProcedimento(Contexto()).Should().Equal(TipoMotivoDeDecisao.Classificacao);

    [Fact(DisplayName = "Lugar que não declara tipo de decisão não exige procedimento")]
    public void LugarSemTipos_NaoExige() =>
        SemProcedimento(Contexto(tiposDoLugar: [])).Should().BeEmpty();

    [Fact(DisplayName = "Lugar cuja declaração dos tipos foi recusada não tem tipo a cobrir")]
    public void TiposDoLugarRecusados_NaoExige() =>
        SemProcedimento(Contexto() with { TiposDeDecisaoDoLugar = null }).Should().BeEmpty();

    [Fact(DisplayName = "Procedimento sem alvo cobre o tipo inteiro")]
    public void SemAlvo_CobreOTipo() =>
        SemProcedimento(Contexto(), Procedimento()).Should().BeEmpty();

    [Fact(DisplayName = "Procedimento só para parte dos itens da etapa não cobre o tipo")]
    public void ParteDosItens_NaoCobre() =>
        SemProcedimento(Contexto(itens: [Item, OutroItem]), Procedimento(alvo: AlvoItem(Item)))
            .Should().Equal(TipoMotivoDeDecisao.Classificacao);

    [Fact(DisplayName = "Procedimentos para todos os itens da etapa cobrem o tipo")]
    public void TodosOsItens_Cobrem() =>
        SemProcedimento(
            Contexto(itens: [Item, OutroItem]),
            Procedimento(alvo: AlvoItem(Item)),
            Procedimento(alvo: AlvoItem(OutroItem))).Should().BeEmpty();

    [Fact(DisplayName = "Procedimentos para todas as áreas do ENEM cobrem o tipo; faltando uma, não")]
    public void Areas_CobremSoQuandoCompletas()
    {
        ProcedimentoDeRecursoDeclarado[] todas = [.. AreaDoEnem.Todas.Select(area => Procedimento(alvo: AlvoArea(area)))];

        SemProcedimento(Contexto(processoTemNotaDoEnem: true), todas).Should().BeEmpty();
        SemProcedimento(Contexto(processoTemNotaDoEnem: true), todas[1..]).Should().Equal(TipoMotivoDeDecisao.Classificacao);
    }

    [Fact(DisplayName = "Cada tipo é conferido à parte: o procedimento de um tipo não cobre o outro")]
    public void CadaTipo_ConferidoAParte() =>
        SemProcedimento(
            Contexto(tiposDoLugar: [TipoMotivoDeDecisao.Classificacao, TipoMotivoDeDecisao.AnaliseDocumental]),
            Procedimento(TipoMotivoDeDecisao.AnaliseDocumental)).Should().Equal(TipoMotivoDeDecisao.Classificacao);
}
