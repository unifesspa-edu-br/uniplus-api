namespace Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

using System.Diagnostics.Metrics;

/// <summary>A situação da integração com o Google: uma série por situação, com 1 na atual e 0 nas demais.</summary>
internal sealed class MetricasDoAcessoAoGoogle : IDisposable
{
    public const string NomeDoMedidor = "Unifesspa.UniPlus.SalasDeVideoconferencia";

    public const string NomeDaSituacao = "uniplus.salas_videoconferencia.integracao";

    public MetricasDoAcessoAoGoogle(ConfiguracaoDoAcessoAoGoogle configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        Medidor.CreateObservableGauge(
            NomeDaSituacao,
            () => Observar(configuracao.Situacao),
            description: "Situação da integração com o Google para as salas de videoconferência");
    }

    public Meter Medidor { get; } = new(NomeDoMedidor);

    public void Dispose() => Medidor.Dispose();

    private static IEnumerable<Measurement<int>> Observar(SituacaoDaIntegracaoComOGoogle atual) =>
        Enum.GetValues<SituacaoDaIntegracaoComOGoogle>().Select(situacao => new Measurement<int>(
            situacao == atual ? 1 : 0, new KeyValuePair<string, object?>("situacao", Rotulo(situacao))));

    private static string Rotulo(SituacaoDaIntegracaoComOGoogle situacao) => situacao switch
    {
        SituacaoDaIntegracaoComOGoogle.Desligada => "desligada",
        SituacaoDaIntegracaoComOGoogle.Ligada => "ligada",
        _ => "configuracao_incompleta",
    };
}
