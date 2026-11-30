namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Errors;

using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Dados de entrada do ato de publicação (Story #759, T4 #785): número do
/// Edital, período de inscrição e a referência ao documento (PDF) confirmado
/// da T3 (#784) — cujo <c>HashSha256</c> vira o <c>ato_criador_hash</c> da
/// <see cref="Entities.VersaoConfiguracao"/> — e os anexos do edital. Não é persistido isoladamente —
/// só existe como entrada de <see cref="Entities.ProcessoSeletivo.Publicar"/>.
/// </summary>
public sealed record DadosEdital
{
    private DadosEdital(
        string? numero,
        DateTimeOffset periodoInscricaoInicio,
        DateTimeOffset periodoInscricaoFim,
        Guid documentoEditalId,
        IReadOnlyList<AnexoDoEdital> anexos)
    {
        Numero = numero;
        PeriodoInscricaoInicio = periodoInscricaoInicio;
        PeriodoInscricaoFim = periodoInscricaoFim;
        DocumentoEditalId = documentoEditalId;
        Anexos = anexos;
    }

    public string? Numero { get; }

    /// <summary>Início do período, sempre em UTC (<c>Offset</c> zero).</summary>
    public DateTimeOffset PeriodoInscricaoInicio { get; }

    /// <summary>Fim do período, sempre em UTC (<c>Offset</c> zero).</summary>
    public DateTimeOffset PeriodoInscricaoFim { get; }

    public Guid DocumentoEditalId { get; }

    /// <summary>
    /// Os anexos do edital, na ordem em que o edital os apresenta. Congelam com a configuração, como
    /// os modelos de documento, e o hash dela os cobre.
    /// </summary>
    public IReadOnlyList<AnexoDoEdital> Anexos { get; }

    /// <summary>
    /// O dia civil que responde <i>quais obrigatoriedades legais estavam em vigor</i> para este
    /// certame (ADR-0114) — o início do período de inscrição, no fuso institucional.
    /// </summary>
    /// <remarks>
    /// Derivar o dia sobre UTC faz um processo publicado às 22h de Belém — 01h UTC do dia
    /// seguinte — resolver a vigência do dia errado, e com ela outro conjunto de regras. Não
    /// quebra teste nenhum: muda qual norma se aplica.
    /// </remarks>
    /// <param name="inicioDoPeriodo">Início do período de inscrição, em qualquer deslocamento.</param>
    /// <param name="fusoInstitucional">
    /// Zona em que o instante vira dia civil. Vem de fora pelo mesmo motivo de
    /// <c>ProcessoSeletivo.ResolverDataReferenciaDados</c>: deixar o método escolher a zona
    /// sozinho permitiria calcular o dia por uma zona enquanto a versão congela outra.
    /// </param>
    public static DateOnly DiaDeReferenciaLegal(DateTimeOffset inicioDoPeriodo, TimeZoneInfo fusoInstitucional)
    {
        ArgumentNullException.ThrowIfNull(fusoInstitucional);

        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(inicioDoPeriodo, fusoInstitucional).DateTime);
    }

    /// <summary>
    /// Cria os dados do Edital validando que o período de inscrição é
    /// coerente — a existência e a confirmação efetiva do documento, inclusive
    /// a referência vazia, são responsabilidade do handler (exige consulta ao
    /// repositório, fora do alcance de um value object).
    /// </summary>
    /// <remarks>
    /// A recusa do instante zerado mora aqui, e não no validator de entrada, porque este
    /// value object é o ponto por onde passam os dois caminhos que produzem um período: a
    /// publicação, que projeta da fase do cronograma, e a decodificação do envelope, que
    /// reidrata uma versão publicada. Um período em <c>0001-01-01</c> satisfaz
    /// <c>fim &gt;= início</c> e faria round-trip perfeito, restaurando um certame cujo
    /// período de inscrição é impossível.
    /// </remarks>
    public static Result<DadosEdital> Criar(
        string? numero,
        DateTimeOffset periodoInscricaoInicio,
        DateTimeOffset periodoInscricaoFim,
        Guid documentoEditalId,
        IReadOnlyList<AnexoDoEdital>? anexos = null)
    {
        IReadOnlyList<AnexoDoEdital> anexosDoEdital = anexos ?? [];
        FieldError[] recusas = [.. Recusas(periodoInscricaoInicio, periodoInscricaoFim, documentoEditalId, anexosDoEdital)];

        return recusas.Length > 0
            ? Result<DadosEdital>.ValidationFailure(recusas)
            : Result<DadosEdital>.Success(new DadosEdital(
                numero.EmBrancoViraNulo(), periodoInscricaoInicio.ToUniversalTime(), periodoInscricaoFim.ToUniversalTime(), documentoEditalId, anexosDoEdital));
    }

    /// <summary>
    /// A recusa do período, ou nula quando ele é coerente. É pública para quem confere o pedido apontar a recusa no campo do
    /// pedido sem repetir a regra.
    /// </summary>
    public static DomainError? RecusaDoPeriodo(DateTimeOffset inicio, DateTimeOffset fim)
    {
        if (inicio == default || fim == default)
        {
            return new DomainError("DadosEdital.PeriodoInscricaoObrigatorio", "O período de inscrição exige início e fim definidos.");
        }

        return fim < inicio
            ? new DomainError("DadosEdital.PeriodoInscricaoInvalido", "O fim do período de inscrição não pode anteceder o início.")
            : null;
    }

    // As conferências são independentes e somam. A quantidade fica aqui porque a decodificação do envelope também passa por este ponto
    // e não tem outro limite; quem confere o pedido a recusa antes, e então não chega a criar os dados.
    private static IEnumerable<FieldError> Recusas(
        DateTimeOffset inicio, DateTimeOffset fim, Guid documentoEditalId, IReadOnlyList<AnexoDoEdital> anexos)
    {
        DomainError?[] recusas =
        [
            AnexoDoEdital.RecusaDaQuantidade(anexos.Count),
            AnexoDoEdital.RecusaDaRepeticao(anexos, documentoEditalId),
            RecusaDoPeriodo(inicio, fim),
        ];

        return recusas.OfType<DomainError>().Select(static recusa => new FieldError(null, recusa));
    }
}
