namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

/// <summary>
/// Decide o pedido que exige uma permissão em ao menos um dos recursos do processo (as bancas que consultam o INEP, as fases) e
/// registra o desfecho, como o pedido sobre um só recurso: a decisão que permitiu o pedido, ou, sem nenhuma que permita, a recusa
/// de cada recurso avaliado. O registro nomeia o recurso de cada decisão e nada do que a resposta vai entregar.
/// </summary>
internal static class ExigenciaEmAlgumRecurso
{
    /// <summary>
    /// Todas as alternativas permitidas e a decisão da primeira avaliada. Sem nenhuma permitida, registra cada recusa em uma só
    /// chamada; a permitida e a pessoa sem identidade completa não são registradas aqui.
    /// </summary>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro exigido não foi gravado.</exception>
    internal static async Task<(IReadOnlyList<T> Permitidas, DecisaoDeAcesso? PrimeiraDecisao)> DecidirPermitidasRegistrandoRecusasAsync<T>(
        IVerificadorDeAcesso verificador, IEnumerable<(T Item, PermissionRequirement Requisito, ResourceContext Recurso)> alternativas,
        CancellationToken cancellationToken)
    {
        List<T> permitidas = [];
        List<DecisaoDeAcesso> decisoes = [];
        foreach ((T item, PermissionRequirement requisito, ResourceContext recurso) in alternativas)
        {
            DecisaoDeAcesso decisao = await verificador.AvaliarAsync(requisito, recurso, cancellationToken).ConfigureAwait(false);
            decisoes.Add(decisao);
            if (decisao is DecisaoPermitida) permitidas.Add(item);
        }

        if (permitidas.Count == 0 && decisoes.Count > 0 && decisoes.All(d => d is not SemSujeito))
            await verificador.RegistrarDesfechoAsync(decisoes, IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);
        return (permitidas, decisoes.FirstOrDefault());
    }

    /// <summary>
    /// O desfecho do pedido, já registrado. A pessoa sem identidade completa não tem decisão a registrar; sem nenhum recurso o
    /// pedido é negado sem registro, pois não há recurso a nomear. Sem recurso que permita, registra cada negativa em uma só
    /// chamada; com uma que permita, registra só essa.
    /// </summary>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro exigido não foi gravado.</exception>
    internal static async Task<ResultadoDoAcesso> ExigirAsync(IVerificadorDeAcesso verificador,
        IEnumerable<(PermissionRequirement Requisito, ResourceContext Recurso)> alternativas, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(verificador);
        ArgumentNullException.ThrowIfNull(alternativas);

        DecisaoDeAcesso? decisiva = await DecidirRegistrandoAsRecusasAsync(verificador, alternativas, cancellationToken).ConfigureAwait(false);
        if (decisiva is null)
        {
            return ResultadoDoAcesso.Negado;
        }

        if (decisiva is DecisaoPermitida)
        {
            await verificador.RegistrarDesfechoAsync([decisiva], IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);
        }

        return decisiva.Resultado;
    }

    /// <summary>
    /// A decisão que determina o pedido, com a recusa registrada: sem nenhuma que permita, registra cada negativa em uma só
    /// chamada; a permitida e a sem sujeito não são registradas aqui. É nula quando não há recurso em que decidir.
    /// </summary>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro exigido não foi gravado.</exception>
    internal static async Task<DecisaoDeAcesso?> DecidirRegistrandoAsRecusasAsync(IVerificadorDeAcesso verificador,
        IEnumerable<(PermissionRequirement Requisito, ResourceContext Recurso)> alternativas, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(verificador);
        ArgumentNullException.ThrowIfNull(alternativas);

        List<DecisaoDeAcesso> negativas = [];
        DecisaoDeAcesso? decisiva = await AvaliarAsync(verificador, alternativas, negativas, cancellationToken).ConfigureAwait(false);
        if (decisiva is DecisaoNegada)
        {
            await verificador.RegistrarDesfechoAsync(negativas, IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);
        }

        return decisiva;
    }

    // A permitida e a sem sujeito encerram a busca; sem elas vale a recusa mais específica, e a negada simples só fica enquanto
    // nenhum recurso der impedimento ou aceite pendente.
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
