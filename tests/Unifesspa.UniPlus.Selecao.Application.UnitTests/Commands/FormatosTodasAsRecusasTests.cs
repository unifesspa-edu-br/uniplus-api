namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDosDocumentosExigidos;

public sealed class FormatosTodasAsRecusasTests
{
    [Fact]
    public void Resolver_DoisItensInvalidos_DevolveTodasAsPosicoes()
    {
        using JsonDocument documento = JsonDocument.Parse("[42, \"PDF\", false]");
        Result<FormatosPermitidos> resultado = EscritaDosFormatosPermitidos.Resolver(documento.RootElement);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("[0]", "FormatosPermitidos.FormaInvalida"), ("[2]", "FormatosPermitidos.FormaInvalida"));
    }
    [Fact]
    public void Resolver_FormaEConteudoInvalidos_DevolveTodasNaOrdem()
    {
        using JsonDocument documento = JsonDocument.Parse("""[42,"PDF",{"tamanhoMaximoBytesMax":0},{"formato":"DOCX","tamanhoMaximoBytesMax":"x"},{"formato":"PDF","tamanhoMaximoBytesMax":-1}]""");
        Result<FormatosPermitidos> resultado = EscritaDosFormatosPermitidos.Resolver(documento.RootElement);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("[0]", "FormatosPermitidos.FormaInvalida"), ("[2]", "FormatosPermitidos.FormaInvalida"),
            ("[3]", "FormatosPermitidos.FormaInvalida"), ("[2]", "FormatosPermitidos.TamanhoMaximoBytesMaxInvalido"),
            ("[3]", "FormatosPermitidos.FormatoInvalido"), ("[4]", "FormatosPermitidos.FormatoDuplicado"),
            ("[4]", "FormatosPermitidos.TamanhoMaximoBytesMaxInvalido"));
    }

    [Fact]
    public void Resolver_UmFormatoDesconhecido_DevolveARecusaNaPosicao()
    {
        using JsonDocument documento = JsonDocument.Parse("""["PDF","DOCX"]""");
        Result<FormatosPermitidos> resultado = EscritaDosFormatosPermitidos.Resolver(documento.RootElement);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code, erro.Error.Message)).Should().Equal(
            ("[1]", "FormatosPermitidos.FormatoInvalido", "Formato não reconhecido."));
    }
    [Fact]
    public async Task Handle_DoisFormatosRecusados_NaoGravaEApontaAsPosicoes()
    {
        CenarioDaExigencia cenario = ProcessoComUmaFase();
        using JsonDocument documento = JsonDocument.Parse("""[42,"PDF",false]""");
        Result resultado = await cenario.DefinirAsync(cenario.ItemGeral(documento.RootElement));

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("regrasDeComprovacao[0].documento.requisitos.formatosPermitidos[0]", "FormatosPermitidos.FormaInvalida"),
            ("regrasDeComprovacao[0].documento.requisitos.formatosPermitidos[2]", "FormatosPermitidos.FormaInvalida"));
        cenario.Processo.DocumentosExigidos.Should().BeEmpty();
    }
}
