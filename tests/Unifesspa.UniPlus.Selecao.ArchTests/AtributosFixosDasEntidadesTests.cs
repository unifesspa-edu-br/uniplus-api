namespace Unifesspa.UniPlus.Selecao.ArchTests;

using ArchUnitNET.Fluent;
using ArchUnitNET.Fluent.Syntax.Elements.Members.PropertyMembers;
using ArchUnitNET.xUnit;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

using Type = System.Type;

/// <summary>
/// O que um motivo de decisão e uma versão da configuração não carregam: os atributos que definem o motivo não se
/// reescrevem, o motivo não tem marcação de etapa, e a versão não diz de que tipo é o ato que a criou.
/// </summary>
public sealed class AtributosFixosDasEntidadesTests
{
    private static readonly string[] AtributosImutaveisDoMotivo = ["Tipo", "Codigo", "Subclassificacao", "Sentido"];
    private static readonly string[] MarcacoesDeEtapa = ["Etapa", "EtapaAplicavel", "SomenteRecurso"];
    private static readonly string[] MarcasDeTipoDoAto = ["Natureza", "TipoAto"];

    private static PropertyMembersShouldConjunction SemSetterPublico(Type tipo, IEnumerable<string> nomes) =>
        PropertyMembers().That().AreDeclaredIn(tipo).And().HaveNameMatching(Exatamente(nomes))
            .Should().NotHavePublicSetter();

    private static PropertyMembersShouldConjunction SemNomeExato(Type tipo, IEnumerable<string> nomes) =>
        PropertyMembers().That().AreDeclaredIn(tipo).Should().NotHaveNameMatching(Exatamente(nomes));

    private static PropertyMembersShouldConjunction SemNomeContendo(Type tipo, IEnumerable<string> trechos) =>
        PropertyMembers().That().AreDeclaredIn(tipo).Should().NotHaveNameMatching("(?i)(" + string.Join('|', trechos) + ")");

    private static string Exatamente(IEnumerable<string> nomes) => "^(" + string.Join('|', nomes) + ")$";

    [Fact(DisplayName = "Os atributos imutáveis do motivo não têm setter público")]
    public void Motivo_AtributosImutaveisSemSetterPublico() =>
        SemSetterPublico(typeof(MotivoDeDecisao), AtributosImutaveisDoMotivo).Check(ArquiteturaDaSelecao.Produto);

    [Fact(DisplayName = "Não há marcação de etapa no motivo: a mesma lista serve à análise inicial e ao recurso")]
    public void Motivo_NaoTemMarcacaoDeEtapa() =>
        SemNomeExato(typeof(MotivoDeDecisao), MarcacoesDeEtapa).Check(ArquiteturaDaSelecao.Produto);

    [Fact(DisplayName = "A versão da configuração não carrega o tipo do ato que a criou, que pertence a Publicações")]
    public void VersaoDaConfiguracao_NaoCarregaMarcaDeTipoDoAto() =>
        SemNomeContendo(typeof(VersaoConfiguracao), MarcasDeTipoDoAto).Check(ArquiteturaDaSelecao.Produto);

    [Fact(DisplayName = "Controle: a regra de setter público reprova um contrato de leitura, cujas propriedades se preenchem na criação")]
    public void Controle_RegraReprovaTipoComSetterPublico()
    {
        Action verificar = () => SemSetterPublico(typeof(SnapshotVigenteDto), [nameof(SnapshotVigenteDto.AtoId), nameof(SnapshotVigenteDto.HashEdital)])
            .Check(ArquiteturaDaSelecao.Produto);

        verificar.Should().Throw<FailedArchRuleException>();
    }

    [Fact(DisplayName = "Controle: a regra de marcação de etapa reprova um tipo que tem propriedade com esse nome")]
    public void Controle_RegraReprovaTipoComMarcacaoDeEtapa()
    {
        Action verificar = () => SemNomeExato(typeof(MotivoDeDecisao), AtributosImutaveisDoMotivo).Check(ArquiteturaDaSelecao.Produto);

        verificar.Should().Throw<FailedArchRuleException>();
    }

    [Fact(DisplayName = "Controle: a regra de marca de tipo reprova a versão quando o nome procurado é um que ela tem")]
    public void Controle_RegraReprovaVersaoComNomeProcurado()
    {
        Action verificar = () => SemNomeContendo(typeof(VersaoConfiguracao), ["NumeroVersao"]).Check(ArquiteturaDaSelecao.Produto);

        verificar.Should().Throw<FailedArchRuleException>();
    }
}
