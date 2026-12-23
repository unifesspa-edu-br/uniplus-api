namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Um cadastro que ninguém assumiu, com a versão da configuração que a chamada dele segue.</summary>
internal sealed record CadastroLivre(Guid AvaliacaoId, Guid ConvocacaoId, ConfiguracaoPublicada Versao);

/// <summary>Lê, de uma vez, a quem estão reservados os cadastros livres de uma banca.</summary>
public sealed class ReservaDosCadastros(ICadastrosDaBancaReader reader, IDesignacoesDeQuemAvaliaRepository designacoes)
{
    private static readonly Dictionary<Guid, ReservaDoCadastro> Nenhuma = [];

    /// <returns>A reserva de cada cadastro reservado, por avaliação; o que está livre não aparece.</returns>
    internal async Task<IReadOnlyDictionary<Guid, ReservaDoCadastro>> LerAsync(Guid bancaId, IReadOnlyList<CadastroLivre> livres,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        (CadastroLivre Cadastro, HashSet<Guid> Bancas)[] comPreAnalise = [.. livres
            .Select(livre => (Cadastro: livre,
                Bancas: BancasDaPreAnalise.Da(livre.Versao, bancaId).Select(static banca => banca.Id).ToHashSet()))
            .Where(static par => par.Bancas.Count > 0)];
        return comPreAnalise.Length == 0
            ? Nenhuma
            : await DosConcluidosAsync(bancaId, comPreAnalise, instante, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyDictionary<Guid, ReservaDoCadastro>> DosConcluidosAsync(
        Guid bancaId, (CadastroLivre Cadastro, HashSet<Guid> Bancas)[] cadastros, DateTimeOffset instante,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<QuemConcluiuAPreAnalise> quem = await reader.ListarQuemConcluiuAPreAnaliseAsync(
            [.. cadastros.Select(static par => par.Cadastro.ConvocacaoId).Distinct()],
            [.. cadastros.SelectMany(static par => par.Bancas).Distinct()], cancellationToken).ConfigureAwait(false);
        return quem.Count == 0
            ? Nenhuma
            : Reservados(cadastros, quem, await designacoes.ListarEmExercicioAsync([bancaId], instante, cancellationToken)
                .ConfigureAwait(false));
    }

    private static Dictionary<Guid, ReservaDoCadastro> Reservados(
        (CadastroLivre Cadastro, HashSet<Guid> Bancas)[] cadastros, IReadOnlyList<QuemConcluiuAPreAnalise> quem,
        IReadOnlyList<DesignacaoNaBanca> emExercicio) =>
        cadastros
            .Select(par => (par.Cadastro.AvaliacaoId, Reserva: ReservaDoCadastro.De([.. quem
                .Where(q => q.ConvocacaoId == par.Cadastro.ConvocacaoId && par.Bancas.Contains(q.BancaId))
                .Select(static q => new PessoaDaBanca(q.Emissor, q.ContaId))], emExercicio)))
            .Where(static par => par.Reserva.Existe)
            .ToDictionary(static par => par.AvaliacaoId, static par => par.Reserva);
}
