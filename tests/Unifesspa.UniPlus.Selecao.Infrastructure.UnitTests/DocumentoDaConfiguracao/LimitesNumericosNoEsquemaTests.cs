namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

public sealed class LimitesNumericosNoEsquemaTests
{
    [Fact]
    public void Peso_NoLimite_EAceito() => Avaliar("\"etapas\":[{\"chave\":\"prova\",\"peso\":99999999999999.9999}]").Should().BeEmpty();

    [Fact]
    public void Peso_AcimaDoLimite_IndicaOMaximoNoPonteiro()
    {
        FieldError erro = Avaliar("\"etapas\":[{\"chave\":\"prova\",\"peso\":100000000000000}]").Should().ContainSingle().Subject;
        erro.Field.Should().Be("/etapas/0/peso");
        erro.Error.Code.Should().Be(DocumentoDaConfiguracaoErrorCodes.ValorInvalido);
        erro.Error.Message.Should().Be("O número passa do maior valor aceito. Use no máximo 99.999.999.999.999,9999.");
    }

    [Fact]
    public void Peso_ComMaisDeQuatroCasas_IndicaOCuidadoNoPonteiro()
    {
        FieldError erro = Avaliar("\"etapas\":[{\"chave\":\"prova\",\"peso\":1.00001}]").Should().ContainSingle().Subject;
        erro.Field.Should().Be("/etapas/0/peso");
        erro.Error.Message.Should().Be("O número tem mais casas decimais do que o campo aceita. Use no máximo 4 casas decimais.");
    }

    [Fact]
    public void Inteiro_AcimaDoLimiteReferenciado_IndicaOMaximo()
    {
        FieldError erro = Avaliar("\"distribuicaoVagas\":[{\"ofertaCursoCodigo\":\"CURSO\",\"vagasOfertadasBase\":2147483648}]").Should().ContainSingle().Subject;
        erro.Field.Should().Be("/distribuicaoVagas/0/vagasOfertadasBase");
        erro.Error.Message.Should().Be("O número passa do maior valor aceito. Use no máximo 2.147.483.647.");
    }

    [Fact]
    public void CasasArredondamento_AcimaDoMaximo_RecusaUmaVez()
    {
        var leitura = new LeituraDoDocumentoDaConfiguracao(new EsquemaDoDocumentoDaConfiguracao());
        Result<DocumentoLido> resultado = leitura.Ler("""{"formato":"uniplus.selecao.configuracao","versaoFormato":1,"classificacao":{"casasArredondamento":5}}""");
        FieldError erro = resultado.Errors.Should().ContainSingle().Subject;
        erro.Field.Should().Be("/classificacao/casasArredondamento");
    }

    [Fact]
    public void Nome_NoLimite_EAceito() => Avaliar($"\"identificacao\":{{\"nome\":\"{new string('a', DocumentoDoRascunho.NomeMaxLength)}\"}}").Should().BeEmpty();

    [Fact]
    public void Nome_AcimaDoLimite_IndicaOTamanhoNoPonteiro()
    {
        FieldError erro = Avaliar($"\"identificacao\":{{\"nome\":\"{new string('a', DocumentoDoRascunho.NomeMaxLength + 1)}\"}}").Should().ContainSingle().Subject;
        erro.Field.Should().Be("/identificacao/nome");
        erro.Error.Message.Should().Be($"O texto passa do tamanho aceito. Use no máximo {DocumentoDoRascunho.NomeMaxLength} caracteres.");
    }

    private static IReadOnlyList<FieldError> Avaliar(string trecho) => new EsquemaDoDocumentoDaConfiguracao().Avaliar(
        JsonNode.Parse($"{{\"formato\":\"uniplus.selecao.configuracao\",\"versaoFormato\":1,{trecho}}}")!.AsObject());
}
