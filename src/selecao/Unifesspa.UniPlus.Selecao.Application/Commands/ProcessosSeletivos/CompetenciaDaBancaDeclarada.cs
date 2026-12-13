namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.ValueObjects;

using Kernel.Results;

/// <summary>
/// O que a declaração de uma banca diz sobre as modalidades da convocação, já resolvido no cadastro: as que a própria banca
/// atende, nulas quando ela não declara o filtro, e os itens de conferência, vazios quando a banca os omite.
/// </summary>
internal sealed record CompetenciaDaBancaDeclarada(
    Result<IReadOnlyList<ModalidadeDaConvocacaoCopiada>>? Modalidades, Result<IReadOnlyList<ItemDeConferencia>> Itens)
{
    /// <summary>As recusas das modalidades da banca e, depois, as dos itens.</summary>
    internal IEnumerable<FieldError> Errors => [.. Modalidades?.Errors ?? [], .. Itens.Errors];

    internal BancaRequerida AplicarEm(BancaRequerida banca)
    {
        if (Modalidades is not null)
        {
            banca.DeclararModalidades(Modalidades.Value!);
        }

        banca.DeclararItensDeConferencia(Itens.Value!);

        return banca;
    }

    internal BancaDaEtapa AplicarEm(BancaDaEtapa banca)
    {
        if (Modalidades is not null)
        {
            banca.DeclararModalidades(Modalidades.Value!);
        }

        banca.DeclararItensDeConferencia(Itens.Value!);

        return banca;
    }
}
