namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

/// <summary>Prazos da entrega e da confirmação da aplicação da decisão.</summary>
public static class PrazosDaAplicacaoDaNota
{
    public static IReadOnlyList<TimeSpan> Repeticoes { get; } = Array.AsReadOnly<TimeSpan>([TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5)]);

    public static readonly TimeSpan EsperaPelaAplicacaoAutomatica = TimeSpan.FromMinutes(5);
}
