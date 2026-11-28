namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.DocumentoDaConfiguracao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;

/// <summary>A forma do documento não exige a fase, o tipo de documento nem o formulário da exigência: a falta não recusa o salvamento.</summary>
public sealed class ExigenciaSemCitacaoNoEsquemaTests
{
    private const string Completa = """
        "chave": "identidade", "obrigatorio": true, "abrePrazoParaReenvio": false,
        "tipoDocumentoCodigo": "RG", "faseChave": "inscricao", "formularioCodigo": "INSCRICAO"
        """;

    private static readonly LeituraDoDocumentoDaConfiguracao Leitura = new(new EsquemaDoDocumentoDaConfiguracao());

    public static TheoryData<string> Campos => ["faseChave", "tipoDocumentoCodigo", "formularioCodigo"];

    [Fact(DisplayName = "A exigência com os três campos passa pela forma")]
    public void ExigenciaCompleta_PassaPelaForma() => Ler(Completa).IsSuccess.Should().BeTrue();

    [Theory(DisplayName = "A exigência sem um dos três campos passa pela forma")]
    [MemberData(nameof(Campos))]
    public void ExigenciaSemOCampo_PassaPelaForma(string campo)
    {
        string semOCampo = string.Join(", ", Completa.Split(',').Where(trecho => !trecho.Contains($"\"{campo}\"", StringComparison.Ordinal)));

        Ler(semOCampo).IsSuccess.Should().BeTrue();
    }

    private static Result<DocumentoLido> Ler(string exigencia) => Leitura.Ler($$"""
        { "formato": "uniplus.selecao.configuracao", "versaoFormato": 1,
          "documentosExigidos": { "exigencias": [ { {{exigencia}} } ] } }
        """);
}
