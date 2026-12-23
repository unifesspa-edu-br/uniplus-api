namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.ApiAcademica;

using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

/// <summary>Uma resposta de exemplo entregue pela equipe da API acadêmica.</summary>
internal sealed record ExemploDaApiAcademica(HttpStatusCode Status, string ContentType, string Corpo)
{
    public static ExemploDaApiAcademica Ler(string nome)
    {
        using JsonDocument arquivo = LerArquivo(nome);
        JsonElement exemplo = arquivo.RootElement;

        return new ExemploDaApiAcademica(
            (HttpStatusCode)exemplo.GetProperty("status").GetInt32(),
            exemplo.GetProperty("contentType").GetString()!,
            exemplo.GetProperty("corpo").GetRawText());
    }

    public static JsonDocument LerArquivo(string nome) =>
        JsonDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "ApiAcademica", "Exemplos", $"{nome}.json")));

    public HttpResponseMessage Responder()
    {
        ByteArrayContent corpo = new(Encoding.UTF8.GetBytes(Corpo));
        corpo.Headers.ContentType = MediaTypeHeaderValue.Parse(ContentType);
        return new HttpResponseMessage(Status) { Content = corpo };
    }
}
