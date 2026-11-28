namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ImportacaoDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

/// <summary>A importação do resultado do documento é copiada como foi escrita: os relatórios na ordem do documento e a chave da primeira fase.</summary>
public sealed class LeituraDaImportacaoDoResultadoDoDocumentoTests
{
    private static DeclaracoesDoDocumento Declaracoes(string documento) => DeclaracoesDoDocumentoLidas.De(JsonNode.Parse(documento)!.AsObject());

    [Fact(DisplayName = "O documento sem o bloco da importação fica sem bloco")]
    public void BlocoAusente_FicaSemBloco() =>
        Declaracoes("{}").Importacao.Should().BeNull();

    [Fact(DisplayName = "O bloco copia os relatórios na ordem escrita e a chave da primeira fase")]
    public void Bloco_CopiaRelatoriosEAChaveDaFase()
    {
        DeclaracoesDoDocumento declaracoes = Declaracoes("""
            { "importacao": { "relatorios": [ { "leiauteCodigo": "INEP_RETORNO_ENEM", "leiauteVersao": "v1" } ], "primeiraFaseDepoisDaImportacaoChave": "fase_matricula" } }
            """);

        declaracoes.Importacao!.PrimeiraFaseDepoisDaImportacaoChave.Should().Be("fase_matricula");
        declaracoes.Importacao.Relatorios.Should().Equal(new RelatorioInformado("INEP_RETORNO_ENEM", "v1"));
    }
}
