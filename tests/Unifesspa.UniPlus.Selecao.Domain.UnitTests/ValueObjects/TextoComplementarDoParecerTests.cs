namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class TextoComplementarDoParecerTests
{
    public static TheoryData<string?> TextosAceitos => [null, "a", new string('a', 500)];

    public static TheoryData<string> TextosRecusados => ["", " ", new string('a', 501), new string('a', 500) + " "];

    [Theory(DisplayName = "O texto não informado e o de 1 a 500 caracteres são aceitos")]
    [MemberData(nameof(TextosAceitos))]
    public void RecusaDoConteudo_TextoAceito_Nula(string? texto) => TextoComplementarDoParecer.RecusaDoConteudo(texto).Should().BeNull();

    [Theory(DisplayName = "O texto vazio ou com mais de 500 caracteres, contados os espaços das pontas, é recusado")]
    [MemberData(nameof(TextosRecusados))]
    public void RecusaDoConteudo_VazioOuLongo_Recusa(string texto) =>
        TextoComplementarDoParecer.RecusaDoConteudo(texto).Should().Be(new FieldError("textoComplementar",
            new DomainError(ParecerDaInscricaoErrorCodes.TextoInvalido, "O texto complementar está vazio ou acima do tamanho permitido.")));
}
