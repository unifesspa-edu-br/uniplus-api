namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Domain.Entities;
using Domain.ProcessosSeletivos.Assinantes;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Governance.Contracts;

/// <summary>Lê as pessoas e a estrutura institucional necessárias à conferência das listas alteradas.</summary>
public sealed class LeituraDosAssinantesDaConfiguracao(IAssinanteReader assinantes, IUnidadeReader unidades)
{
    internal async Task<CadastroDosAssinantes> LerAsync(
        IReadOnlyCollection<FaseCronograma>? fasesDaVersaoPublicada, IReadOnlyCollection<FaseCronograma> fasesAtuais, CancellationToken cancellationToken)
    {
        IReadOnlyList<FaseCronograma> fases = FasesComAssinantesAConferir.Selecionar(fasesDaVersaoPublicada, fasesAtuais);
        if (fases.Count == 0) return CadastroDosAssinantes.NaoLido;
        IReadOnlyDictionary<string, PessoaDoCadastroDeAssinantes> pessoas = await LerPessoasAsync(fases.SelectMany(static fase => fase.Assinantes!.Codigos), cancellationToken).ConfigureAwait(false);
        EstruturaDasUnidadesAtivas estrutura = await LerEstruturaAsync(fases.Select(static fase => fase.UnidadeResponsavel?.OrigemId).OfType<Guid>(), cancellationToken).ConfigureAwait(false);
        return CadastroDosAssinantes.Lido(pessoas, estrutura, fases.Select(static fase => fase.Id).ToHashSet());
    }

    internal async Task<IReadOnlyDictionary<string, PessoaDoCadastroDeAssinantes>> LerPessoasAsync(IEnumerable<string> codigos, CancellationToken cancellationToken)
    {
        string[] consultaveis = [.. codigos.Where(static codigo => !codigo.Contains('\0', StringComparison.Ordinal)).Distinct(StringComparer.Ordinal)];
        IReadOnlyList<AssinanteView> lidos = await assinantes.ListarPorCodigosAsync(consultaveis, cancellationToken).ConfigureAwait(false);
        return lidos.ToDictionary(static pessoa => pessoa.Codigo,
            static pessoa => new PessoaDoCadastroDeAssinantes(pessoa.Codigo, pessoa.Nome, pessoa.UnidadeId, pessoa.Ativo, pessoa.AceiteVigente), StringComparer.Ordinal);
    }

    internal async Task<EstruturaDasUnidadesAtivas> LerEstruturaAsync(IEnumerable<Guid> unidadesDaFase, CancellationToken cancellationToken)
    {
        HashSet<Guid> visitadas = [];
        List<UnidadeAtiva> encontradas = [];
        foreach (Guid unidade in unidadesDaFase)
            await SubirAsync(unidade, visitadas, encontradas, cancellationToken).ConfigureAwait(false);
        return new EstruturaDasUnidadesAtivas(encontradas);
    }

    private async Task SubirAsync(Guid unidade, HashSet<Guid> visitadas, List<UnidadeAtiva> encontradas, CancellationToken cancellationToken)
    {
        Guid? atual = unidade;
        while (atual is { } id && visitadas.Add(id))
        {
            UnidadeView? encontrada = await unidades.ObterPorIdSemCacheAsync(id, cancellationToken).ConfigureAwait(false);
            if (encontrada is null) break;
            encontradas.Add(new UnidadeAtiva(encontrada.Id, encontrada.UnidadeSuperiorId));
            atual = encontrada.UnidadeSuperiorId;
        }
    }
}
