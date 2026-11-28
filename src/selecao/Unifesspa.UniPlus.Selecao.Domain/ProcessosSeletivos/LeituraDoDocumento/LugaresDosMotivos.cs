namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;

/// <summary>O lugar que o motivo cita, ou a causa de a chave dele não ser de nenhuma fase nem etapa do documento; os dois nulos são o lugar que a leitura recusou.</summary>
internal sealed record LugarLido(LugarDaDecisao? Lugar, FieldError? Causa);

/// <summary>
/// Liga a chave de fase ou de etapa que o motivo cita à fase ou à etapa que a leitura adotou. A chave da parte que a leitura recusou
/// não ganha causa nova, e a que nenhuma parte do documento declara é recusada no campo da chave do motivo.
/// </summary>
internal sealed record LugaresDosMotivos(
    IReadOnlyDictionary<string, FaseCronograma> FasesPelaChave,
    IReadOnlyDictionary<string, EtapaProcesso> EtapasPelaChave,
    IReadOnlySet<string> FasesRecusadas,
    IReadOnlySet<string> EtapasRecusadas)
{
    internal static LugaresDosMotivos De(FasesLidas fases, EtapasLidas etapas) => new(
        ChavesDasPartesLidas.PelaChave(fases.Fases.Select(static fase => (fase.Chave.Valor, fase))),
        ChavesDasPartesLidas.PelaChave(etapas.Etapas.Select(static etapa => (etapa.Chave.Valor, etapa))),
        fases.ChavesRecusadas,
        etapas.ChavesRecusadas);

    internal LugarLido Resolver(MotivoNoDocumento motivo) => (motivo.FaseChave, motivo.EtapaChave) switch
    {
        ({ } chave, _) => FasesPelaChave.TryGetValue(chave, out FaseCronograma? fase)
            ? new(LugarDaDecisao.DaFase(fase.FaseCanonicaOrigemId), null)
            : NaoAchado(motivo, "faseChave", chave, FasesRecusadas),
        (null, { } chave) => EtapasPelaChave.TryGetValue(chave, out EtapaProcesso? etapa)
            ? new(LugarDaDecisao.DaEtapa(etapa.Id), null)
            : NaoAchado(motivo, "etapaChave", chave, EtapasRecusadas),
        _ => new(null, null),
    };

    private static LugarLido NaoAchado(MotivoNoDocumento motivo, string campo, string chave, IReadOnlySet<string> recusadas) =>
        recusadas.Contains(chave)
            ? new(null, null)
            : new(null, new FieldError(LeituraDosMotivosDoDocumento.Campo(motivo, campo), EscolhaDosMotivos.LugarNaoEncontrado()));
}
