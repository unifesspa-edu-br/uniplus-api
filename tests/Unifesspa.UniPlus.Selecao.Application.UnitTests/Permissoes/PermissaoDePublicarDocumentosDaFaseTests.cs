namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Permissoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Contracts;

public sealed class PermissaoDePublicarDocumentosDaFaseTests
{
    [Fact(DisplayName = "A permissão que o outro módulo confere é a mesma do catálogo da Seleção")]
    public void Contrato_EhAPermissaoDoCatalogo()
    {
        PermissaoDePublicarDocumentosDaFase.Requisito.Should()
            .BeEquivalentTo(PermissaoSelecao.DocumentosDaFasePublicar.Requisito, opcoes => opcoes.ComparingByMembers<PermissionRequirement>());
        CatalogoDePermissoes<PermissaoSelecao>.Obter(PermissaoSelecao.DocumentosDaFasePublicar).Nome.Should()
            .Be(PermissaoDePublicarDocumentosDaFase.Nome);
    }
}
