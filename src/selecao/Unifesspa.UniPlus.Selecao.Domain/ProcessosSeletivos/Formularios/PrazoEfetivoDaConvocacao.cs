namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O fim do envio que uma versão do edital, publicada depois da versão da chamada, declara para o formulário.</summary>
/// <param name="VigenteAPartirDe">Quando a versão passou a valer.</param>
/// <param name="Fim">O fim do envio declarado nela.</param>
public sealed record FimDeclaradoDepois(DateTimeOffset VigenteAPartirDe, DateTimeOffset Fim);

/// <summary>
/// O único prazo de envio de um formulário para quem foi convocado (ADR-0187 e ADR-0171). O início é o declarado no
/// formulário e, sem ele, o da chamada. O fim não declarado é o da chamada, que acompanha a prorrogação dela. O fim
/// declarado é o da versão da chamada, adiado pelas versões seguintes publicadas antes de ele passar: uma retificação
/// posterior ao fim não reabre o envio, e nenhuma o antecipa.
/// </summary>
public static class PrazoEfetivoDaConvocacao
{
    /// <param name="formulario">O formulário como está na versão do edital fixada na chamada.</param>
    /// <param name="periodoDaChamada">O período de envio atual da chamada.</param>
    /// <param name="depois">Os fins declarados para o formulário nas versões posteriores à da chamada; vazia quando não há.</param>
    public static JanelaDeTempo Calcular(
        FormularioProcesso formulario, JanelaDeTempo periodoDaChamada, IReadOnlyCollection<FimDeclaradoDepois> depois)
    {
        ArgumentNullException.ThrowIfNull(formulario);
        ArgumentNullException.ThrowIfNull(periodoDaChamada);
        ArgumentNullException.ThrowIfNull(depois);

        JanelaDeTempo daVersaoDaChamada = formulario.PrazoDeEnvioResolvido(periodoDaChamada);
        return formulario.PrazoDeEnvio?.Fim is not { } declarado
            ? daVersaoDaChamada
            : new JanelaDeTempo(daVersaoDaChamada.Inicio, Adiado(declarado, depois));
    }

    private static DateTimeOffset Adiado(DateTimeOffset fim, IReadOnlyCollection<FimDeclaradoDepois> depois) =>
        depois.OrderBy(static d => d.VigenteAPartirDe)
            .Aggregate(fim, static (vigente, d) => d.VigenteAPartirDe <= vigente && d.Fim > vigente ? d.Fim : vigente);
}
