namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Instante conferido de liberação da declaração de participação.</summary>
public sealed record LiberacaoDaDeclaracaoDeParticipacao
{
    public DateTimeOffset Data { get; }

    private LiberacaoDaDeclaracaoDeParticipacao(DateTimeOffset data) => Data = data;

    public static Result<LiberacaoDaDeclaracaoDeParticipacao> Criar(DateTimeOffset? data, string? marco = null)
    {
        if (data is null || data.Value.Offset != TimeSpan.Zero || marco is not null)
            return Result<LiberacaoDaDeclaracaoDeParticipacao>.ValidationFailure([new("declaracaoDeParticipacao.liberacao",
                new DomainError(BancaErrorCodes.LiberacaoDaDeclaracaoIncoerente, "Informe uma data de liberação."))]);
        return Result<LiberacaoDaDeclaracaoDeParticipacao>.Success(new(data.Value));
    }
}
