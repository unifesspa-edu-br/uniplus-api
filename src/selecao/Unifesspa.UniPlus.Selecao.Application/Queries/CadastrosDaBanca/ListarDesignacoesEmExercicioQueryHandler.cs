namespace Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;

using System.Globalization;

using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Wolverine.Attributes;

public static class ListarDesignacoesEmExercicioQueryHandler
{
    private static readonly StringComparer PorNome = StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"), ignoreCase: true);

    [NonTransactional]
    public static async Task<IReadOnlyList<DesignacaoEmExercicioDto>> Handle(ListarDesignacoesEmExercicioQuery query,
        IDesignacoesDeQuemAvaliaRepository designacoes, ICadastrosDaBancaReader cadastros, TimeProvider relogio, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(designacoes);
        ArgumentNullException.ThrowIfNull(cadastros);
        ArgumentNullException.ThrowIfNull(relogio);
        IReadOnlyList<DesignacaoNaBanca> emExercicio = await designacoes.ListarEmExercicioAsync(
            [query.AtoAutorizado.Vinculos.BancaId], relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, int> emAnalise = await cadastros.ContarEmAnaliseAsync(
            [.. emExercicio.Select(static designacao => designacao.Id)], cancellationToken).ConfigureAwait(false);
        return [.. emExercicio.OrderBy(static designacao => designacao.Pessoa.Nome, PorNome).ThenBy(static designacao => designacao.Id)
            .Select(designacao => new DesignacaoEmExercicioDto(designacao.Id, designacao.Pessoa.Nome, emAnalise.GetValueOrDefault(designacao.Id)))];
    }
}
