namespace Unifesspa.UniPlus.Autorizacao.Application.Queries.Concessoes;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Application.Permissoes;

/// <summary>
/// Decide a leitura e a exposição do e-mail conforme a permissão vigente. É o ponto único da leitura de concessões
/// no detalhe e na lista: sem decisão permitida, nenhum dado sai. A falha do registro também impede a resposta;
/// cada registro identifica a concessão somente pelo Id, nunca pelo e-mail.
/// </summary>
internal static class AcessoAConcessao
{
    private static readonly PermissionRequirement Administrar =
        CatalogoDePermissoes<PermissaoAutorizacao>.Obter(PermissaoAutorizacao.ConcessoesAdministrar).Requisito;

    private static readonly PermissionRequirement Consultar =
        CatalogoDePermissoes<PermissaoAutorizacao>.Obter(PermissaoAutorizacao.ConcessoesConsultar).Requisito;

    public static async Task<(DecisaoPermitida? Permitida, bool ComEmail, ResultadoDoAcesso Resultado)> LiberarAsync(
        IVerificadorDeAcesso verificador, IReadOnlyList<Guid> ids, CancellationToken cancellationToken)
    {
        DecisaoDeAcesso administracao = await AvaliarAsync(verificador, Administrar, cancellationToken).ConfigureAwait(false);
        DecisaoDeAcesso consulta = administracao is DecisaoPermitida ? administracao
            : await AvaliarAsync(verificador, Consultar, cancellationToken).ConfigureAwait(false);
        DecisaoPermitida? permitida = administracao as DecisaoPermitida ?? consulta as DecisaoPermitida;
        if (permitida is not null && ids.Count > 0)
        {
            await verificador.RegistrarParaCadaAsync(permitida, ResourceTiposAutorizacao.Concessao, ids, cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        return (permitida, administracao is DecisaoPermitida, DesfechoCombinadoDoAcesso.De([administracao, consulta]));
    }

    private static Task<DecisaoDeAcesso> AvaliarAsync(
        IVerificadorDeAcesso verificador, PermissionRequirement permissao, CancellationToken cancellationToken) =>
        verificador.AvaliarAsync(
            permissao, ResourceContext.From(ResourceTiposAutorizacao.Concessao, permissao.Sensibilidade).Value, cancellationToken);
}
