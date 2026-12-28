namespace Unifesspa.UniPlus.Selecao.Application.Services.Portarias;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O termo que a pessoa não precisa assinar de novo: verificado, dela no mesmo processo, ligado a quem não foi retirado, e de
/// portarias que, juntas, cobrem todos os tipos de banca da portaria em que ela vai entrar.
/// </summary>
public sealed class TermoAproveitavel(IPortariaDeDesignacaoRepository portarias, ITermoAssinadoDaBancaRepository termos)
{
    internal async Task<TermoAssinadoDaBanca?> DaPessoaAsync(
        PortariaDeDesignacao destino, PessoaDaBanca pessoa, IReadOnlyList<AnaliseDoProcesso> analises, CancellationToken cancellationToken)
    {
        IReadOnlyList<PortariaDeDesignacao> daPessoa = await portarias
            .ListarDaPessoaAsync(destino.ProcessoSeletivoId, pessoa, cancellationToken).ConfigureAwait(false);
        ILookup<Guid, PortariaDeDesignacao> usos = Usos(daPessoa);
        if (usos.Count == 0)
        {
            return null;
        }

        IReadOnlyList<TermoAssinadoDaBanca> ligados = await termos.ListarAsync([.. usos.Select(uso => uso.Key)], cancellationToken)
            .ConfigureAwait(false);
        HashSet<TipoDeBanca> exigidos = Tipos([destino], analises);

        return ligados.FirstOrDefault(termo => termo.PodeSerAproveitado(destino.ProcessoSeletivoId, pessoa)
            && exigidos.IsSubsetOf(Tipos(usos[termo.Id], analises)));
    }

    private static ILookup<Guid, PortariaDeDesignacao> Usos(IEnumerable<PortariaDeDesignacao> daPessoa) =>
        daPessoa
            .SelectMany(portaria => portaria.Pessoas
                .Where(p => !p.Retirada && p.TermoId is not null)
                .Select(p => (TermoId: p.TermoId!.Value, Portaria: portaria)))
            .ToLookup(uso => uso.TermoId, uso => uso.Portaria);

    private static HashSet<TipoDeBanca> Tipos(IEnumerable<PortariaDeDesignacao> portarias, IReadOnlyList<AnaliseDoProcesso> analises) =>
        [.. analises.Where(a => portarias.Any(p => p.AplicaSeA(a.AnaliseId))).Select(a => a.Tipo)];
}
