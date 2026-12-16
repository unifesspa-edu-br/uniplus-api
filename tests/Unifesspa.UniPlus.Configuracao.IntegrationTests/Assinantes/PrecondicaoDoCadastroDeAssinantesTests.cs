namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Assinantes;

using AwesomeAssertions;

using Microsoft.Extensions.Primitives;

using Unifesspa.UniPlus.Configuracao.API.Http;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;

/// <summary>
/// O analisador do <c>If-Match</c> das escritas, chamado direto: o cliente HTTP de teste normaliza o cabeçalho antes de
/// enviá-lo e não entrega a vírgula sobrando no começo ou no fim.
/// </summary>
public sealed class PrecondicaoDoCadastroDeAssinantesTests
{
    public static TheoryData<string[]> FormatosRecusados =>
    [
        new[] { ",\"1\"" },
        new[] { "\"1\"," },
        new[] { "\"1\",,\"2\"" },
        new[] { "\"1\", \"2\"" },
        new[] { "", "\"1\"" },
        new[] { "\"1\"", "" },
        new[] { "\"1\"", "\"2\"" },
        new[] { "\" 1\"" },
        new[] { "\"+1\"" },
        .. FormatosSemRevisaoForte(),
    ];

    private static string[][] FormatosSemRevisaoForte() =>
    [
        ["W/\"1\""],
        ["*"],
        ["1"],
        ["\"\""],
        [""],
    ];

    [Theory(DisplayName = "O If-Match que não é uma única revisão forte é recusado como malformado")]
    [MemberData(nameof(FormatosRecusados))]
    public void Ler_FormatoRecusado_PrecondicaoMalformada(string[] valores)
    {
        IfMatchDoCadastro resultado = PrecondicaoDoCadastroDeAssinantes.Ler(new StringValues(valores));

        resultado.Forma.Should().Be(FormaDoIfMatch.Malformada);
        resultado.Numero.Should().BeNull();
    }

    [Theory(DisplayName = "Uma única revisão forte, com espaços em volta, é lida")]
    [InlineData("\"1\"", 1)]
    [InlineData(" \"7\" ", 7)]
    public void Ler_RevisaoForte_Lida(string valor, int esperada)
    {
        IfMatchDoCadastro resultado = PrecondicaoDoCadastroDeAssinantes.Ler(new StringValues(valor));

        resultado.Forma.Should().Be(FormaDoIfMatch.Informada);
        resultado.Numero.Should().Be(esperada);
    }

    [Fact(DisplayName = "O cabeçalho ausente não é erro de formato")]
    public void Ler_Ausente_SemRevisao()
    {
        IfMatchDoCadastro resultado = PrecondicaoDoCadastroDeAssinantes.Ler(StringValues.Empty);

        resultado.Forma.Should().Be(FormaDoIfMatch.Ausente);
        resultado.Numero.Should().BeNull();
    }
}
