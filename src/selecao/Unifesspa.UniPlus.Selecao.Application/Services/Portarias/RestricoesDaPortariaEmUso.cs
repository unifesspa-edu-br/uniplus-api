namespace Unifesspa.UniPlus.Selecao.Application.Services.Portarias;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;

/// <summary>
/// O que o uso da portaria fixa: número e data depois da primeira banca confirmada; a análise com designação; e a análise
/// com pessoas quando não fica na portaria outra da mesma unidade para recebê-las.
/// </summary>
internal static class RestricoesDaPortariaEmUso
{
    internal static RestricoesDaAlteracao Apurar(
        PortariaDeDesignacao portaria, IEnumerable<UsoDaPortaria> usos, AnalisesComAcesso acesso, IReadOnlyList<Guid> novas)
    {
        UsoDaPortaria[] lidos = [.. usos];
        HashSet<Guid> emUso = [.. acesso.Todas.Where(a => lidos.Any(u => a.TemABanca(u.BancaDeclaradaId))).Select(a => a.AnaliseId)];
        Dictionary<Guid, Guid> substitutas = Substituir(portaria, acesso, novas, emUso);
        return new(lidos.Any(u => u.Registrada), emUso, substitutas);
    }

    // Análise que sai com pessoas passa-as a outra da mesma unidade; sem outra, ela não pode sair.
    private static Dictionary<Guid, Guid> Substituir(
        PortariaDeDesignacao portaria, AnalisesComAcesso acesso, IReadOnlyList<Guid> novas, HashSet<Guid> emUso)
    {
        Dictionary<Guid, Guid> substitutas = [];
        foreach (Guid saindo in portaria.Pessoas.Where(p => !p.Retirada && !novas.Contains(p.AnaliseId)).Select(p => p.AnaliseId).Distinct())
        {
            if (DaMesmaUnidade(acesso, saindo, novas) is { } substituta)
            {
                substitutas[saindo] = substituta;
            }
            else
            {
                emUso.Add(saindo);
            }
        }

        return substitutas;
    }

    private static Guid? DaMesmaUnidade(AnalisesComAcesso acesso, Guid analiseId, IReadOnlyList<Guid> novas) =>
        acesso.Todas.FirstOrDefault(a => a.AnaliseId == analiseId) is { } saindo
            ? acesso.Informadas(novas).FirstOrDefault(saindo.EhDaMesmaUnidadeQue)?.AnaliseId
            : null;
}
