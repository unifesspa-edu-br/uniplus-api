namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Email;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Kernel.Tempo;

public sealed class FormatoAntigoDeEnviarEmailTests
{
    [Fact]
    public void Desserializar_FormatoAntigo_PreservaOsSeisCampos()
    {
        const string json = """
            {"mensagemId":"12345678-1234-1234-1234-123456789abc","destinatario":"helena@example.org","assunto":"Confirmação","corpoTexto":"Código 12345678","corpoHtml":"<p>Código 12345678</p>","finalidade":"instalacao.codigo"}
            """;
        JsonSerializerOptions opcoes = new(JsonSerializerDefaults.Web);
        OpcoesJsonDasMensagens.Configurar(opcoes);
        EnviarEmail? mensagem = JsonSerializer.Deserialize<EnviarEmail>(json, opcoes);
        mensagem.Should().Be(new EnviarEmail(Guid.Parse("12345678-1234-1234-1234-123456789abc"),
            "helena@example.org", "Confirmação", "Código 12345678", "<p>Código 12345678</p>", "instalacao.codigo"));
    }
}
