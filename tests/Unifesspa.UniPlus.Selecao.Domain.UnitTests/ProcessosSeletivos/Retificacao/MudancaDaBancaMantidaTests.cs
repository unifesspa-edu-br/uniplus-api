namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

public sealed class MudancaDaBancaMantidaTests
{
    [Theory]
    [InlineData("criterioDeAtribuicaoDoRecurso")]
    [InlineData("presidenciaPodeRedesignarAnalise")]
    [InlineData("presidenciaPodeRedesignarRecurso")]
    [InlineData("bancaQueJulgaORecurso")]
    public void De_DeclaracaoDoRecursoAlterada_ReconheceABanca(string campo)
    {
        AlteracoesDoDocumento.Alteracao alteracao = new("/etapas", "etapa", $"bancas/banca/{campo}", "/ponteiro", TipoDaAlteracao.CampoAlterado);
        MudancaDaBancaMantida.De(alteracao).Should().Be(new MudancaDaBancaMantida(LugarDaBanca.Etapa, "etapa", "banca", "/ponteiro", AssuntoDaBancaMantida.DeclaracoesDoRecurso));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void De_ImpedimentoAlterado_RetornaAssuntoELugar(bool naEtapa)
    {
        string lista = naEtapa ? "bancas" : "bancasRequeridas";
        AlteracoesDoDocumento.Alteracao alteracao = new(naEtapa ? "/etapas" : "/cronograma/fases", "lugar", $"{lista}/banca/impedeQuemAvaliouDeJulgarORecurso", "/ponteiro", TipoDaAlteracao.CampoAlterado);
        MudancaDaBancaMantida.De(alteracao).Should().Be(new MudancaDaBancaMantida(naEtapa ? LugarDaBanca.Etapa : LugarDaBanca.Fase, "lugar", "banca", "/ponteiro", AssuntoDaBancaMantida.ImpedimentoDeQuemAvaliou));
    }

    [Theory]
    [InlineData(false, TipoDaAlteracao.ParteIncluida)]
    [InlineData(false, TipoDaAlteracao.ParteRetirada)]
    [InlineData(false, TipoDaAlteracao.OrdemAlterada)]
    [InlineData(true, TipoDaAlteracao.ParteIncluida)]
    [InlineData(true, TipoDaAlteracao.ParteRetirada)]
    [InlineData(true, TipoDaAlteracao.OrdemAlterada)]
    public void De_ImpedimentoSemCampoAlterado_RetornaNulo(bool naEtapa, TipoDaAlteracao tipo)
    {
        string lista = naEtapa ? "bancas" : "bancasRequeridas";
        AlteracoesDoDocumento.Alteracao alteracao = new(naEtapa ? "/etapas" : "/cronograma/fases", "lugar", $"{lista}/banca/impedeQuemAvaliouDeJulgarORecurso", "/ponteiro", tipo);
        MudancaDaBancaMantida.De(alteracao).Should().BeNull();
    }

    [Theory]
    [InlineData("/cronograma/fases", "bancasRequeridas/banca/regraDeDeliberacao", false)]
    [InlineData("/cronograma/fases", "bancasRequeridas/banca/regraDeDeliberacao/faixaDeIntegrantes/minimo", false)]
    [InlineData("/etapas", "bancas/banca/regraDeDeliberacao/modo", true)]
    public void De_RegraDeBancaMantida_RetornaLugarBancaEPonteiro(string bloco, string campo, bool naEtapa)
    {
        AlteracoesDoDocumento.Alteracao alteracao = new(bloco, "lugar", campo, "/ponteiro", TipoDaAlteracao.CampoAlterado);
        MudancaDaBancaMantida.De(alteracao).Should().Be(new MudancaDaBancaMantida(naEtapa ? LugarDaBanca.Etapa : LugarDaBanca.Fase, "lugar", "banca", "/ponteiro", AssuntoDaBancaMantida.RegraDeDeliberacao));
    }

    [Theory]
    [InlineData(false, TipoDaAlteracao.CampoAlterado)]
    [InlineData(false, TipoDaAlteracao.ParteIncluida)]
    [InlineData(false, TipoDaAlteracao.ParteRetirada)]
    [InlineData(false, TipoDaAlteracao.OrdemAlterada)]
    [InlineData(true, TipoDaAlteracao.CampoAlterado)]
    [InlineData(true, TipoDaAlteracao.ParteIncluida)]
    [InlineData(true, TipoDaAlteracao.ParteRetirada)]
    [InlineData(true, TipoDaAlteracao.OrdemAlterada)]
    public void De_ItensDeBancaMantida_RetornaAssuntoELugar(bool naEtapa, TipoDaAlteracao tipo)
    {
        string lista = naEtapa ? "bancas" : "bancasRequeridas";
        AlteracoesDoDocumento.Alteracao alteracao = new(naEtapa ? "/etapas" : "/cronograma/fases", "lugar", $"{lista}/banca/itensDeConferencia/item/texto", "/ponteiro", tipo);
        MudancaDaBancaMantida.De(alteracao).Should().Be(new MudancaDaBancaMantida(naEtapa ? LugarDaBanca.Etapa : LugarDaBanca.Fase, "lugar", "banca", "/ponteiro", AssuntoDaBancaMantida.ItensDeConferencia));
    }

    [Theory]
    [InlineData("/cronograma/fases", "lugar", "bancasRequeridas/banca/regraDeDeliberacao", TipoDaAlteracao.ParteIncluida)]
    [InlineData("/cronograma/fases", "lugar", "bancasRequeridas/banca/regraDeDeliberacao", TipoDaAlteracao.ParteRetirada)]
    [InlineData("/cronograma/fases", "lugar", "bancasRequeridas/banca/regraDeDeliberacao", TipoDaAlteracao.OrdemAlterada)]
    [InlineData("/cronograma/fases", null, "bancasRequeridas/banca/regraDeDeliberacao", TipoDaAlteracao.CampoAlterado)]
    [InlineData("/cronograma/fases", "", "bancasRequeridas/banca/regraDeDeliberacao", TipoDaAlteracao.CampoAlterado)]
    [InlineData("/cronograma/fases", "lugar", null, TipoDaAlteracao.CampoAlterado)]
    [InlineData("/cronograma/fases", "lugar", "bancasRequeridas//regraDeDeliberacao", TipoDaAlteracao.CampoAlterado)]
    [InlineData("/cronograma/fases", "lugar", "bancasRequeridas/banca", TipoDaAlteracao.CampoAlterado)]
    [InlineData("/cronograma/fases", "lugar", "bancasRequeridas/banca/tipoBancaCodigo", TipoDaAlteracao.CampoAlterado)]
    [InlineData("/cronograma/fases", "lugar", "bancas/banca/regraDeDeliberacao", TipoDaAlteracao.CampoAlterado)]
    [InlineData("/etapas", "lugar", "bancasRequeridas/banca/regraDeDeliberacao", TipoDaAlteracao.CampoAlterado)]
    [InlineData("/outro", "lugar", "bancas/banca/regraDeDeliberacao", TipoDaAlteracao.CampoAlterado)]
    public void De_AlteracaoForaDaRegraDeBancaMantida_RetornaNulo(string bloco, string? chave, string? campo, TipoDaAlteracao tipo)
    {
        AlteracoesDoDocumento.Alteracao alteracao = new(bloco, chave, campo, "/ponteiro", tipo);
        MudancaDaBancaMantida.De(alteracao).Should().BeNull();
    }
    [Theory]
    [InlineData("modalidadesDaConvocacao", "/cronograma/fases/3/bancasRequeridas/2/modalidadesDaConvocacao")]
    [InlineData("modalidadesDaConvocacao/1", "/cronograma/fases/3/bancasRequeridas/2/modalidadesDaConvocacao/1")]
    public void De_ModalidadesAlteradas_NormalizaPonteiroDaLista(string campo, string ponteiro)
    {
        AlteracoesDoDocumento.Alteracao alteracao = new("/cronograma/fases", "lugar", $"bancasRequeridas/banca/{campo}", ponteiro, TipoDaAlteracao.CampoAlterado);
        MudancaDaBancaMantida.De(alteracao).Should().Be(new MudancaDaBancaMantida(LugarDaBanca.Fase, "lugar", "banca", "/cronograma/fases/3/bancasRequeridas/2/modalidadesDaConvocacao", AssuntoDaBancaMantida.ModalidadesDaConvocacao));
    }

    [Theory]
    [InlineData(TipoDaAlteracao.ParteIncluida)]
    [InlineData(TipoDaAlteracao.ParteRetirada)]
    [InlineData(TipoDaAlteracao.OrdemAlterada)]
    public void De_ModalidadesComOutroTipoDeAlteracao_RetornaNulo(TipoDaAlteracao tipo)
    {
        AlteracoesDoDocumento.Alteracao alteracao = new("/etapas", "lugar", "bancas/banca/modalidadesDaConvocacao", "/etapas/0/bancas/0/modalidadesDaConvocacao", tipo);
        MudancaDaBancaMantida.De(alteracao).Should().BeNull();
    }
}
