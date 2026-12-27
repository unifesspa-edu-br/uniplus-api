namespace Unifesspa.UniPlus.Selecao.Infrastructure;

/// <summary>O que toda conexão do módulo com um serviço externo exige, qualquer que seja o serviço.</summary>
internal static class ConexaoComServicoExterno
{
    /// <summary>
    /// O endereço é uma URI absoluta http ou https. Conferido na subida: aceito mal formado, ele só falharia na criação do
    /// cliente, fora do tratamento de falha de quem chama o serviço.
    /// </summary>
    internal static bool EnderecoHttpAbsoluto(string? endereco) =>
        Uri.TryCreate(endereco, UriKind.Absolute, out Uri? uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    /// <summary>
    /// Conexão que não segue redirecionamento: segui-lo entregaria credencial ou dado de pessoas a um destino que ninguém
    /// configurou.
    /// </summary>
    internal static HttpMessageHandler SemSeguirRedirecionamento() => new HttpClientHandler { AllowAutoRedirect = false };
}
