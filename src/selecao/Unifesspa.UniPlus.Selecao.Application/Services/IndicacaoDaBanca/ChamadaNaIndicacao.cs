namespace Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>A fase em que quem pede pode indicar a banca, com as análises que alcança nela.</summary>
/// <param name="ProcessoSeletivoId">O processo seletivo.</param>
/// <param name="FaseId">A fase.</param>
/// <param name="FaseChave">A chave da fase, pela qual as chamadas dela se reconhecem.</param>
/// <param name="UnidadesDasAnalises">
/// Só as análises das unidades em que há a permissão, na versão vigente do edital: pela primeira banca de cada uma, a unidade que cuida
/// das bancas dela.
/// </param>
public sealed record FaseNaIndicacao(
    Guid ProcessoSeletivoId, Guid FaseId, string FaseChave, IReadOnlyDictionary<Guid, UnidadeDaFase> UnidadesDasAnalises)
{
    internal bool Contem(ChamadaPublicadaView chamada) => string.Equals(chamada.FaseChave, FaseChave, StringComparison.Ordinal);
}

/// <summary>Uma chamada da fase em que quem pede pode indicar a banca.</summary>
public sealed record ChamadaNaIndicacao(FaseNaIndicacao Fase, ChamadaPublicadaView Chamada)
{
    public Guid ProcessoSeletivoId => Fase.ProcessoSeletivoId;
}
