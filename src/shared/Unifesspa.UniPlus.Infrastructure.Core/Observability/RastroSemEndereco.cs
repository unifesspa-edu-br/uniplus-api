namespace Unifesspa.UniPlus.Infrastructure.Core.Observability;

using System.Diagnostics;

internal static class RastroSemEndereco
{
    private static readonly HttpRequestOptionsKey<bool> Chave = new("uniplus.rastro_sem_endereco");
    private const string MarcaDaAtividade = "uniplus.rastro_sem_endereco";

    internal static void Marcar(HttpRequestMessage requisicao) => requisicao.Options.Set(Chave, true);

    internal static void ProtegerRequisicao(Activity atividade, HttpRequestMessage requisicao)
    {
        if (!EstaMarcada(requisicao))
            return;
        atividade.SetCustomProperty(MarcaDaAtividade, true);
        Limpar(atividade, requisicao.RequestUri);
    }

    internal static void ProtegerResposta(Activity atividade, HttpResponseMessage resposta)
    {
        if (resposta.RequestMessage is { } requisicao && EstaMarcada(requisicao))
            Limpar(atividade, requisicao.RequestUri);
    }

    internal static void ProtegerExcecao(Activity atividade)
    {
        if (atividade.GetCustomProperty(MarcaDaAtividade) is true)
            Limpar(atividade, null);
    }

    private static bool EstaMarcada(HttpRequestMessage requisicao) =>
        requisicao.Options.TryGetValue(Chave, out bool marcada) && marcada;

    private static void Limpar(Activity atividade, Uri? endereco)
    {
        if (endereco is not null)
            atividade.SetTag("url.full", $"{endereco.Scheme}://{endereco.Authority}");
        atividade.SetTag("url.path", null);
        atividade.SetTag("url.query", null);
        atividade.SetTag("http.url", null);
        atividade.SetTag("http.target", null);
        if (atividade.StatusDescription is not null)
            atividade.SetStatus(atividade.Status);
    }
}
