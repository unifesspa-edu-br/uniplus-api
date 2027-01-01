namespace Unifesspa.UniPlus.Kernel.Results;

public sealed record DomainError(string Code, string Message);

/// <summary>
/// O identificador estável de um item de lista que o campo de um <see cref="FieldError"/> atravessa: o nome da lista e o
/// identificador do item, que é o código do tipo de fase, o código do formulário ou um identificador opaco, nunca dado pessoal.
/// </summary>
public sealed record IdentificadorDoItem(string Lista, string Identificador);

/// <summary>Posição, começando em 1, de uma causa no arquivo enviado.</summary>
public sealed record PosicaoNoArquivo(int Linha, int? Coluna);

/// <summary>
/// Um <see cref="DomainError"/> associado ao campo de origem — usado quando um
/// <see cref="Result"/> agrega mais de uma violação (ex.: várias regras de
/// <c>Entidade.ValidarCampos</c> falhando no mesmo lote). <see cref="Field"/> é
/// <see langword="null"/> para erros que não são de campo específico (ex.:
/// "referenciado por registro vivo").
/// <para>
/// <see cref="Origem"/> identifica de dentro o que causou a recusa (a regra e o dado citado, por
/// exemplo) quando o campo e o código não bastam para distinguir duas recusas; não vai para o wire.
/// </para>
/// <para>
/// <see cref="Identificadores"/> diz, para cada lista que o campo percorre, qual item é o da causa, pelo identificador
/// estável dele, de modo que o cliente o ache mesmo depois de outra gravação mudar as posições; vai para o wire.
/// </para>
/// <para>
/// <see cref="TempoRestante"/> leva o que falta para o limite de consultas vencer; não vai para o wire — o controller
/// o lê para escrever o cabeçalho <c>Retry-After</c>.
/// </para>
/// </summary>
public sealed record FieldError(
    string? Field, DomainError Error, string? Origem = null, IReadOnlyList<IdentificadorDoItem>? Identificadores = null, PosicaoNoArquivo? Posicao = null,
    TimeSpan? TempoRestante = null)
{
    /// <summary>A causa no caminho do item: sem campo, aponta o próprio item; caminho vazio aponta a raiz.</summary>
    public FieldError NoCaminhoDoItem(string caminhoDoItem) =>
        (this with { Field = Field ?? string.Empty }).NoCaminhoDe(caminhoDoItem);

    /// <summary>
    /// A causa dentro de um contêiner. A causa sem campo (<see langword="null"/>) continua sem campo; a raiz
    /// relativa (<c>""</c>) passa a ser o caminho do contêiner; um campo interno vira filho dele, com índices
    /// entre colchetes unidos sem ponto. O caminho vazio representa a raiz do documento e deixa a causa como está.
    /// </summary>
    public FieldError NoCaminhoDe(string caminho)
    {
        ArgumentNullException.ThrowIfNull(caminho);

        return (caminho, Field) switch
        {
            ("", _) or (_, null) => this,
            (_, { Length: 0 }) => this with { Field = caminho },
            (_, ['[', ..]) => this with { Field = $"{caminho}{Field}" },
            _ => this with { Field = $"{caminho}.{Field}" },
        };
    }
}
