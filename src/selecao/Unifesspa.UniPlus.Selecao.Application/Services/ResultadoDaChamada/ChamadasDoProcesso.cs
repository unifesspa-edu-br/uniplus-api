namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>As chamadas que podem ter resultado e as versões do edital que elas fixaram.</summary>
internal sealed record ChamadasLidas(IReadOnlyList<ChamadaPublicadaView> Chamadas, VersoesDoProcessoLidas Versoes);

/// <summary>
/// Lê as chamadas do processo que podem ter resultado: as publicadas até o instante e não excluídas. São duas consultas, qualquer que
/// seja o número de chamadas.
/// </summary>
public sealed class ChamadasDoProcesso(
    IChamadasPublicadasReader chamadas, IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope registroCodecs)
{
    internal async Task<ChamadasLidas> LerAsync(Guid processoId, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        // As chamadas são lidas antes das versões: a versão que uma chamada fixou já existe quando ela é publicada.
        IReadOnlyList<ChamadaPublicadaView> publicadas = await chamadas.DoProcessoAsync(processoId, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<VersaoConfiguracao> versoes = await processos.ObterVersoesAsync(processoId, cancellationToken).ConfigureAwait(false);

        return new([.. publicadas.Where(chamada => !chamada.Excluida && chamada.PublicadaEm <= instante)], new(versoes, registroCodecs));
    }
}
