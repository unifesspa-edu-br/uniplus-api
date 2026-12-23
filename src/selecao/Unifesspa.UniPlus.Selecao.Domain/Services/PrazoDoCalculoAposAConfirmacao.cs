namespace Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>
/// Por quanto tempo se espera o cálculo que a confirmação do fim da importação das notas inicia. Passado o prazo sem ele gravado, a unidade
/// responsável pode pedi-lo.
/// </summary>
public static class PrazoDoCalculoAposAConfirmacao
{
    public static TimeSpan Duracao { get; } = TimeSpan.FromMinutes(5);

    /// <summary>Verdadeiro enquanto passou menos que o prazo; no instante exato em que ele se completa, já acabou.</summary>
    public static bool AindaCorre(DateTimeOffset confirmadaEm, DateTimeOffset instante) => instante - confirmadaEm < Duracao;
}
