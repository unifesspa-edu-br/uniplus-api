namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Verifica quais regras não atendidas mudam o resultado da pessoa candidata.</summary>
public sealed class RegraNaoAtendidaTests
{
    private static readonly Guid FaseId = Guid.CreateVersion7();

    [Theory(DisplayName = "No documento, decide a consequência declarada; sem ela, a obrigatoriedade")]
    [InlineData(true, null, true)]
    [InlineData(false, null, false)]
    [InlineData(true, "SEM_EFEITO_NO_RESULTADO", false)]
    [InlineData(false, "SEM_EFEITO_NO_RESULTADO", false)]
    [InlineData(false, "ELIMINA_DO_PROCESSO", true)]
    public void ContaParaOResultado_Documento(bool obrigatorio, string? consequencia, bool esperado) =>
        ContaParaOResultado(Documento(obrigatorio, consequencia)).Should().Be(esperado);

    [Theory(DisplayName = "No grupo de alternativas, decide a consequência do grupo; sem ela, a falta de alternativa obrigatória")]
    [InlineData(null, false, false)]
    [InlineData(null, true, true)]
    [InlineData("SEM_EFEITO_NO_RESULTADO", true, false)]
    [InlineData("RETIRA_A_MODALIDADE", false, true)]
    public void ContaParaOResultado_GrupoDeAlternativas(string? consequencia, bool faltanteObrigatoria, bool esperado)
    {
        RegraDeComprovacao faltante = Documento(faltanteObrigatoria);

        ContaParaOResultado(Grupo(FormaDeComprovacao.QuantidadeMinimaDeItens, consequencia, faltante), faltante.DocumentoExigido!).Should().Be(esperado);
    }

    [Fact(DisplayName = "A alternativa obrigatória que não está entre as não atendidas não faz o grupo contar")]
    public void ContaParaOResultado_AlternativaObrigatoriaForaDaLista()
    {
        RegraDeComprovacao facultativa = Documento(obrigatorio: false);
        RegraDeComprovacao grupo = Grupo(FormaDeComprovacao.QuantidadeMinimaDeItens, null, Documento(obrigatorio: true), facultativa);

        ContaParaOResultado(grupo, facultativa.DocumentoExigido!).Should().BeFalse();
    }

    [Fact(DisplayName = "O grupo que exige todos os itens não conta por si: valem os itens dele")]
    public void ContaParaOResultado_GrupoDeTodosOsItens() =>
        ContaParaOResultado(Grupo(FormaDeComprovacao.TodosOsItens, null, Documento(obrigatorio: true))).Should().BeFalse();

    private static bool ContaParaOResultado(RegraDeComprovacao regra, params DocumentoExigido[] alternativasNaoAtendidas) =>
        new RegraNaoAtendida(regra, SituacaoDaComprovacao.PendenteDeComprovacao, OcorrenciaId: null, alternativasNaoAtendidas).ContaParaOResultado();

    private static RegraDeComprovacao Documento(bool obrigatorio, string? consequencia = null) => RegraDeComprovacao.CriarRegraDeDocumento(
        new DocumentoExigidoBuilder().NaFase(FaseId).ComIndeferimento(new(obrigatorio, consequencia, [])).Construir(), 0).Value!;

    private static RegraDeComprovacao Grupo(FormaDeComprovacao forma, string? consequencia, params RegraDeComprovacao[] itens) =>
        RegraDeComprovacao.CriarGrupo(new(forma, null, consequencia), 0, [], itens).Value!;
}
