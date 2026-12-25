namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// Um formato aceito dentro da <see cref="FormatosPermitidos.Lista"/> — sem
/// identidade própria (não deriva de <c>EntityBase</c>): é dado congelado junto do pai, a
/// mesma razão pela qual o VO não recebe entidade filha própria na persistência (jsonb, não
/// tabela 1:N).
/// </summary>
public sealed record FormatoPermitidoEntry
{
    private FormatoPermitidoEntry(FormatoPermitido formato, int? tamanhoMaximoBytesMax)
    {
        Formato = formato;
        TamanhoMaximoBytesMax = tamanhoMaximoBytesMax;
    }

    public FormatoPermitido Formato { get; }

    /// <summary>Teto POR FORMATO — independente e sem relação com o teto GLOBAL da exigência (<c>DocumentoExigido.TamanhoMaximoBytes</c>).</summary>
    public int? TamanhoMaximoBytesMax { get; }

    public static Result<FormatoPermitidoEntry> Criar(FormatoPermitido formato, int? tamanhoMaximoBytesMax)
    {
        Result<FormatoPermitidoEntry> reidratado = Reidratar(formato, tamanhoMaximoBytesMax);
        return reidratado.IsFailure ? reidratado : RecusaDoTeto(tamanhoMaximoBytesMax) is { } recusa
            ? Result<FormatoPermitidoEntry>.Failure(recusa) : reidratado;
    }

    public static Result<FormatoPermitidoEntry> Reidratar(FormatoPermitido formato, int? tamanhoMaximoBytesMax)
    {
        if (!Enum.IsDefined(formato))
        {
            return Result<FormatoPermitidoEntry>.Failure(new DomainError(FormatosDoDocumentoErrorCodes.FormatoInvalido, "Formato não reconhecido."));
        }

        return RecusaDaFormaDoTamanho(tamanhoMaximoBytesMax) is { } recusa
            ? Result<FormatoPermitidoEntry>.Failure(recusa)
            : Result<FormatoPermitidoEntry>.Success(new FormatoPermitidoEntry(formato, tamanhoMaximoBytesMax));
    }

    internal static FormatoPermitidoEntry Montar(FormatoPermitido formato, int? tamanho) => new(formato, tamanho);

    internal static DomainError? RecusaDoTamanho(int? tamanho) => RecusaDaFormaDoTamanho(tamanho) ?? RecusaDoTeto(tamanho);

    internal static DomainError? RecusaDaFormaDoTamanho(int? tamanho) => tamanho is <= 0
        ? new DomainError(FormatosDoDocumentoErrorCodes.TamanhoMaximoBytesMaxInvalido,
            "O tamanho máximo em bytes por formato, quando presente, deve ser maior que zero.") : null;

    private static DomainError? RecusaDoTeto(int? tamanho) =>
        tamanho is { } valor && LimiteDoTamanhoDoArquivo.Recusa(valor) is { } mensagem
            ? new DomainError(FormatosDoDocumentoErrorCodes.TamanhoMaximoBytesMaxInvalido, mensagem) : null;

}

/// <summary>
/// Formatos aceitos para a apresentação de um <see cref="Entities.DocumentoExigido"/>: uma LISTA de
/// <see cref="FormatoPermitidoEntry"/> (cada um com teto por-formato opcional) OU o token
/// <see cref="Qualquer"/>, mutuamente exclusivos. Campo OBRIGATÓRIO em
/// <see cref="Entities.DocumentoExigido"/> — "sem restrição" é o token explícito
/// <c>QUALQUER</c>, nunca <see langword="null"/>, para não haver ambiguidade.
/// </summary>
/// <remarks>
/// Não há variante "ausente": <see cref="Criar"/> sempre devolve um VO completo (nunca nulo) — a
/// exigência declara sempre um dos dois braços.
/// </remarks>
public sealed record FormatosPermitidos
{
    private FormatosPermitidos(bool qualquer, IReadOnlyList<FormatoPermitidoEntry>? lista)
    {
        Qualquer = qualquer;
        Lista = lista;
    }

    /// <summary><see langword="true"/> ⟺ o token <c>QUALQUER</c> — nesse caso <see cref="Lista"/> é sempre <see langword="null"/>.</summary>
    public bool Qualquer { get; }

    /// <summary>Não-nulo ⟺ <see cref="Qualquer"/> é <see langword="false"/>; nunca vazio quando presente.</summary>
    public IReadOnlyList<FormatoPermitidoEntry>? Lista { get; }

    /// <summary>Os formatos a que o arquivo se restringe; a lista vazia quer dizer que não há restrição.</summary>
    public IReadOnlyList<FormatoPermitido> Restricao() => [.. (Lista ?? []).Select(static entrada => entrada.Formato)];

    public bool Aceita(FormatoPermitido formato) => Qualquer || Restricao().Contains(formato);

