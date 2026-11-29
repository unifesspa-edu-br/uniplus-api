namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.DocumentoDaConfiguracao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

/// <summary>
/// A exigência e o grupo de comprovação não declaram prazo para reenvio: quem analisa o documento é que pede o reenvio.
/// O documento de configuração que ainda traz o campo é recusado como campo desconhecido, no caminho do campo.
/// </summary>
public sealed class ReenvioForaDoDocumentoDaConfiguracaoTests
{
    private const string CampoRetirado = "abrePrazoParaReenvio";

    private static readonly LeituraDoDocumentoDaConfiguracao Leitura = new(new EsquemaDoDocumentoDaConfiguracao());

    [Fact(DisplayName = "A exigência e o grupo sem o campo de reenvio passam pela forma")]
    public void SemOCampoDeReenvio_PassaPelaForma() =>
        Ler("""{ "chave": "identidade", "obrigatorio": true }""", """{ "forma": "TODOS_OS_ITENS", "itens": [] }""").IsSuccess.Should().BeTrue();

    [Fact(DisplayName = "O campo de reenvio na exigência e no grupo é recusado como campo desconhecido, cada um no seu caminho")]
    public void ComOCampoDeReenvio_RecusaComoCampoDesconhecido()
    {
        Result<DocumentoLido> lido = Ler(
            $$"""{ "chave": "identidade", "obrigatorio": true, "{{CampoRetirado}}": true }""",
            $$"""{ "forma": "TODOS_OS_ITENS", "{{CampoRetirado}}": false, "itens": [] }""");

        lido.Errors.Should().HaveCount(2);
        lido.Errors.Select(static causa => (causa.Field, causa.Error.Code)).Should().Equal(
            ($"/documentosExigidos/exigencias/0/{CampoRetirado}", DocumentoDaConfiguracaoErrorCodes.CampoDesconhecido),
            ($"/documentosExigidos/regrasDeComprovacao/0/{CampoRetirado}", DocumentoDaConfiguracaoErrorCodes.CampoDesconhecido));
    }

    private static Result<DocumentoLido> Ler(string exigencia, string regra) => Leitura.Ler($$"""
        { "formato": "uniplus.selecao.configuracao", "versaoFormato": 1,
          "documentosExigidos": { "exigencias": [ {{exigencia}} ], "regrasDeComprovacao": [ {{regra}} ] } }
        """);
}
