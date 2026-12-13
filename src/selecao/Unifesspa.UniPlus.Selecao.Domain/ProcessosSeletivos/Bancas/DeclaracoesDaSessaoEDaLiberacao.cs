namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Forma declarada para a sessão de uma banca.</summary>
public sealed record FormaDaSessaoDeclarada(string? Forma, string? Local, string? EnderecoInstitucional);

/// <summary>Declaração da data que libera a participação.</summary>
public sealed record LiberacaoDaDeclaracaoDeclarada(string? Data);

/// <summary>Confere as declarações independentes sem acessar o endereço institucional.</summary>
public static class DeclaracoesDaSessaoEDaLiberacao
{
    public const int ComprimentoMaximoDaForma = 16;
    public const int ComprimentoMaximoDoLocal = 300;
    public const int ComprimentoMaximoDoEndereco = 2048;

    public static IReadOnlyList<FieldError> Violacoes(FormaDaSessaoDeclarada? sessao, LiberacaoDaDeclaracaoDeclarada? liberacao, string campo)
    {
        List<FieldError> erros = [];
        if (sessao is not null && !SessaoValida(sessao))
        {
            erros.Add(new($"{campo}.formaDaSessao", new DomainError(BancaErrorCodes.FormaDaSessaoIncoerente,
                "Informe apenas o local para sessão presencial ou apenas o endereço institucional HTTPS para videoconferência.")));
        }

        if (liberacao is not null && !TentarLerData(liberacao.Data, out _))
        {
            erros.Add(new($"{campo}.declaracaoDeParticipacao.liberacao", new DomainError(BancaErrorCodes.LiberacaoDaDeclaracaoIncoerente,
                "Informe uma data ou um marco de liberação reconhecido.")));
        }

        return erros;
    }

    public static bool TentarLerData(string? texto, out DateTimeOffset data) =>
        texto is not null && (texto.EndsWith('Z') || texto.EndsWith("+00:00", StringComparison.Ordinal))
        && DateTimeOffset.TryParseExact(texto, "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK", CultureInfo.InvariantCulture, DateTimeStyles.None, out data)
        ? true : SemData(out data);

    private static bool SessaoValida(FormaDaSessaoDeclarada sessao) =>
        CatalogoDe<FormaDaSessao>.TentarObter(sessao.Forma, out FormaDaSessao forma) && forma switch
        {
            FormaDaSessao.Presencial => !string.IsNullOrWhiteSpace(sessao.Local)
                && sessao.Local.Length <= ComprimentoMaximoDoLocal && sessao.EnderecoInstitucional is null,
            FormaDaSessao.Videoconferencia => sessao.Local is null
                && NormalizarEndereco(sessao.EnderecoInstitucional) is { Length: <= ComprimentoMaximoDoEndereco },
            _ => false,
        };

    public static string? NormalizarEndereco(string? endereco)
    {
        string? texto = endereco?.Trim();
        if (!Uri.TryCreate(texto, UriKind.Absolute, out Uri? uri) || uri.Scheme != Uri.UriSchemeHttps
            || string.IsNullOrWhiteSpace(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo))
            return null;

        int fimDaAutoridade = texto!.IndexOfAny(['/', '?', '#'], texto.IndexOf("://", StringComparison.Ordinal) + 3);
        return uri.GetLeftPart(UriPartial.Authority) + (fimDaAutoridade < 0 ? "" : texto[fimDaAutoridade..]);
    }

    private static bool SemData(out DateTimeOffset data)
    {
        data = default;
        return false;
    }
}
