namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O código com que a resposta de uma ocorrência de grupo entra na área cifrada do comprovante: o grupo, a ocorrência e o dado.
/// O código de um dado fora de grupo não tem barra, e por isso os dois não se confundem. O grupo e o dado também não a têm, de
/// modo que o identificador da ocorrência, que vem de quem preenche, pode ter. Os três se comparam caractere a caractere.
/// </summary>
public sealed record CodigoDoDadoNaOcorrencia
{
    private const char Separador = '/';

    public CodigoDoDadoNaOcorrencia(string grupo, string ocorrenciaId, string dado)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ocorrenciaId);
        Grupo = SemSeparador(grupo, nameof(grupo));
        OcorrenciaId = ocorrenciaId;
        Dado = SemSeparador(dado, nameof(dado));
    }

    public string Grupo { get; }

    public string OcorrenciaId { get; }

    public string Dado { get; }

    /// <summary>O texto que identifica o dado dentro da área cifrada.</summary>
    public string Codigo => string.Join(Separador, Grupo, OcorrenciaId, Dado);

    /// <summary>Se o código é o de um dado de ocorrência, e não o de um dado fora de grupo.</summary>
    public static bool EhDeOcorrencia(string codigo)
    {
        ArgumentNullException.ThrowIfNull(codigo);
        return codigo.Contains(Separador, StringComparison.Ordinal);
    }

    /// <summary>Lê de volta o grupo, a ocorrência e o dado de um <see cref="Codigo"/>.</summary>
    public static CodigoDoDadoNaOcorrencia Ler(string codigo)
    {
        ArgumentNullException.ThrowIfNull(codigo);
        string[] partes = codigo.Split(Separador);
        return partes.Length >= 3
            ? new(partes[0], string.Join(Separador, partes[1..^1]), partes[^1])
            : throw new ArgumentException("O código não é o de um dado de ocorrência de grupo.", nameof(codigo));
    }

    private static string SemSeparador(string parte, string nome)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(parte, nome);
        return parte.Contains(Separador, StringComparison.Ordinal)
            ? throw new ArgumentException("O código do grupo e o do dado não têm barra.", nome)
            : parte;
    }
}
