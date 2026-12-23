namespace Unifesspa.UniPlus.Selecao.ArchTests;

using System.Reflection;
using System.Text.RegularExpressions;

using ArchUnitNET.Fluent;
using ArchUnitNET.Fluent.Syntax.Elements.Members.PropertyMembers;
using ArchUnitNET.xUnit;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

/// <summary>
/// Toda propriedade do domínio que cita uma regra do catálogo está na lista conferida: uma nova propriedade desse tipo
/// entra na conferência das referências de regra antes de existir.
/// </summary>
public sealed class PropriedadesDeReferenciaDeRegraTests
{
    private static readonly string[] PropriedadesConhecidas =
        [
            "CamposDaClassificacao.RegraCalculo",
            "ConfiguracaoCascataRemanejamento.Regra",
            "ConfiguracaoClassificacao.RegraArredondamento",
            "ConfiguracaoClassificacao.RegraCalculo",
            "ConfiguracaoClassificacao.RegraOrdemAlocacao",
            "ConfiguracaoDistribuicaoVagas.RegraAjuste",
            "ConfiguracaoDistribuicaoVagas.RegraDistribuicao",
            "ConfiguracaoDoFada.Regra",
            "CriterioDesempate.Regra",
            "CronogramaDeclarado.AlgoritmoContagemPrazo",
            "DadoAusenteNoDesempate.Regra",
            "DeclaracaoDaAvaliacaoDaEtapa.RegraConsolidacao",
            "DeclaracaoDaClassificacao.RegraArredondamento",
            "DeclaracaoDaClassificacao.RegraCalculo",
            "DeclaracaoDaClassificacao.RegraOrdemAlocacao",
            "DistribuicaoDeVagasDeclarada.RegraDeAjuste",
            "DistribuicaoDeVagasDeclarada.RegraDeDistribuicao",
            "EliminacaoAtingida.Regra",
            "EtapaDeclarada.RegraConsolidacao",
            "EtapaProcesso.RegraConsolidacao",
            "IdentificacaoLida.AlgoritmoDeContagem",
            "OrdemDeAlocacaoDaRetificacao.Regra",
            "PlanoDaRetificacao.OrdemDeAlocacao",
            "PreenchimentoDasVagas.RegraDeOcupacao",
            "PreenchimentoDasVagas.RegraDoMomento",
            "PreenchimentoDasVagas.RegraDoQuadro",
            "ProcedimentoDeRecursoDeclarado.Regra",
            "ProcedimentoDeRecursoInformado.Regra",
            "ProcessoSeletivo.AlgoritmoContagemPrazo",
            "RecursoDaEtapa.Regra",
            "RegraDoCatalogoCitada.Referencia",
            "RegraEliminacao.Regra",
            "RegraRecursoFase.Regra",
            "RegrasDoCatalogo.Arredondamento",
            "RegrasDoCatalogo.Calculo",
            "RegrasDoCatalogo.OrdemDeAlocacao",
        ];

    private static string Assinatura(string propriedade) => propriedade.Replace(".", "::", StringComparison.Ordinal);

    private static GivenPropertyMembersConjunction PropriedadesDeReferenciaEm(Assembly assembly) =>
        PropertyMembers().That().AreDeclaredIn(Types().That().ResideInAssembly(assembly)).And().ArePublic()
            .And().HaveFullNameMatching("^" + Regex.Escape(typeof(ReferenciaRegra).FullName!) + " ");

    private static PropertyMembersShouldConjunction SoAsConhecidas(Assembly assembly) =>
        PropriedadesDeReferenciaEm(assembly).Should().HaveFullNameMatching(
            @"[./](" + string.Join('|', PropriedadesConhecidas.Select(static p => Regex.Escape(Assinatura(p)))) + @")\(\)$");

    private static PropertyMembersShouldConjunction ExisteAConhecida(string propriedade) =>
        PropriedadesDeReferenciaEm(typeof(ProcessoSeletivo).Assembly)
            .And().HaveFullNameMatching(@"[./]" + Regex.Escape(Assinatura(propriedade)) + @"\(\)$")
            .Should().Exist();

    [Fact(DisplayName = "As referências de regra do domínio estão todas na lista de propriedades a conferir")]
    public void Referencias_NoDominioDaSelecao_SaoExatamenteAsConhecidas()
    {
        SoAsConhecidas(typeof(ProcessoSeletivo).Assembly).Check(ArquiteturaDaSelecao.Produto);

        foreach (string propriedade in PropriedadesConhecidas)
        {
            ExisteAConhecida(propriedade).Check(ArquiteturaDaSelecao.Produto);
        }
    }

    [Fact(DisplayName = "Controle: a regra reprova uma propriedade de referência fora da lista e uma conhecida que o domínio não tem")]
    public void Controle_RegraReprovaPropriedadeAMaisEAMenos()
    {
        Action aMais = () => SoAsConhecidas(typeof(PropriedadesDeReferenciaDeRegraTests).Assembly).Check(ArquiteturaDaSelecao.Produto);
        Action aMenos = () => ExisteAConhecida("ProcessoSeletivo.PropriedadeInventada").Check(ArquiteturaDaSelecao.Produto);

        aMais.Should().Throw<FailedArchRuleException>();
        aMenos.Should().Throw<FailedArchRuleException>();
    }
}

/// <summary>Tipo de apoio do controle: carrega uma propriedade de referência de regra que não está na lista conferida.</summary>
internal sealed class ModeloComReferenciaDeRegraForaDaLista
{
    public ReferenciaRegra? RegraNaoConferida { get; init; }
}
