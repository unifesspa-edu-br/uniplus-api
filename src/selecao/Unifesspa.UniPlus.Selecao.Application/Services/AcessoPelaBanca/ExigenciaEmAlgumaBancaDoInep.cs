namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

/// <summary>
/// Decide o pedido que exige uma permissão em ao menos uma das bancas do processo que consultam o INEP e registra o desfecho,
/// como o pedido sobre um só recurso: a decisão que permitiu o pedido, ou, sem nenhuma que permita, a que deu a recusa devolvida
/// à pessoa. O registro nomeia a banca dessa decisão e nada do que a resposta vai entregar.
/// </summary>
internal static class ExigenciaEmAlgumaBancaDoInep
{
    /// <summary>
    /// O desfecho do pedido, já registrado. A pessoa sem identidade completa não tem decisão a registrar; o contexto que não
    /// monta o recurso é negado sem decisão, e sem nenhum contexto o pedido é negado sem registro, pois não há recurso a nomear.
    /// </summary>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro exigido não foi gravado.</exception>
    internal static async Task<ResultadoDoAcesso> ExigirAsync(
        IVerificadorDeAcesso verificador, Guid processoId, IReadOnlyList<AtoAutorizadoDaBanca> contextos,
        PermissaoSelecao permissao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(verificador);
        ArgumentNullException.ThrowIfNull(contextos);

        DecisaoDeAcesso? decisiva = await DecisaoDeterminanteAsync(verificador, processoId, contextos, permissao, cancellationToken)
            .ConfigureAwait(false);
        if (decisiva is null)
        {
            return ResultadoDoAcesso.Negado;
        }

        await verificador.RegistrarDesfechoAsync([decisiva], IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);

        return decisiva.Resultado;
    }

    // A permitida e a sem sujeito encerram a busca; sem elas vale a recusa mais específica, e a negada simples só fica
    // enquanto nenhum contexto der impedimento ou aceite pendente.
    private static async Task<DecisaoDeAcesso?> DecisaoDeterminanteAsync(
        IVerificadorDeAcesso verificador, Guid processoId, IReadOnlyList<AtoAutorizadoDaBanca> contextos,
        PermissaoSelecao permissao, CancellationToken cancellationToken)
    {
        DecisaoDeAcesso? recusa = null;
        foreach (AtoAutorizadoDaBanca contexto in contextos)
        {
            DecisaoDeAcesso? decisao = await AvaliarNoContextoAsync(verificador, processoId, contexto, permissao, cancellationToken)
                .ConfigureAwait(false);
            if (decisao is DecisaoPermitida or SemSujeito)
            {
                return decisao;
            }

            recusa = RecusaMaisEspecifica(recusa, decisao);
        }

        return recusa;
    }

    private static DecisaoDeAcesso? RecusaMaisEspecifica(DecisaoDeAcesso? atual, DecisaoDeAcesso? nova) =>
        nova is null || (atual is not null && nova.Resultado is ResultadoDoAcesso.Negado) ? atual : nova;

    private static async Task<DecisaoDeAcesso?> AvaliarNoContextoAsync(
        IVerificadorDeAcesso verificador, Guid processoId, AtoAutorizadoDaBanca contexto,
        PermissaoSelecao permissao, CancellationToken cancellationToken)
    {
        Result<ResourceContext> recurso = contexto.Recurso(processoId, permissao.Requisito.Sensibilidade);
        return recurso.IsSuccess
            ? await verificador.AvaliarAsync(permissao.Requisito, recurso.Value!, cancellationToken).ConfigureAwait(false)
            : null;
    }
}
