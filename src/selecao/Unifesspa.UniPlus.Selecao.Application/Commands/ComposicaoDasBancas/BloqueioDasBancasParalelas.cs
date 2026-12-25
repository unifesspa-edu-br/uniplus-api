namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Bloqueia a banca junto com todas as paralelas a ela, inclusive as que a unidade cadastrou, antes de ler quem atua nelas e em que
/// horário. Com isso, de duas gravações que poriam a mesma pessoa em duas bancas no mesmo horário, a segunda vê a primeira.
/// </summary>
/// <remarks>
/// São paralelas as bancas do mesmo lugar (fase ou etapa), do mesmo tipo e que atendem os mesmos candidatos, ainda que o papel de cada uma
/// seja diferente.
/// Quem chama lê a configuração de novo depois do bloqueio: a banca cadastrada enquanto se esperava ainda não estava na lista, mas quem a
/// compõe também bloqueia esta, e a leitura posterior a enxerga.
/// </remarks>
public sealed class BloqueioDasBancasParalelas(LeituraDaDesignacao leitura, IComposicaoDaBancaRepository composicoes)
{
    /// <summary>Exige transação aberta. Sem configuração publicada que se possa ler, bloqueia só a própria banca.</summary>
    internal async Task BloquearAsync(Guid processoId, Guid bancaId, CancellationToken cancellationToken)
    {
        Result<BancasPublicadas?> publicadas = await leitura.BancasPublicadasAsync(processoId, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<Guid> paralelas = publicadas.IsSuccess && publicadas.Value is { } lidas ? lidas.Bancas.ParalelasA(bancaId) : [];
        await composicoes.TravarParaEncaminharAsync(processoId, [bancaId, .. paralelas], cancellationToken).ConfigureAwait(false);
    }
}