    /// <summary>
    /// <paramref name="qualquer"/> e <paramref name="entradas"/> são mutuamente exclusivos —
    /// nenhuma combinação produz um VO "ausente": o campo é obrigatório, e <see cref="Result{T}"/> aqui
    /// só carrega falha ou sucesso completo.
    /// </summary>
    public static Result<FormatosPermitidos> Criar(
        bool qualquer, IReadOnlyList<(string Formato, int? TamanhoMaximoBytesMax)>? entradas)
        => Construir(qualquer, entradas, RecusasDosItens);

    public static Result<FormatosPermitidos> Reidratar(
        bool qualquer, IReadOnlyList<(string Formato, int? TamanhoMaximoBytesMax)>? entradas)
        => Construir(qualquer, entradas, RecusasDosItensGravados);

    private static Result<FormatosPermitidos> Construir(bool qualquer,
        IReadOnlyList<(string Formato, int? TamanhoMaximoBytesMax)>? entradas,
        Func<IReadOnlyList<(string? Formato, int? TamanhoMaximoBytesMax)>, IReadOnlyList<FieldError>> conferir)
    {
        if (qualquer && entradas is not { Count: > 0 })
        {
            return Result<FormatosPermitidos>.Success(new FormatosPermitidos(true, null));
        }

        if (entradas is null || entradas.Count == 0)
        {
            return Result<FormatosPermitidos>.Failure(new DomainError(
                "FormatosPermitidos.Obrigatorio",
                "FormatosPermitidos é obrigatório: declare QUALQUER ou uma lista com ao menos um formato."));
        }

        List<FieldError> recusas = RecusasDaLista(qualquer, entradas, conferir);
        return recusas.Count > 0 ? Result<FormatosPermitidos>.ValidationFailure(recusas) : CriarLista(entradas);
    }

    private static List<FieldError> RecusasDaLista(bool qualquer, IReadOnlyList<(string Formato, int? TamanhoMaximoBytesMax)> entradas,
        Func<IReadOnlyList<(string? Formato, int? TamanhoMaximoBytesMax)>, IReadOnlyList<FieldError>> conferir)
    {
        List<FieldError> recusas = [];
        if (qualquer)
        {
            recusas.Add(new FieldError(null, new DomainError("FormatosPermitidos.QualquerComFormatosEspecificos",
                "QUALQUER não pode conviver com uma lista de formatos específicos — são mutuamente exclusivos.")));
        }

        recusas.AddRange(conferir([.. entradas.Select(static entrada => ((string?)(entrada.Formato ?? string.Empty), entrada.TamanhoMaximoBytesMax))]));
        return recusas;
    }

    public static IReadOnlyList<FieldError> RecusasDosItens(IReadOnlyList<(string? Formato, int? TamanhoMaximoBytesMax)> entradas)
    {
        return ConferirItens(entradas, FormatoPermitidoEntry.RecusaDoTamanho);
    }

    private static IReadOnlyList<FieldError> RecusasDosItensGravados(IReadOnlyList<(string? Formato, int? TamanhoMaximoBytesMax)> entradas) =>
        ConferirItens(entradas, FormatoPermitidoEntry.RecusaDaFormaDoTamanho);

    private static IReadOnlyList<FieldError> ConferirItens(IReadOnlyList<(string? Formato, int? TamanhoMaximoBytesMax)> entradas,
        Func<int?, DomainError?> conferirTamanho)
    {
        ArgumentNullException.ThrowIfNull(entradas);
        HashSet<FormatoPermitido> vistos = [];
        return [.. entradas.SelectMany((entrada, i) => RecusasDoItem(entrada, i, vistos, conferirTamanho))];
    }

    private static IEnumerable<FieldError> RecusasDoItem((string? Formato, int? TamanhoMaximoBytesMax) entrada, int indice,
        HashSet<FormatoPermitido> vistos, Func<int?, DomainError?> conferirTamanho)
    {
        if (entrada.Formato is not null && RecusaDoFormato(entrada.Formato, vistos) is { } formato)
        {
            yield return new FieldError($"[{indice}]", formato);
        }

        if (conferirTamanho(entrada.TamanhoMaximoBytesMax) is { } tamanho)
        {
            yield return new FieldError($"[{indice}]", tamanho);
        }
    }

    private static DomainError? RecusaDoFormato(string codigo, HashSet<FormatoPermitido> vistos)
    {
        if (!CatalogoDe<FormatoPermitido>.TentarObter(codigo, out FormatoPermitido formato))
        {
            return new DomainError(FormatosDoDocumentoErrorCodes.FormatoInvalido, "Formato não reconhecido.");
        }

        return vistos.Add(formato) ? null : new DomainError("FormatosPermitidos.FormatoDuplicado", "O formato aparece mais de uma vez na lista.");
    }

    internal static Result<FormatosPermitidos> CriarLista(IReadOnlyList<(string Formato, int? TamanhoMaximoBytesMax)> entradas)
    {
        List<FormatoPermitidoEntry> lista = [];
        foreach ((string codigo, int? tamanho) in entradas)
        {
            CatalogoDe<FormatoPermitido>.TentarObter(codigo, out FormatoPermitido formato);
            lista.Add(FormatoPermitidoEntry.Montar(formato, tamanho));
        }

        return Result<FormatosPermitidos>.Success(new FormatosPermitidos(false, lista));
    }
}
