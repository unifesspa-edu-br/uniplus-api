namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

internal sealed record OrdensDasFasesDaRetificacao(IReadOnlyDictionary<string, int> Novas, IReadOnlyDictionary<Guid, int> Mantidas, IReadOnlyList<FaseNoDocumento> Documento)
{
    internal static OrdensDasFasesDaRetificacao? Calcular(IReadOnlyList<FaseNoDocumento> declaradas, IReadOnlyList<FaseCronograma> fases)
    {
        FaseNoDocumento[] documento = [.. declaradas.OrderBy(static f => f.PosicaoNoDocumento)];
        Dictionary<string, FaseCronograma> existentes = fases.ToDictionary(static f => f.Chave.Valor, StringComparer.Ordinal);
        FaseCronograma?[] correspondentes = [.. documento.Select(f => existentes.GetValueOrDefault(f.Chave))];
        int?[] atuais = [.. correspondentes.Select(static f => (int?)f?.Ordem)];
        IReadOnlyList<int>? finais = OrdemDasFasesNaRetificacao.Calcular(atuais);
        return finais is null ? null : Reunir(documento, correspondentes, finais);
    }

    private static OrdensDasFasesDaRetificacao Reunir(FaseNoDocumento[] documento, FaseCronograma?[] fases, IReadOnlyList<int> finais)
    {
        Dictionary<string, int> novas = new(StringComparer.Ordinal);
        Dictionary<Guid, int> mantidas = new();
        for (int i = 0; i < documento.Length; i++)
        {
            if (fases[i] is not { } fase) novas.TryAdd(documento[i].Chave, finais[i]);
            else if (fase.Ordem != finais[i]) mantidas.TryAdd(fase.Id, finais[i]);
        }
        return new(novas, mantidas, documento);
    }

    internal (IReadOnlyList<FaseCronograma> Fases, IReadOnlyList<int> Posicoes) Alinhar(
        IReadOnlyList<FaseCronograma> existentes, IReadOnlyList<(FaseCronograma Fase, int Posicao)> adotadas)
    {
        Dictionary<string, FaseCronograma> porChave = existentes.Concat(adotadas.Select(static item => item.Fase))
            .ToDictionary(static fase => fase.Chave.Valor, StringComparer.Ordinal);
        var presentes = Documento.Where(fase => porChave.ContainsKey(fase.Chave))
            .Select(fase => (Fase: porChave[fase.Chave], Posicao: fase.PosicaoNoDocumento)).ToList();
        HashSet<Guid> ids = presentes.Select(static item => item.Fase.Id).ToHashSet();
        presentes.AddRange(existentes.Where(fase => !ids.Contains(fase.Id))
            .Select((fase, indice) => (fase, Documento.Count + indice)));
        return ([.. presentes.Select(static item => item.Fase)], [.. presentes.Select(static item => item.Posicao)]);
    }
}
