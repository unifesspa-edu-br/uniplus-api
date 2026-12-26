namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

/// <summary>Uma das permissões que bastam para o pedido, na banca em que ela se decide.</summary>
internal sealed record AlternativaDeAcesso(AtoAutorizadoDaBanca Ato, PermissaoSelecao Permissao);

/// <summary>
/// Decide o pedido que se satisfaz com qualquer uma das alternativas. A exigência registra o desfecho, como o pedido sobre um só recurso: a
/// decisão que permitiu o pedido, ou, sem nenhuma que permita, a que deu a recusa devolvida à pessoa. O registro nomeia a banca e a
/// permissão dessa decisão e nada do que a resposta vai entregar. A pergunta sobre o que a pessoa pode não registra nada.
/// Quem registra junto com o que vai entregar pede só a decisão determinante.
/// </summary>
internal static class ExigenciaDeAlgumaAlternativa
{
    /// <summary>
    /// O desfecho do pedido, já registrado. A pessoa sem identidade completa não tem decisão a registrar; a alternativa que não
    /// monta o recurso é negada sem decisão, e sem nenhuma alternativa o pedido é negado sem registro, pois não há recurso a nomear.
    /// </summary>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro exigido não foi gravado.</exception>
    internal static Task<ResultadoDoAcesso> ExigirAsync(IVerificadorDeAcesso verificador, Guid processoId,
        IReadOnlyList<AlternativaDeAcesso> alternativas, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(alternativas);

        return ExigenciaEmAlgumRecurso.ExigirAsync(verificador, ComRecurso(alternativas, processoId), cancellationToken);
    }

    /// <summary>Registra a decisão que permite ou cada negativa das alternativas avaliadas.</summary>
    internal static Task<ResultadoDoAcesso> ExigirComTodasAsNegativasAsync(IVerificadorDeAcesso verificador, Guid processoId,
        IReadOnlyList<AlternativaDeAcesso> alternativas, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(alternativas);
        return ExigenciaEmAlgumRecurso.ExigirComTodasAsNegativasAsync(verificador, ComRecurso(alternativas, processoId), cancellationToken);
    }

    /// <summary>
    /// O desfecho do pedido sem registrar acesso: permitido por alguma alternativa, ou a recusa mais específica que alguma deu. A
    /// identidade incompleta e a permissão concedida encerram a busca; o impedimento e o aceite pendente valem quando nenhuma alternativa
    /// permite, e a ausência de concessão ou de alternativa é negada.
    /// </summary>
    internal static async Task<ResultadoDoAcesso> PodeAsync(IVerificadorDeAcesso verificador, Guid processoId,
        IReadOnlyList<AlternativaDeAcesso> alternativas, CancellationToken cancellationToken)
    {
        ResultadoDoAcesso recusa = ResultadoDoAcesso.Negado;
        foreach (AlternativaDeAcesso alternativa in alternativas)
        {
            ResultadoDoAcesso desfecho = await CapacidadesNosAtosDoInep
                .PodeNoContextoAsync(verificador, processoId, alternativa.Ato, alternativa.Permissao, cancellationToken).ConfigureAwait(false);
            if (desfecho is ResultadoDoAcesso.Permitido or ResultadoDoAcesso.IdentidadeIncompleta)
            {
                return desfecho;
            }

            recusa = desfecho is ResultadoDoAcesso.Negado ? recusa : desfecho;
        }

        return recusa;
    }

    /// <summary>
    /// A decisão que determina o pedido, sem registrá-la: quem chama registra o desfecho antes de entregar qualquer dado. A permitida e a sem
    /// sujeito encerram a busca; sem elas vale a recusa mais específica, e a negada simples só fica enquanto nenhuma alternativa der
    /// impedimento ou aceite pendente. É nula sem alternativa ou quando nenhuma monta o recurso, e então o pedido é negado.
    /// </summary>
    internal static Task<DecisaoDeAcesso?> DecisaoDeterminanteAsync(IVerificadorDeAcesso verificador, Guid processoId,
        IReadOnlyList<AlternativaDeAcesso> alternativas, CancellationToken cancellationToken) =>
        ExigenciaEmAlgumRecurso.DecisaoDeterminanteAsync(verificador, ComRecurso(alternativas, processoId), cancellationToken);

    // Sob demanda: cada recurso é montado só quando vai ser avaliado.
    private static IEnumerable<(PermissionRequirement Requisito, ResourceContext Recurso)> ComRecurso(
        IReadOnlyList<AlternativaDeAcesso> alternativas, Guid processoId) =>
        from alternativa in alternativas
        let requisito = alternativa.Permissao.Requisito
        let recurso = alternativa.Ato.Recurso(processoId, requisito.Sensibilidade)
        where recurso.IsSuccess
        select (requisito, recurso.Value!);
}
