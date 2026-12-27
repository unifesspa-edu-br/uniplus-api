namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Enums;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class CodigosDeContratoDoDocumentoDoResultadoTests
{
    [Fact]
    public void AnexoDoResultado_Valores_CodigosERotulosPublicados() =>
        Enum.GetValues<AnexoDoResultado>().Select(static valor => (valor, valor.Codigo(), valor.Rotulo())).Should().Equal(
            (AnexoDoResultado.Classificacao, "CLASSIFICACAO", "Anexo I – Classificação"),
            (AnexoDoResultado.ListaDeEspera, "LISTA_DE_ESPERA", "Anexo II – Lista de espera"),
            (AnexoDoResultado.ResultadoDaHabilitacao, "RESULTADO_DA_HABILITACAO", "Resultado da habilitação"));

    [Fact]
    public void SituacaoDoDocumentoDoResultado_Valores_CodigosERotulosPublicados() =>
        Enum.GetValues<SituacaoDoDocumentoDoResultado>().Select(static valor => (valor, valor.Codigo(), valor.Rotulo())).Should().Equal(
            (SituacaoDoDocumentoDoResultado.EmGeracao, "EM_GERACAO", "Em geração"),
            (SituacaoDoDocumentoDoResultado.Pronto, "PRONTO", "Pronto"),
            (SituacaoDoDocumentoDoResultado.Falhou, "FALHOU", "Não foi possível gerar"),
            (SituacaoDoDocumentoDoResultado.Descartado, "DESCARTADO", "Os dados mudaram durante a geração"),
            (SituacaoDoDocumentoDoResultado.Substituido, "SUBSTITUIDO", "Substituído por emissão mais recente"));

    [Fact]
    public void FalhaNaGeracaoDoDocumento_Valores_CodigosERotulosPublicados() =>
        Enum.GetValues<FalhaNaGeracaoDoDocumento>().Select(static valor => (valor, valor.Codigo(), valor.Rotulo())).Should().Equal(
            (FalhaNaGeracaoDoDocumento.ServicoIndisponivel, "SERVICO_INDISPONIVEL", "Um serviço necessário para gerar ou guardar o arquivo está indisponível"),
            (FalhaNaGeracaoDoDocumento.TempoEsgotado, "TEMPO_ESGOTADO", "A geração passou do prazo máximo"),
            (FalhaNaGeracaoDoDocumento.ArquivoNaoGerado, "ARQUIVO_NAO_GERADO", "O arquivo não pôde ser montado"));
}
