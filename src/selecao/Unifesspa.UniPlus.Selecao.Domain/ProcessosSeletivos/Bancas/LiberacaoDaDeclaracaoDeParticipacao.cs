namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Instante conferido de liberação da declaração de participação.</summary>
public sealed record LiberacaoDaDeclaracaoDeParticipacao
{
    private const int LimiteDaCitacao = 60;

    public DateTimeOffset Data { get; }

    private LiberacaoDaDeclaracaoDeParticipacao(DateTimeOffset data) => Data = data;

    /// <summary><paramref name="banca"/> é como a mensagem cita a banca. O marco ainda não é reconhecido: qualquer marco é recusado.</summary>
    public static Result<LiberacaoDaDeclaracaoDeParticipacao> Criar(DateTimeOffset? data, string banca, string? marco = null)
    {
        if (data is null || data.Value.Offset != TimeSpan.Zero || marco is not null)
            return Result<LiberacaoDaDeclaracaoDeParticipacao>.ValidationFailure([new("declaracaoDeParticipacao.liberacao",
                new DomainError(BancaErrorCodes.LiberacaoDaDeclaracaoIncoerente, Detalhe(data, banca, marco)))]);
        return Result<LiberacaoDaDeclaracaoDeParticipacao>.Success(new(data.Value));
    }

    private static string Detalhe(DateTimeOffset? data, string banca, string? marco) =>
        (marco, data) switch
        {
            ({ } m, _) => $"O marco de liberação \"{Resumida(m)}\" informado na banca \"{banca}\" não é reconhecido.",
            (null, null) => $"A data de liberação da declaração não foi informada na banca \"{banca}\".",
            (null, { } d) => $"A data de liberação \"{d.ToString("O", CultureInfo.InvariantCulture)}\" informada na banca \"{banca}\" não está em UTC.",
        } + " Informe uma data de liberação válida.";

    private static string Resumida(string valor) =>
        valor.Length <= LimiteDaCitacao ? valor : string.Concat(valor.AsSpan(0, LimiteDaCitacao - 1), "…");
}
