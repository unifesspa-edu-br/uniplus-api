namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

internal sealed record ColetaEnviada(
    IReadOnlyList<ItemDoGrafo> Itens, IReadOnlyList<GrupoDoGrafo> Grupos, IReadOnlyList<Impedimento?> Impedimentos)
{
    internal static ColetaEnviada DosAceitos(IReadOnlyList<DadoColetado> dados, IReadOnlyList<GrupoColetado> grupos) =>
        new(ItensParaGrafo(dados), GruposParaGrafo(grupos),
            [.. dados.Select(static dado => dado.Impedimento)]);

    internal static IReadOnlyList<ItemDoGrafo> ItensParaGrafo(IEnumerable<DadoColetado> dados) =>
        [.. dados.Select(static dado => dado.ParaGrafo())];

    internal static IReadOnlyList<GrupoDoGrafo> GruposParaGrafo(IEnumerable<GrupoColetado> grupos) =>
        [.. grupos.Select(static grupo => grupo.ParaGrafo())];
}
