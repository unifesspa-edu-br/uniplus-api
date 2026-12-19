namespace Unifesspa.UniPlus.Selecao.ArchTests;

using ArchUnitNET.Fluent;
using ArchUnitNET.Fluent.Syntax.Elements.Members.FieldMembers;
using ArchUnitNET.xUnit;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

/// <summary>
/// As dimensões da conferência são o conjunto fechado de seções do documento em que uma pendência se corrige. Uma
/// dimensão nova ou retirada muda o que o cliente navega, então a lista de nomes é conferida.
/// </summary>
public sealed class DimensoesDeConformidadeTests
{
    private static readonly string[] NomesEsperados =
        [
            nameof(DimensaoConformidade.Identificacao),
            nameof(DimensaoConformidade.AtendimentoEspecializado),
            nameof(DimensaoConformidade.DistribuicaoVagas),
            nameof(DimensaoConformidade.Classificacao),
            nameof(DimensaoConformidade.Cronograma),
            nameof(DimensaoConformidade.Etapas),
            nameof(DimensaoConformidade.TaxaInscricao),
            nameof(DimensaoConformidade.ExigenciasDocumentais),
            nameof(DimensaoConformidade.CascataRemanejamento),
            nameof(DimensaoConformidade.PreenchimentoDasVagas),
            nameof(DimensaoConformidade.ColetaDeDados),
            nameof(DimensaoConformidade.Fada),
            nameof(DimensaoConformidade.Desempate),
            nameof(DimensaoConformidade.ProvaPresencial),
            nameof(DimensaoConformidade.ImportacaoDoResultado),
            nameof(DimensaoConformidade.ContagemDePrazos),
            nameof(DimensaoConformidade.Divulgacao),
            nameof(DimensaoConformidade.CadastroDeReserva),
            nameof(DimensaoConformidade.ManifestacaoDeInteresse),
        ];

    private static FieldMembersShouldConjunction SoAsDimensoes(IEnumerable<string> nomes) =>
        FieldMembers().That().AreDeclaredIn(typeof(DimensaoConformidade)).And().ArePublic()
            .Should().HaveNameMatching("^(" + string.Join('|', nomes) + ")$");

    private static FieldMembersShouldConjunction ExisteADimensao(string nome) =>
        FieldMembers().That().AreDeclaredIn(typeof(DimensaoConformidade)).And().ArePublic().And().HaveName(nome).Should().Exist();

    [Fact(DisplayName = "As constantes públicas de DimensaoConformidade são exatamente as dimensões conhecidas")]
    public void ConstantesPublicas_SaoAsDimensoesConhecidas()
    {
        SoAsDimensoes(NomesEsperados).Check(ArquiteturaDaSelecao.Produto);

        foreach (string nome in NomesEsperados)
        {
            ExisteADimensao(nome).Check(ArquiteturaDaSelecao.Produto);
        }
    }

    [Fact(DisplayName = "Controle: a regra reprova uma dimensão a mais no tipo e uma dimensão esperada que ele não tem")]
    public void Controle_RegraReprovaDimensaoAMaisEAMenos()
    {
        Action aMais = () => SoAsDimensoes(NomesEsperados.Skip(1)).Check(ArquiteturaDaSelecao.Produto);
        Action aMenos = () => ExisteADimensao("DimensaoInventada").Check(ArquiteturaDaSelecao.Produto);

        aMais.Should().Throw<FailedArchRuleException>();
        aMenos.Should().Throw<FailedArchRuleException>();
    }
}
