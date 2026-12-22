namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;

using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O recurso contra os itens que o edital declara publicar: os prazos já abertos e o aviso a quem vai publicar.</summary>
public sealed class RecursoContraOsItensPrevistos(IPrazoDeRecursoRepository prazos, DireitoDaPessoaDeRecorrer direito)
{
    /// <summary>
    /// O texto do aviso. O prazo de recurso guarda a versão do edital vigente na publicação do resultado, e por isso retificar depois não resolve.
    /// </summary>
    internal const string NinguemConseguiraRecorrer =
        "Se este resultado for publicado agora, ninguém conseguirá recorrer dele pelo sistema, e retificar o edital depois não resolve. "
        + "Antes de publicar, procure a equipe responsável pelo sistema.";

    internal async Task<IReadOnlyDictionary<Guid, PrazoDeRecurso>> PrazosPorAtoAsync(Guid processoSeletivoId, CancellationToken cancellationToken)
    {
        IReadOnlyList<PrazoDeRecurso> abertos = await prazos.ListarDoProcessoAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);

        return abertos.ToDictionary(static prazo => prazo.AtoId);
    }

    /// <summary>O aviso do item ainda não publicado; nulo quando não cabe recurso contra ele ou quando o sistema consegue recebê-lo.</summary>
    internal string? AvisoAntesDePublicar(ConfiguracaoPublicada configuracao, Guid itemId) =>
        RecursoContraOResultado.Do(configuracao, itemId) is { } recurso && !direito.RecebeRecurso(configuracao, recurso)
            ? NinguemConseguiraRecorrer
            : null;
}
