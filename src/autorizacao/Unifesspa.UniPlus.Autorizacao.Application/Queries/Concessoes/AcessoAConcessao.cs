namespace Unifesspa.UniPlus.Autorizacao.Application.Queries.Concessoes;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Errors;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Concessoes;
using Unifesspa.UniPlus.Autorizacao.Application.Permissoes;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Decide, conforme a permissão vigente, a leitura que as permissões de administrar e de consultar concessões dão, e a
/// exposição do e-mail. É o ponto único dessa decisão, nas concessões e nas instalações: sem decisão permitida, nenhum
/// dado sai, e a recusa das duas permissões é registrada (ADR-0153). Quem lê registra cada item exibido, identificado
/// somente pelo Id, nunca pelo e-mail. A falha de qualquer registro impede a resposta.
/// </summary>
internal static class AcessoAConcessao
{
    private static readonly PermissionRequirement Administrar =
        CatalogoDePermissoes<PermissaoAutorizacao>.Obter(PermissaoAutorizacao.ConcessoesAdministrar).Requisito;

    private static readonly PermissionRequirement Consultar =
        CatalogoDePermissoes<PermissaoAutorizacao>.Obter(PermissaoAutorizacao.ConcessoesConsultar).Requisito;

    /// <param name="resourceId">O item lido; nulo na lista e no item que não existe.</param>
    /// <param name="resourceTipo">O tipo que a borda da rota decide: uma concessão pode ser restrita por tipo.</param>
    public static async Task<(DecisaoPermitida? Permitida, bool ComEmail, ResultadoDoAcesso Resultado)> DecidirAsync(
        IVerificadorDeAcesso verificador, Guid? resourceId, CancellationToken cancellationToken,
        string resourceTipo = ResourceTiposAutorizacao.Concessao)
    {
        DecisaoDeAcesso administracao = await AvaliarAsync(verificador, Administrar, resourceTipo, resourceId, cancellationToken).ConfigureAwait(false);
        DecisaoDeAcesso consulta = administracao is DecisaoPermitida ? administracao
            : await AvaliarAsync(verificador, Consultar, resourceTipo, resourceId, cancellationToken).ConfigureAwait(false);
        DecisaoPermitida? permitida = administracao as DecisaoPermitida ?? consulta as DecisaoPermitida;
        if (permitida is null)
        {
            await verificador.RegistrarDesfechoAsync([administracao, consulta], IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);
        }

        return (permitida, administracao is DecisaoPermitida, DesfechoCombinadoDoAcesso.De([administracao, consulta]));
    }

    /// <summary>A recusa de quem pediu uma concessão: não encontrada, salvo o termo de confidencialidade pendente.</summary>
    public static DomainError Recusa(Guid concessaoId, ResultadoDoAcesso resultado) =>
        resultado == ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente
            ? ErrosDoAcesso.AceiteDoTermoDeConfidencialidadePendente : ConcessaoHandlerErros.NaoEncontrada(concessaoId);

    private static Task<DecisaoDeAcesso> AvaliarAsync(
        IVerificadorDeAcesso verificador, PermissionRequirement permissao, string resourceTipo, Guid? resourceId,
        CancellationToken cancellationToken) =>
        verificador.AvaliarAsync(
            permissao, ResourceContext.From(resourceTipo, permissao.Sensibilidade, resourceId: resourceId).Value, cancellationToken);
}
