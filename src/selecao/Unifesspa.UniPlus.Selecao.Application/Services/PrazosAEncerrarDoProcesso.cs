namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Domain.Interfaces;
using Domain.ProcessosSeletivos.Formularios;
using Domain.ValueObjects;

using Kernel.Results;

public sealed class PrazosAEncerrarDoProcesso(PrazoDoFormularioResolver resolver, IEncerramentoDoPrazoRepository repositorio)
{
    public async Task<IReadOnlyList<(CodigoDoFormulario CodigoDoFormulario, DateTimeOffset Fim, IReadOnlyList<Guid> Preenchimentos)>> ListarAsync(
        Guid processoId, DateTimeOffset agora, int limitePorFormulario, CancellationToken cancellationToken)
    {
        Result<IReadOnlyDictionary<CodigoDoFormulario, JanelaDeTempo>> prazos = await resolver.PrazosAsync(processoId, cancellationToken).ConfigureAwait(false);
        if (prazos.IsFailure)
            throw new InvalidOperationException($"Não foi possível resolver os prazos do processo {processoId}: {prazos.Error}");
        List<(CodigoDoFormulario, DateTimeOffset, IReadOnlyList<Guid>)> pendentes = [];
        foreach ((CodigoDoFormulario codigo, DateTimeOffset fim) in prazos.Value!
            .Where(prazo => prazo.Value.Fim is { } fim && fim < agora)
            .Select(prazo => (prazo.Key, prazo.Value.Fim.GetValueOrDefault())))
        {
            IReadOnlyList<Guid> ids = await repositorio.ListarPreenchimentosAsync(processoId, codigo.Valor, fim, limitePorFormulario, cancellationToken).ConfigureAwait(false);
            if (ids.Count > 0)
                pendentes.Add((codigo, fim, ids));
        }
        return pendentes;
    }
}
