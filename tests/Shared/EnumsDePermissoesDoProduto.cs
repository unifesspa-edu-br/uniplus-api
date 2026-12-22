namespace Unifesspa.UniPlus.TestSupport;

/// <summary>
/// Os enums de permissões do produto, um por módulo: a lista que o teste de arquitetura confere contra o que o código
/// declara e que o teste do host confere contra o que ele registra. Módulo novo entra aqui junto com o registro.
/// </summary>
public static class EnumsDePermissoesDoProduto
{
    public static IReadOnlyList<string> NomesCompletos { get; } =
    [
        "Unifesspa.UniPlus.Authorization.Catalogo.PermissaoAutorizacao",
        "Unifesspa.UniPlus.Configuracao.Application.Permissoes.PermissaoConfiguracao",
        "Unifesspa.UniPlus.Ingresso.Application.Permissoes.PermissaoIngresso",
        "Unifesspa.UniPlus.OrganizacaoInstitucional.Application.Permissoes.PermissaoOrganizacao",
        "Unifesspa.UniPlus.Publicacoes.Application.Permissoes.PermissaoPublicacoes",
        "Unifesspa.UniPlus.Selecao.Application.Permissoes.PermissaoSelecao",
    ];
}
