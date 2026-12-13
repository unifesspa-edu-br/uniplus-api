namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Forma declarada para a sessão de uma banca.</summary>
public sealed record FormaDaSessaoDeclarada(string? Forma, string? Local, string? EnderecoInstitucional);

/// <summary>Declaração da data que libera a participação.</summary>
public sealed record LiberacaoDaDeclaracaoDeclarada(string? Data);

/// <summary>Confere as declarações independentes sem acessar o endereço institucional.</summary>
public static class DeclaracoesDaSessaoEDaLiberacao
{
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

    private static bool SessaoValida(FormaDaSessaoDeclarada sessao) => sessao.Forma switch
    {
        "PRESENCIAL" => !string.IsNullOrWhiteSpace(sessao.Local) && sessao.EnderecoInstitucional is null,
        "VIDEOCONFERENCIA" => sessao.Local is null && EnderecoValido(sessao.EnderecoInstitucional),
        _ => false,
    };

    private static bool EnderecoValido(string? endereco) =>
        Uri.TryCreate(endereco, UriKind.Absolute, out Uri? uri)
        && uri.Scheme == Uri.UriSchemeHttps && !string.IsNullOrWhiteSpace(uri.Host) && string.IsNullOrEmpty(uri.UserInfo);

    private static bool SemData(out DateTimeOffset data)
    {
        data = default;
        return false;
    }
}
