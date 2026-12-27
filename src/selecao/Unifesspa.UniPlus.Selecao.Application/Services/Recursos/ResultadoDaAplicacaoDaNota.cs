namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>O resultado de aplicar uma decisão de recurso às notas; só a impedida traz o que a impediu.</summary>
internal sealed record ResultadoDaAplicacaoDaNota
{
    private ResultadoDaAplicacaoDaNota(SituacaoDaAplicacaoDaNota situacao, DomainError? impedimento) =>
        (Situacao, Impedimento) = (situacao, impedimento);

    internal SituacaoDaAplicacaoDaNota Situacao { get; }

    internal DomainError? Impedimento { get; }

    internal static ResultadoDaAplicacaoDaNota Aplicada() => new(SituacaoDaAplicacaoDaNota.Aplicada, null);

    internal static ResultadoDaAplicacaoDaNota JaProcessada() => new(SituacaoDaAplicacaoDaNota.JaProcessada, null);

    internal static ResultadoDaAplicacaoDaNota Impedida(DomainError impedimento)
    {
        ArgumentNullException.ThrowIfNull(impedimento);
        return new(SituacaoDaAplicacaoDaNota.Impedida, impedimento);
    }
}
