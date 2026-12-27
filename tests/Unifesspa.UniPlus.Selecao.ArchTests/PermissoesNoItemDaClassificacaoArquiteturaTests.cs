namespace Unifesspa.UniPlus.Selecao.ArchTests;

using System.Globalization;

using ArchUnitNET.Domain;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

/// <summary>
/// O filtro das rotas do item da classificação decide sobre dado pessoal, e o avaliador nega, mesmo a quem tem a concessão,
/// a permissão que não declara base legal.
/// </summary>
public sealed class PermissoesNoItemDaClassificacaoArquiteturaTests
{
    [Fact(DisplayName = "Toda permissão exigida no item da classificação declara base legal")]
    public void Permissoes_NoItemDaClassificacao_DeclaramBaseLegal()
    {
        PermissaoSelecao[] exigidas = ExigidasNoItemDaClassificacao();

        exigidas.Should().NotBeEmpty();
        exigidas
            .Where(static permissao => string.IsNullOrWhiteSpace(
                CatalogoDePermissoes<PermissaoSelecao>.Obter(permissao).Requisito.BaseLegalPadrao))
            .Should().BeEmpty();
    }

    private static PermissaoSelecao[] ExigidasNoItemDaClassificacao() =>
    [
        .. MethodMembers()
            .That().AreDeclaredIn(Types().That().ResideInNamespaceMatching(@"^Unifesspa\.UniPlus\.Selecao\.API\."))
            .GetObjects(ArquiteturaDaSelecao.Produto)
            .SelectMany(static metodo => metodo.AttributeInstances)
            .Where(static atributo => atributo.Type.FullName == typeof(ExigePermissaoNoItemDaClassificacaoAttribute).FullName)
            .SelectMany(static atributo => atributo.AttributeArguments)
            .Select(static argumento => (PermissaoSelecao)Convert.ToInt32(argumento.Value, CultureInfo.InvariantCulture))
            .Distinct(),
    ];
}
