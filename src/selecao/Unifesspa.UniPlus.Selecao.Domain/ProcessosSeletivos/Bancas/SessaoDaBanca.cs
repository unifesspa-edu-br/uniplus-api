namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Forma e dados conferidos da sessão de uma banca.</summary>
public sealed record SessaoDaBanca
{
    public const int ComprimentoMaximoDaForma = 16;
    public const int ComprimentoMaximoDoLocal = 300;
    public const int ComprimentoMaximoDoEndereco = 2048;
    private const int LimiteDaCitacao = 60;

    public string Forma { get; }
    public string? Local { get; }
    public string? EnderecoInstitucional { get; }

    private SessaoDaBanca(string forma, string? local, string? enderecoInstitucional) =>
        (Forma, Local, EnderecoInstitucional) = (forma, local, enderecoInstitucional);

    /// <summary>
    /// Confere a forma e os dados que ela exige. <paramref name="banca"/> é como a mensagem cita a banca; a mensagem cita a
    /// forma e nunca o local nem o endereço, que podem trazer dado que não deve ir ao texto da recusa.
    /// </summary>
    public static Result<SessaoDaBanca> Criar(string? forma, string? local, string? enderecoInstitucional, string banca)
    {
        string? endereco = NormalizarEndereco(enderecoInstitucional);
        if (forma is null || !Valida(forma, local, enderecoInstitucional, endereco))
            return Result<SessaoDaBanca>.ValidationFailure([new("formaDaSessao", new DomainError(
                BancaErrorCodes.FormaDaSessaoIncoerente, Detalhe(forma, banca)))]);
        return Result<SessaoDaBanca>.Success(new(forma, local, endereco));
    }

    private static string Detalhe(string? forma, string banca) =>
        (forma is null ? $"A forma da sessão não foi informada na banca \"{banca}\"." : $"A forma da sessão \"{Resumida(forma)}\" informada na banca \"{banca}\" não é aceita com os dados enviados.")
        + " Para sessão presencial, informe só o local; para videoconferência, informe só o endereço institucional de acesso.";

    private static string Resumida(string valor) =>
        valor.Length <= LimiteDaCitacao ? valor : string.Concat(valor.AsSpan(0, LimiteDaCitacao - 1), "…");

    private static bool Valida(string? codigo, string? local, string? original, string? endereco) =>
        CatalogoDe<FormaDaSessao>.TentarObter(codigo, out FormaDaSessao forma) && forma switch
        {
            FormaDaSessao.Presencial => !string.IsNullOrWhiteSpace(local)
                && local.Length <= ComprimentoMaximoDoLocal && original is null,
            FormaDaSessao.Videoconferencia => local is null && endereco is { Length: <= ComprimentoMaximoDoEndereco },
            _ => false,
        };

    private static string? NormalizarEndereco(string? endereco)
    {
        string? texto = endereco?.Trim();
        if (texto is null || !Uri.TryCreate(texto, UriKind.Absolute, out Uri? uri) || uri.Scheme != Uri.UriSchemeHttps
            || string.IsNullOrWhiteSpace(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo))
            return null;
        int fim = texto.IndexOfAny(['/', '?', '#'], texto.IndexOf("://", StringComparison.Ordinal) + 3);
        return uri.GetLeftPart(UriPartial.Authority) + (fim < 0 ? "" : texto[fim..]);
    }
}
