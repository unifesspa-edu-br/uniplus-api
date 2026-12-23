namespace Unifesspa.UniPlus.ArchTests.SolutionRules;

using ArchUnitNET.Domain;
using ArchUnitNET.xUnit;

using AwesomeAssertions;

using Unifesspa.UniPlus.ArchTests.TestSupport;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

/// <summary>
/// A verificação de saúde só alcança a chave cuja constante traz <see cref="ChaveDoVaultAttribute"/>: a constante que nomeia
/// uma chave e não traz a marca deixaria a falta dessa chave sem aviso.
/// </summary>
public sealed class ChavesDoVaultMarcadasTests
{
    private static readonly string[] NomesDeConstanteDeChave = ["NomeDaChave", "NomeDaChaveDeCifra", "EncryptionKeyName"];

    [Fact]
    public void CamposDosTiposDeChavesDeCifra_TemAMarca()
    {
        Architecture arquitetura = ArquiteturaDasTravas.Produto;
        IType[] declarantes = [.. Types().That().HaveNameEndingWith("EncryptionKeys").GetObjects(arquitetura)];
        FieldMembers().That().AreDeclaredIn(declarantes).GetObjects(arquitetura).Should().NotBeEmpty();

        FieldMembers().That().AreDeclaredIn(declarantes).Should()
            .HaveAnyAttributes(typeof(ChaveDoVaultAttribute)).Check(arquitetura);
    }

    [Fact]
    public void CamposComNomeDeConstanteDeChave_TemAMarca()
    {
        Architecture arquitetura = ArquiteturaDasTravas.Produto;
        FieldMember[] campos = [.. FieldMembers().GetObjects(arquitetura)
            .Where(static campo => NomesDeConstanteDeChave.Contains(campo.Name, StringComparer.Ordinal))];
        campos.Select(static campo => campo.Name).Distinct().Should().BeEquivalentTo(NomesDeConstanteDeChave);

        FieldMembers().That().Are(campos).Should()
            .HaveAnyAttributes(typeof(ChaveDoVaultAttribute)).Check(arquitetura);
    }
}
