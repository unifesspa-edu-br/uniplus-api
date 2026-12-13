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

    public string Forma { get; }
    public string? Local { get; }
    public string? EnderecoInstitucional { get; }

    private SessaoDaBanca(string forma, string? local, string? endereco) =>
        (Forma, Local, EnderecoInstitucional) = (forma, local, endereco);

    public static Result<SessaoDaBanca> Criar(string? forma, string? local, string? enderecoInstitucional)
    {
        string? endereco = NormalizarEndereco(enderecoInstitucional);
        if (forma is null || !Valida(forma, local, enderecoInstitucional, endereco))
            return Result<SessaoDaBanca>.ValidationFailure([new("formaDaSessao", new DomainError(
                BancaErrorCodes.FormaDaSessaoIncoerente,
                "Informe apenas o local para sessão presencial ou apenas o endereço institucional HTTPS para videoconferência."))]);
        return Result<SessaoDaBanca>.Success(new(forma, local, endereco));
    }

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
