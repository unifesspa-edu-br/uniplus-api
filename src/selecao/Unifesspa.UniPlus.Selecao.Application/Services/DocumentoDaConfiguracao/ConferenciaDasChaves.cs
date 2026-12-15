namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using Kernel.Results;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

/// <summary>
/// Aponta as chaves que se repetem dentro de um mesmo <see cref="ConjuntoDaChaveUnica"/>. A primeira parte com a chave, na
/// ordem do documento enviado, é a dona dela; cada parte seguinte com a mesma chave é apontada no ponteiro da própria chave.
/// Na distribuição de vagas, a chave é o código da oferta de curso. A chave ausente não é conferida aqui: é o esquema que a exige.
/// </summary>
internal static class ConferenciaDasChaves
{
    private const string NomeDaPropriedade = "chave";

    public static IReadOnlyList<FieldError> Repetidas(IReadOnlyList<NoDoDocumento> nos) =>
        [.. ChavesLocaisRepetidas(nos), .. OfertasRepetidas(nos), .. BancasQuePublicamRepetidas(nos)];

    private static IEnumerable<FieldError> ChavesLocaisRepetidas(IReadOnlyList<NoDoDocumento> nos) =>
    [
        .. nos.Where(static no => no.Forma.Parte is not null && no.Valor is JsonObject)
            .Select(static parte => (Conjunto: ConjuntoDaChaveUnica.De(parte), Chave: ChaveEscrita(parte), parte.Ponteiro))
            .Where(static parte => parte.Chave is not null)
            .GroupBy(static parte => (parte.Conjunto, parte.Chave))
            .Where(static grupo => grupo.Count() > 1)
            .SelectMany(static grupo => grupo.Skip(1))
            .Select(static parte => CausasDaForma.ChaveRepetida(PonteiroJson.Acrescentar(parte.Ponteiro, NomeDaPropriedade))),
    ];

    private static IEnumerable<FieldError> OfertasRepetidas(IReadOnlyList<NoDoDocumento> nos) =>
        nos.Where(static no => PonteiroNoDocumento.SegmentosDoPonteiro(no.Ponteiro) is ["distribuicaoVagas", _, "ofertaCursoCodigo"])
            .Select(static no => (no.Ponteiro, Codigo: no.Valor is JsonValue valor && valor.TryGetValue(out string? codigo) ? codigo : null))
            .Where(static oferta => oferta.Codigo is not null)
            .GroupBy(static oferta => oferta.Codigo, StringComparer.Ordinal)
            .SelectMany(static grupo => grupo.Skip(1))
            .Select(static oferta => CausasDaForma.OfertaCursoRepetida(oferta.Ponteiro));

    // A lista das bancas que publicam não repete banca: a primeira ocorrência na lista é a dona, e cada seguinte é apontada.
    private static IEnumerable<FieldError> BancasQuePublicamRepetidas(IReadOnlyList<NoDoDocumento> nos) =>
        nos.Where(static no => EhChaveDaListaDasBancasQuePublicam(PonteiroNoDocumento.SegmentosDoPonteiro(no.Ponteiro)))
            .Select(static no => (no.Ponteiro, Lista: string.Join('/', PonteiroNoDocumento.SegmentosDoPonteiro(no.Ponteiro).SkipLast(1)), Chave: no.Valor is JsonValue valor && valor.TryGetValue(out string? chave) ? chave : null))
            .Where(static item => item.Chave is not null)
            .GroupBy(static item => (item.Lista, item.Chave))
            .SelectMany(static grupo => grupo.Skip(1))
            .Select(static item => CausasDaForma.ChaveRepetida(item.Ponteiro));

    private static bool EhChaveDaListaDasBancasQuePublicam(IReadOnlyList<string> segmentos) => segmentos is
        ["cronograma", "fases", _, "publicacoesPrevistas", _, "bancasQuePublicamChaves", _]
        or ["etapas", _, "publicacoesPrevistas", _, "bancasQuePublicamChaves", _];

    private static string? ChaveEscrita(NoDoDocumento parte) =>
        ((JsonObject)parte.Valor)[NomeDaPropriedade] is JsonValue valor && valor.TryGetValue(out string? chave) ? chave : null;
}
