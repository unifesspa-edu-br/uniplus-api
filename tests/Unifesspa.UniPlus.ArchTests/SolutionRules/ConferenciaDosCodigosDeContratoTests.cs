namespace Unifesspa.UniPlus.ArchTests.SolutionRules;

using ArchUnitNET.Domain;
using ArchUnitNET.xUnit;

using AwesomeAssertions;

using Unifesspa.UniPlus.ArchTests.TestSupport;
using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

public sealed class ConferenciaDosCodigosDeContratoTests
{
    [Fact]
    public void Rotulos_DeMembrosComPalavrasJuntas_SaoDiferentesDoNome()
    {
        FieldMember[] membros = [.. FieldMembers().That().HaveAnyAttributes(typeof(CodigoDeContratoAttribute))
            .GetObjects(ArquiteturaDasTravas.Produto)];
        membros.Should().NotBeEmpty();
        (FieldMember Membro, string? Rotulo)[] rotulos = [.. membros.Select(static membro => (Membro: membro,
            Rotulo: membro.AttributeInstances
            .Single(static atributo => atributo.Type.FullName == typeof(CodigoDeContratoAttribute).FullName)
            .AttributeArguments.Select(static argumento => argumento.Value).Skip(1).FirstOrDefault() as string))];
        rotulos.Should().OnlyContain(static item => item.Rotulo != null);
        string[] falhas = [.. rotulos.Where(static item => Enumerable.Range(1, item.Membro.Name.Length - 1)
                .Any(indice => char.IsLower(item.Membro.Name[indice - 1]) && char.IsUpper(item.Membro.Name[indice])))
            .Where(static item => item.Membro.Name == item.Rotulo)
            .Select(static item => $"{item.Membro.DeclaringType.FullName}.{item.Membro.Name}: {item.Rotulo}")];
        falhas.Should().BeEmpty();
    }

    [Fact]
    public void CodigosDePermissao_NaoUsamCodigoDeContrato()
    {
        Architecture arquitetura = ArquiteturaDasTravas.Produto;
        IType[] declarantes = [.. FieldMembers().That().HaveAnyAttributes(typeof(PermissaoAttribute))
            .GetObjects(arquitetura).Select(static campo => campo.DeclaringType).Distinct()];
        declarantes.Should().NotBeEmpty();

        FieldMembers().That().AreDeclaredIn(declarantes).Should()
            .NotHaveAnyAttributes(typeof(CodigoDeContratoAttribute)).Check(arquitetura);
    }

    [Fact]
    public void DeclarantesDeCodigosDeErro_SaoClassesSemCodigoDeContrato()
    {
        Architecture arquitetura = ArquiteturaDasTravas.Produto;
        IType[] declarantes = [.. Types().That().HaveFullNameStartingWith("Unifesspa.UniPlus.")
            .GetObjects(arquitetura).Where(static tipo => tipo.Name.EndsWith("ErrorCodes", StringComparison.Ordinal)
                || tipo.FullName == typeof(ErrosDaFronteiraHttp).FullName)];
        declarantes.Should().NotBeEmpty();
        Classes().That().Are(declarantes).GetObjects(arquitetura).Should().HaveCount(declarantes.Length);
        FieldMembers().That().AreDeclaredIn(declarantes).Should()
            .NotHaveAnyAttributes(typeof(CodigoDeContratoAttribute)).Check(arquitetura);
    }

    [Fact]
    public void ConferenciaDosCodigos_SoEDependenteDoCatalogoDeContrato()
    {
        Architecture arquitetura = ArquiteturaDasTravas.Produto;
        IType[] conferencia = [.. Types().That().HaveFullName(
            "Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato.ConferenciaDosCodigos").GetObjects(arquitetura)];
        conferencia.Should().ContainSingle();
        IType[] dependentes = [.. Types().That().DependOnAny(conferencia).GetObjects(arquitetura)];
        dependentes.Should().NotBeEmpty();
        dependentes.Should().OnlyContain(static tipo =>
            tipo.FullName.StartsWith("Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato.", StringComparison.Ordinal));
    }
}
