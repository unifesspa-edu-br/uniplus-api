namespace Unifesspa.UniPlus.Selecao.ArchTests;

using ArchUnitNET.Domain;
using ArchUnitNET.Fluent.Syntax.Elements.Members.MethodMembers;
using ArchUnitNET.Fluent.Syntax.Elements.Types;
using ArchUnitNET.xUnit;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

/// <summary>
/// Um cálculo da classificação gravado não ganha linhas. A Application e a Infrastructure enxergam os membros internos do domínio, então
/// o compilador não as impede de criar uma linha avulsa: a regra confere que só o próprio registro cria as partes dele, e de uma vez.
/// </summary>
public sealed class LinhasDoCalculoSoPeloAgregadoTests
{
    private const string Entidades = @"^Unifesspa\.UniPlus\.Selecao\.Domain\.Entities\.";

    // O nome vale também para as classes que o compilador gera dentro de cada tipo, como as das expressões lambda.
    private const string QuemMontaORegistro = Entidades + @"(CalculoDaClassificacao|OfertaDoCalculo|ParticipacaoNoCalculo|EdicaoComparadaNaNota)(\+|$)";

    private static readonly Architecture Arquitetura = ArquiteturaDaSelecao.Produto;

    private static readonly System.Type[] Partes =
    [
        typeof(OfertaDoCalculo), typeof(VagasDaOfertaNoCalculo), typeof(ParticipacaoNoCalculo), typeof(EdicaoComparadaNaNota),
        typeof(EliminacaoNaEdicaoComparada), typeof(ClassificadoNaVaga), typeof(ColocacaoNaListaDoCalculo), typeof(InscricaoNoCalculo),
    ];

    [Fact(DisplayName = "Só o registro do cálculo cria as linhas dele")]
    public void PartesDoCalculo_CriadasSoPeloRegistro() =>
        RegraDaCriacao(Types().That().ResideInNamespaceMatching(@"^Unifesspa\.UniPlus\.").And().DoNotHaveFullNameMatching(QuemMontaORegistro))
            .Check(Arquitetura);

    [Theory(DisplayName = "A regra reprova quem cria linhas do cálculo, inclusive dentro de expressão lambda")]
    [InlineData("CalculoDaClassificacao")]
    [InlineData("OfertaDoCalculo")]
    [InlineData("ParticipacaoNoCalculo")]
    [InlineData("EdicaoComparadaNaNota")]
    public void CriacaoDeParte_ForaDoPermitido_RegraReprova(string tipo) =>
        RegraDaCriacao(Types().That().HaveFullNameMatching($@"{Entidades}{tipo}(\+|$)"))
            .Evaluate(Arquitetura).Should().Contain(static resultado => !resultado.Passed);

    [Fact(DisplayName = "A regra encontra a criação de cada uma das oito partes, para não passar vazia")]
    public void CriacaoDasPartes_EncontradaPelaRegra() =>
        CriacaoDasPartes().GetObjects(Arquitetura).Select(static metodo => metodo.DeclaringType.FullName)
            .Should().BeEquivalentTo(Partes.Select(static parte => parte.FullName));

    [Fact(DisplayName = "O cálculo e as partes dele não têm construtor acessível fora da própria classe")]
    public void PartesDoCalculo_SoComConstrutorPrivado() =>
        MethodMembers().That().AreConstructors().And().AreDeclaredIn([typeof(CalculoDaClassificacao), .. Partes])
            .Should().BePrivate()
            .Because("um construtor acessível criaria uma linha sem passar pela criação que a regra confere")
            .Check(Arquitetura);

    [Fact(DisplayName = "O repositório do cálculo só sabe adicionar um cálculo inteiro")]
    public void RepositorioDoCalculo_SoExpoeAdicionar()
    {
        string contrato = typeof(ICalculosDaClassificacaoRepository).FullName!;
        IType[] tipos = [.. Arquitetura.Types.Where(tipo => tipo.FullName == contrato || tipo.ImplementedInterfaces.Any(item => item.FullName == contrato))];

        tipos.Should().HaveCount(2, "são o contrato e a implementação dele");
        tipos.Single(tipo => tipo.FullName == contrato).ImplementedInterfaces.Should().BeEmpty("um contrato herdado traria outras operações");
        foreach (IType tipo in tipos)
        {
            MethodMember metodo = tipo.Members.OfType<MethodMember>()
                .Where(static membro => membro.MethodForm == MethodForm.Normal && membro.Visibility != Visibility.Private).Should().ContainSingle().Which;
            metodo.Name.Should().StartWith($"{nameof(ICalculosDaClassificacaoRepository.Adicionar)}(");
            metodo.Parameters.Select(static parametro => parametro.FullName).Should().Equal(typeof(CalculoDaClassificacao).FullName);
        }
    }

    private static TypesShouldConjunctionWithDescription RegraDaCriacao(GivenTypesConjunction tipos) =>
        tipos.Should().NotCallAny(CriacaoDasPartes()).Because("calcular de novo cria outro cálculo; o gravado não recebe linha nova");

    private static GivenMethodMembersConjunction CriacaoDasPartes() =>
        MethodMembers().That().HaveNameStartingWith("Registrar(").And().AreDeclaredIn(Partes);
}
