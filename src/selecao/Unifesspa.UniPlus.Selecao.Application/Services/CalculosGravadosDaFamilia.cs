namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Domain.Entities;
using Domain.ValueObjects;

using Unifesspa.UniPlus.Regras.Formularios;

internal static class CalculosGravadosDaFamilia
{
    internal static Dictionary<string, IReadOnlyList<OcorrenciaRespondida>> Incorporar(
        Dictionary<string, IReadOnlyList<OcorrenciaRespondida>> respondidos, PreenchimentoDoCandidato gravado)
    {
        foreach ((string grupo, IReadOnlyList<OcorrenciaDeGrupoInscricao> pessoas) in gravado.Grupos)
        {
            if (!respondidos.TryGetValue(grupo, out IReadOnlyList<OcorrenciaRespondida>? ocorrencias)) continue;
            Dictionary<string, OcorrenciaDeGrupoInscricao> anteriores = pessoas.ToDictionary(static p => p.Id, StringComparer.Ordinal);
            respondidos[grupo] = [.. ocorrencias.Select(o => anteriores.TryGetValue(o.Id, out OcorrenciaDeGrupoInscricao? anterior)
                ? ComCalculosGravados(o, anterior, gravado) : o)];
        }
        return respondidos;
    }

    private static OcorrenciaRespondida ComCalculosGravados(OcorrenciaRespondida respondida, OcorrenciaDeGrupoInscricao anterior,
        PreenchimentoDoCandidato gravado) => respondida with
        {
            Calculadas = anterior.Calculadas,
            NascimentoNaRespostaGravada = DiaDoCalendario.Ler(CandidatoComoMembro.EhDoCandidato(anterior.Respostas)
            ? gravado.Respostas.GetValueOrDefault("DATA_NASCIMENTO") : anterior.Respostas.GetValueOrDefault(IdadeDoMembro.Nascimento)),
        };
}
