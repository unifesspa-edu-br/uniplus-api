namespace Unifesspa.UniPlus.Ingresso.Application.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Application.Permissoes;
using Unifesspa.UniPlus.Ingresso.Contracts;

public sealed class PermissaoDeConsultarConvocadosTests
{
    [Fact(DisplayName = "A permissão que o outro módulo confere é a mesma do catálogo do Ingresso")]
    public void Contrato_EhAPermissaoDoCatalogo()
    {
        PermissaoDeConsultarConvocados.Requisito.Should()
            .BeEquivalentTo(PermissaoIngresso.ConvocacoesConsultar.Requisito, opcoes => opcoes.ComparingByMembers<PermissionRequirement>());
        CatalogoDePermissoes<PermissaoIngresso>.Obter(PermissaoIngresso.ConvocacoesConsultar).Nome.Should()
            .Be(PermissaoDeConsultarConvocados.Nome);
    }
}
