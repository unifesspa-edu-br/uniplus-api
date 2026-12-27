namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Encontra os julgamentos dos recursos contra os preliminares.</summary>
public sealed class JulgamentosDosRecursosDosPreliminares(
    IPrazoDeRecursoRepository prazos, IJulgamentosDoDefinitivoRepository julgamentos)
{
    internal async Task<IReadOnlyList<JulgamentoComposto>> ListarAsync(
        AtoAPublicar ato, ItemDeclaradoPelaVersaoVigente? item, CancellationToken cancellationToken)
    {
        if (ato.Calculo is null || ato.PublicacaoDoItem is not { Contexto: null, Item.Papel: PapelDaPublicacaoPrevista.Definitivo }
            || item is null)
        {
            return [];
        }

        IReadOnlyList<AtoDoProcesso>[] publicacoes = [.. RecursosContraOsPreliminares.PublicacoesPorPreliminar(item.Produto, item.Vigente.Configuracao, item.Ciclos)];
        return await ListarAsync(ato.Dados.ProcessoSeletivoId, publicacoes, null, cancellationToken).ConfigureAwait(false);
    }

    internal async Task<IReadOnlyList<JulgamentoComposto>> ListarAsync(Guid processoId,
        IReadOnlyList<AtoDoProcesso>[] publicacoes, Guid? chamadaEsperada, CancellationToken cancellationToken)
    {
        HashSet<Guid> atos = publicacoes.SelectMany(static itens => itens).Select(static publicacao => publicacao.Id).ToHashSet();
        IReadOnlyList<PrazoDeRecurso> doProcesso = await prazos.ListarDoProcessoAsync(processoId, cancellationToken).ConfigureAwait(false);
        Guid[] ids = [.. doProcesso.Where(prazo => atos.Contains(prazo.AtoId)).Select(static prazo => prazo.Id)];
        IReadOnlyList<(Guid InscricaoId, Guid JulgamentoId, Guid? ChamadaId)> encontrados = await julgamentos.ListarDecididosDosPrazosAsync(ids, cancellationToken).ConfigureAwait(false);
        if (encontrados.Any(julgamento => julgamento.ChamadaId != chamadaEsperada))
            throw new InvalidOperationException("A chamada do julgamento difere da chamada esperada para os preliminares.");
        return [.. encontrados.Select(static par => new JulgamentoComposto(par.InscricaoId, par.JulgamentoId))];
    }
}
