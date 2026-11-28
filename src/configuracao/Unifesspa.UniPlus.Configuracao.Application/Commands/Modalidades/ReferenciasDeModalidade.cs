namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Modalidades;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Confere que os códigos de outras modalidades citados por uma modalidade — <c>ComposicaoOrigem</c> e os
/// parâmetros de remanejamento (destino/par/fallback) — existem como modalidade viva (invariante 7). Cada
/// recusa aponta o campo da citação inexistente.
/// </summary>
internal static class ReferenciasDeModalidade
{
    /// <summary>
    /// Só se confere a citação cujo próprio campo foi aceito: o código recusado por formato ou por coerência
    /// não tem o que procurar no banco. A existência de cada código aceito se confere independentemente da
    /// regra de remanejamento, cuja recusa não depende dele. Uma consulta só diz se todas existem; só quando
    /// alguma falta é que cada uma é consultada, para apontar o campo certo.
    /// </summary>
    public static async Task<IReadOnlyList<FieldError>> RecusasAsync(
        DeclaracaoDaModalidade declaracao,
        IReadOnlyList<FieldError> recusasDeCampo,
        IModalidadeRepository repository,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<(string Campo, string Codigo)> aceitas = [.. Citadas(declaracao)
            .Where(citada => !recusasDeCampo.Any(recusa => recusa.Field == citada.Campo))];

        return aceitas.Count == 0
            || await repository.CodigosVivosExistemAsync([.. aceitas.Select(static a => a.Codigo).Distinct(StringComparer.Ordinal)], cancellationToken).ConfigureAwait(false)
                ? []
                : await InexistentesAsync(aceitas, repository, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<IReadOnlyList<FieldError>> InexistentesAsync(
        IReadOnlyList<(string Campo, string Codigo)> citadas, IModalidadeRepository repository, CancellationToken cancellationToken)
    {
        List<FieldError> recusas = [];
        foreach ((string campo, string codigo) in citadas)
        {
            if (!await repository.CodigosVivosExistemAsync([codigo], cancellationToken).ConfigureAwait(false))
            {
                recusas.Add(new FieldError(campo, RecusaDaReferenciaInexistente()));
            }
        }

        return recusas;
    }

    private static IEnumerable<(string Campo, string Codigo)> Citadas(DeclaracaoDaModalidade declaracao)
    {
        (string Campo, string? Codigo)[] declaradas =
        [
            ("composicaoOrigem", declaracao.ComposicaoOrigem),
            ("remanejamento.destino", declaracao.RemanejamentoDestino),
            ("remanejamento.par", declaracao.RemanejamentoPar),
            ("remanejamento.fallback", declaracao.RemanejamentoFallback),
        ];

        return declaradas
            .Where(static d => !string.IsNullOrWhiteSpace(d.Codigo))
            .Select(static d => (d.Campo, d.Codigo!));
    }

    private static DomainError RecusaDaReferenciaInexistente() =>
        new(ModalidadeErrorCodes.ReferenciaInexistenteOuInativa,
            "Um ou mais códigos de modalidade referenciados (origem ou remanejamento) "
            + "não correspondem a modalidades vivas.");
}
