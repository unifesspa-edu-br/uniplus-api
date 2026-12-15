namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// O mínimo de bancas do mesmo tipo vale por competência: modalidades e, na fase, categorias de documento. A exigência vem
/// da cópia do tipo de cada banca; outra banca da mesma competência conta mesmo sem a exigência.
/// </summary>
internal static class MinimoDeBancasPorTipo
{
    /// <summary>Onde falta banca: no lugar inteiro ou num grupo de candidatos atendidos da fase.</summary>
    internal enum EscopoDaFalta
    {
        Lugar,
        Grupo,
    }

    /// <summary>A banca que ficou sozinha e o escopo em que falta outra do mesmo tipo.</summary>
    internal sealed record Falta(BancaDeclarada Banca, EscopoDaFalta Escopo);

    /// <summary>
    /// As faltas das bancas do lugar, na ordem em que aparecem. Na etapa, os grupos são formados apenas por tipo.
    /// </summary>
    internal static IReadOnlyList<Falta> Faltas(IReadOnlyList<BancaDeclarada> bancas, IReadOnlyList<GrupoDeCandidatosAtendidos> gruposDaFase, ConferenciasDasBancasPorChave? conferencias)
    {
        ArgumentNullException.ThrowIfNull(bancas);
        ArgumentNullException.ThrowIfNull(gruposDaFase);

        return [.. bancas
            .GroupBy(static banca => banca.Tipo.Codigo)
            .SelectMany(doTipo => FaltasDoTipo([.. doTipo], bancas, gruposDaFase, conferencias))
            .OrderBy(static falta => falta.Banca.Posicao)];
    }

    internal static DomainError Recusa(Falta falta, string onde, bool fase)
    {
        ArgumentNullException.ThrowIfNull(falta);

        string citacao = falta.Banca.Citacao;

        return new(
            BancaErrorCodes.TipoExigeMaisDeUmaBanca,
            falta.Escopo == EscopoDaFalta.Lugar
                ? $"A {onde} prevê só a banca '{citacao}' desse tipo, e este tipo de banca exige duas ou mais bancas. Acrescente outra banca do mesmo tipo que atenda as mesmas modalidades{(fase ? " e as mesmas categorias de documento" : "")}."
                : $"Na {onde}, a banca '{citacao}' é a única do tipo que atende essa competência, e este tipo de banca exige duas ou mais bancas. Acrescente outra banca do mesmo tipo que atenda as mesmas modalidades{(fase ? " e as mesmas categorias de documento" : "")}.");
    }

    private static IEnumerable<Falta> FaltasDoTipo(
        IReadOnlyList<BancaDeclarada> doTipo, IReadOnlyList<BancaDeclarada> bancas,
        IReadOnlyList<GrupoDeCandidatosAtendidos> gruposDaFase, ConferenciasDasBancasPorChave? conferencias)
    {
        if (UnicaQueExige(doTipo) is { } soUma && TemCompetencia(soUma, conferencias))
        {
            return [new Falta(soUma, EscopoDaFalta.Lugar)];
        }

        IEnumerable<IReadOnlyList<BancaDeclarada>> grupos = gruposDaFase.Where(grupo => grupo.Tipo == doTipo[0].Tipo.Codigo)
                .Select(grupo => (IReadOnlyList<BancaDeclarada>)[.. grupo.Posicoes.Select(posicao => bancas[posicao])]);
        return grupos.SelectMany(grupo => FaltasDoGrupo(grupo, conferencias));
    }

    private static IEnumerable<Falta> FaltasDoGrupo(IReadOnlyList<BancaDeclarada> grupo, ConferenciasDasBancasPorChave? conferencias) =>
        grupo.Where(banca => banca.Tipo.ExigeDuasOuMaisBancas && TemCompetencia(banca, conferencias)
            && grupo.Count(outra => Filtro(banca, conferencias).MesmaCompetencia(Filtro(outra, conferencias))) == 1)
            .Select(static banca => new Falta(banca, EscopoDaFalta.Grupo));

    private static bool TemCompetencia(BancaDeclarada banca, ConferenciasDasBancasPorChave? conferencias)
    {
        FiltroDeModalidades filtro = Filtro(banca, conferencias);
        return !filtro.Declarado || filtro.Codigos.Count > 0;
    }

    private static FiltroDeModalidades Filtro(BancaDeclarada banca, ConferenciasDasBancasPorChave? conferencias) =>
        conferencias?.Da(banca.Chave).Filtro ?? FiltroDeModalidades.Ausente;

    private static BancaDeclarada? UnicaQueExige(IReadOnlyList<BancaDeclarada> conjunto) =>
        conjunto is [{ Tipo.ExigeDuasOuMaisBancas: true } unica] ? unica : null;
}
