namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

/// <summary>
/// Decide o pedido que exige uma permissão em ao menos um dos recursos do processo (as bancas que consultam o INEP, as fases) e
/// registra o desfecho, como o pedido sobre um só recurso: a decisão que permitiu o pedido, ou, sem nenhuma que permita, a que deu a
/// recusa devolvida à pessoa. O registro nomeia o recurso dessa decisão e nada do que a resposta vai entregar.
/// </summary>
internal static class ExigenciaEmAlgumRecurso
{
    /// <summary>
    /// O desfecho do pedido, já registrado. A pessoa sem identidade completa não tem decisão a registrar; sem nenhum recurso o
    /// pedido é negado sem registro, pois não há recurso a nomear.
    /// </summary>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro exigido não foi gravado.</exception>
    internal static async Task<ResultadoDoAcesso> ExigirAsync(IVerificadorDeAcesso verificador,
        IEnumerable<(PermissionRequirement Requisito, ResourceContext Recurso)> alternativas, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(verificador);
        ArgumentNullException.ThrowIfNull(alternativas);

        DecisaoDeAcesso? decisiva = await DecisaoDeterminanteAsync(verificador, alternativas, cancellationToken).ConfigureAwait(false);
        if (decisiva is null)
        {
            return ResultadoDoAcesso.Negado;
        }

        await verificador.RegistrarDesfechoAsync([decisiva], IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);

        return decisiva.Resultado;
    }

    /// <summary>Registra a decisão que permite ou, quando todas recusam, cada negativa.</summary>
    internal static async Task<ResultadoDoAcesso> ExigirComTodasAsNegativasAsync(IVerificadorDeAcesso verificador,
        IEnumerable<(PermissionRequirement Requisito, ResourceContext Recurso)> alternativas, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(verificador);
        ArgumentNullException.ThrowIfNull(alternativas);
        List<DecisaoDeAcesso> negativas = [];
        DecisaoDeAcesso? decisiva = await AvaliarAsync(verificador, alternativas, negativas, cancellationToken).ConfigureAwait(false);
        if (decisiva is null)
        {
            return ResultadoDoAcesso.Negado;
        }

        IReadOnlyCollection<DecisaoDeAcesso> desfecho = decisiva is DecisaoPermitida or SemSujeito ? [decisiva] : negativas;
        await verificador.RegistrarDesfechoAsync(desfecho, IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);
        return decisiva.Resultado;
    }

    /// <summary>
    /// A decisão que determina o pedido, sem registrá-la: quem chama registra o desfecho antes de entregar qualquer dado. A permitida e a sem
    /// sujeito encerram a busca; sem elas vale a recusa mais específica, e a negada simples só fica enquanto nenhum recurso der
    /// impedimento ou aceite pendente. É nula sem recurso.
    /// </summary>
    internal static Task<DecisaoDeAcesso?> DecisaoDeterminanteAsync(IVerificadorDeAcesso verificador,
        IEnumerable<(PermissionRequirement Requisito, ResourceContext Recurso)> alternativas, CancellationToken cancellationToken) =>
        AvaliarAsync(verificador, alternativas, [], cancellationToken);

    private static async Task<DecisaoDeAcesso?> AvaliarAsync(IVerificadorDeAcesso verificador,
        IEnumerable<(PermissionRequirement Requisito, ResourceContext Recurso)> alternativas,
        List<DecisaoDeAcesso> negativas, CancellationToken cancellationToken)
    {
        DecisaoDeAcesso? recusa = null;
        foreach ((PermissionRequirement requisito, ResourceContext recurso) in alternativas)
        {
            DecisaoDeAcesso decisao = await verificador.AvaliarAsync(requisito, recurso, cancellationToken).ConfigureAwait(false);
            if (decisao is DecisaoPermitida or SemSujeito)
            {
                return decisao;
            }

            negativas.Add(decisao);
            recusa = recusa is not null && decisao.Resultado is ResultadoDoAcesso.Negado ? recusa : decisao;
        }

        return recusa;
    }
}
