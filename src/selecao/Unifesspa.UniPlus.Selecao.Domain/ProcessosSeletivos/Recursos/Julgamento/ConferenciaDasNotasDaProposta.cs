namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As notas que a proposta informa para o recurso contra a classificação. As recusas saem por regra e, dentro de cada uma, pela
/// posição da nota.
/// </summary>
internal static class ConferenciaDasNotasDaProposta
{
    private const int DigitosDaNota = 7;
    private const int CasasDaNota = 3;

    internal static IEnumerable<FieldError> Recusas(TipoMotivoDeDecisao tipo, IReadOnlyList<NotaInformadaNaProposta> notas,
        IReadOnlyList<EdicaoDoEnemDaNota> edicoesIndicadas)
    {
        ArgumentNullException.ThrowIfNull(notas);
        ArgumentNullException.ThrowIfNull(edicoesIndicadas);
        return tipo == TipoMotivoDeDecisao.Classificacao ? RecusasDasNotas(notas, edicoesIndicadas) : RecusasDoTipo(notas);
    }

    private static IEnumerable<FieldError> RecusasDoTipo(IReadOnlyList<NotaInformadaNaProposta> notas)
    {
        if (notas.Count > 0) { yield return new("notas", JulgamentoDeRecursoErrors.PropostaNaoAceitaNota()); }
    }

    private static IEnumerable<FieldError> RecusasDasNotas(
        IReadOnlyList<NotaInformadaNaProposta> notas, IReadOnlyList<EdicaoDoEnemDaNota> edicoes) =>
    [
        .. DeCadaNota(notas, nota => EdicaoIndicada(nota, edicoes), "edicaoCodigo", JulgamentoDeRecursoErrors.NotaDeEdicaoNaoIndicada),
        .. DeCadaNota(notas, AreaValida, "areaCodigo", JulgamentoDeRecursoErrors.NotaDeAreaInvalida),
        .. DeCadaNota(notas, ValorValido, "nota", JulgamentoDeRecursoErrors.NotaInvalida),
        .. DeCadaNota(notas, SituacaoValida, "situacao", JulgamentoDeRecursoErrors.NotaComSituacaoInvalida),
        .. DeCadaNota(notas, static nota => !ProvaAusenteComNota(nota), "nota", JulgamentoDeRecursoErrors.NotaDeProvaAusente),
        .. RecusasDaRepeticao(notas, edicoes),
    ];

    private static IEnumerable<FieldError> DeCadaNota(
        IReadOnlyList<NotaInformadaNaProposta> notas, Func<NotaInformadaNaProposta, bool> aceita, string campo, Func<DomainError> erro) =>
        notas.Select((nota, posicao) => (nota, posicao))
            .Where(informada => !aceita(informada.nota))
            .Select(informada => new FieldError($"notas[{informada.posicao}].{campo}", erro()));

    private static bool EdicaoIndicada(NotaInformadaNaProposta nota, IReadOnlyList<EdicaoDoEnemDaNota> edicoes) =>
        edicoes.Any(edicao => string.Equals(edicao.Codigo, nota.EdicaoCodigo, StringComparison.Ordinal));

    private static bool AreaValida(NotaInformadaNaProposta nota) => AreaDoEnem.Todas.Contains(nota.AreaCodigo, StringComparer.Ordinal);

    private static bool ValorValido(NotaInformadaNaProposta nota) =>
        nota.Nota is >= 0 and <= LancamentoDeNota.NotaMaxima && PrecisaoDecimal.CabePeloValor(nota.Nota.Value, DigitosDaNota, CasasDaNota);

    private static bool SituacaoValida(NotaInformadaNaProposta nota) => nota.Situacao is { } situacao && Enum.IsDefined(situacao);

    private static bool ProvaAusenteComNota(NotaInformadaNaProposta nota) =>
        ValorValido(nota) && SituacaoValida(nota) && nota.Situacao == SituacaoDaProvaNoEnem.Ausente && nota.Nota != 0;

    /// <summary>A segunda nota em diante da mesma edição e área, contadas só as de edição e área aceitas.</summary>
    private static IEnumerable<FieldError> RecusasDaRepeticao(
        IReadOnlyList<NotaInformadaNaProposta> notas, IReadOnlyList<EdicaoDoEnemDaNota> edicoes)
    {
        HashSet<(string?, string?)> informadas = [];
        for (int posicao = 0; posicao < notas.Count; posicao++)
        {
            NotaInformadaNaProposta nota = notas[posicao];
            if (EdicaoIndicada(nota, edicoes) && AreaValida(nota) && !informadas.Add((nota.EdicaoCodigo, nota.AreaCodigo)))
            {
                yield return new($"notas[{posicao}]", JulgamentoDeRecursoErrors.NotaRepetida());
            }
        }
    }
}
