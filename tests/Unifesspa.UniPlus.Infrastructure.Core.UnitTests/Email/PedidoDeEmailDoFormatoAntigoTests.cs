namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Email;

using System.Reflection;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Email;
using Unifesspa.UniPlus.Kernel.Tempo;

using Wolverine.Attributes;
using Wolverine.Util;

public sealed class PedidoDeEmailDoFormatoAntigoTests
{
    private const string Identidade = "Unifesspa.UniPlus.Application.Abstractions.Email.EnviarEmail";

    [Fact]
    public void Identidade_TipoAntigo_UsaNomeGravadoAnteriormente()
    {
        CustomAttributeData atributo = typeof(PedidoDeEmailDoFormatoAntigo).CustomAttributes.Single(a => a.AttributeType == typeof(MessageIdentityAttribute));
        atributo.ConstructorArguments.Single().Value.Should().Be(Identidade);
        typeof(PedidoDeEmailDoFormatoAntigo).ToMessageTypeName().Should().Be(Identidade);
    }

    [Fact]
    public void Desserializar_FormatoAntigo_PreservaOsSeisCampos()
    {
        const string json = """
            {"mensagemId":"12345678-1234-1234-1234-123456789abc","destinatario":"helena@example.org","assunto":"Confirmação","corpoTexto":"Código 12345678","corpoHtml":"<p>Código 12345678</p>","finalidade":"instalacao.codigo"}
            """;
        JsonSerializerOptions opcoes = new(JsonSerializerDefaults.Web);
        OpcoesJsonDasMensagens.Configurar(opcoes);
        PedidoDeEmailDoFormatoAntigo? pedido = JsonSerializer.Deserialize<PedidoDeEmailDoFormatoAntigo>(json, opcoes);
        pedido.Should().Be(Pedido());
    }

    [Fact]
    public void ParaEnviarEmail_PedidoAntigo_PreservaOsSeisCampos() =>
        Pedido().ParaEnviarEmail().Should().Be(new EnviarEmail(Guid.Parse("12345678-1234-1234-1234-123456789abc"),
            "helena@example.org", "Confirmação", "Código 12345678", "<p>Código 12345678</p>", "instalacao.codigo"));

    private static PedidoDeEmailDoFormatoAntigo Pedido() => new(Guid.Parse("12345678-1234-1234-1234-123456789abc"),
        "helena@example.org", "Confirmação", "Código 12345678", "<p>Código 12345678</p>", "instalacao.codigo");
}
