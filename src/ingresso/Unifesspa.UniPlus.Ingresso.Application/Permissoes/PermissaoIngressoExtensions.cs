namespace Unifesspa.UniPlus.Ingresso.Application.Permissoes;

using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Contracts;

/// <summary>Leitura da definição de um <see cref="PermissaoIngresso"/> (ADR-0151).</summary>
public static class PermissaoIngressoExtensions
{
    extension(PermissaoIngresso permissao)
    {
        /// <summary>Requisito que o ponto de decisão avalia.</summary>
        public PermissionRequirement Requisito => CatalogoDePermissoes<PermissaoIngresso>.Obter(permissao).Requisito;
    }
}
