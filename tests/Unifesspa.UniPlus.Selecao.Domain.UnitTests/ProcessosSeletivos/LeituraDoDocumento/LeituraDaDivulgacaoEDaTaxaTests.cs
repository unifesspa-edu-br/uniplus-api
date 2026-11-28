namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

/// <summary>A divulgação e a taxa de inscrição são lidas como o documento as declara, sem cálculo nem cobrança; a recusa aponta o campo do bloco.</summary>
public sealed class LeituraDaDivulgacaoEDaTaxaTests
{
    private static DivulgacaoETaxaLidas Ler(DivulgacaoNoDocumento? divulgacao, TaxaNoDocumento? taxa) =>
        DivulgacaoETaxaLidas.Ler(new(Identificacao(), []) { Divulgacao = divulgacao, Taxa = taxa });

    private static (string? Ponteiro, string Codigo)[] Causas(DivulgacaoETaxaLidas lidas) =>
        [.. lidas.Origem.PartesRecusadas.Select(static parte => (parte.Causa.Field, parte.Causa.Error.Code))];

    [Fact(DisplayName = "A taxa que cobra e a divulgação do documento viram as configurações declaradas, com o que o documento trouxe")]
    public void TaxaEDivulgacao_Declaradas_ViramConfiguracoes()
    {
        DivulgacaoETaxaLidas lidas = Ler(
            new([ConfiguracaoDivulgacao.NumeroInscricao, ConfiguracaoDivulgacao.NomeAbreviado], null),
            new(true, "85.50", ["CADASTRO_UNICO"]));

        lidas.DivulgacaoETaxa.ConfiguracaoDivulgacao!.CamposPublicos.Should().BeEquivalentTo(ConfiguracaoDivulgacao.NumeroInscricao, ConfiguracaoDivulgacao.NomeAbreviado);
        lidas.DivulgacaoETaxa.ConfiguracaoTaxaInscricao!.Cobra.Should().BeTrue();
        lidas.DivulgacaoETaxa.ConfiguracaoTaxaInscricao.Valor.Should().Be(85.50m);
        lidas.Origem.PartesRecusadas.Should().BeEmpty();
    }

    [Fact(DisplayName = "A taxa declarada como não cobrada é lida sem valor nem fundamento, e o bloco ausente é o processo que não o declarou")]
    public void Taxa_NaoCobrada_ELidaSemValor()
    {
        DivulgacaoETaxaLidas lidas = Ler(null, new(false, null, []));

        lidas.DivulgacaoETaxa.ConfiguracaoTaxaInscricao!.Cobra.Should().BeFalse();
        lidas.DivulgacaoETaxa.ConfiguracaoDivulgacao.Should().BeNull();
        lidas.Origem.PartesRecusadas.Should().BeEmpty();
    }

    [Fact(DisplayName = "A taxa que cobra sem valor e sem fundamento é recusada em cada campo, e a divulgação recusada não impede a taxa")]
    public void Recusas_AcumulamEApontamOCampoDoBloco()
    {
        DivulgacaoETaxaLidas lidas = Ler(new([], null), new(true, null, []));

        lidas.DivulgacaoETaxa.ConfiguracaoDivulgacao.Should().BeNull();
        lidas.DivulgacaoETaxa.ConfiguracaoTaxaInscricao.Should().BeNull();
        Causas(lidas).Select(static causa => causa.Ponteiro).Should().Contain(
            ["/divulgacao/camposPublicos", "/taxaDeInscricao/valor", "/taxaDeInscricao/fundamentos"]);
    }

    [Fact(DisplayName = "As partes recusadas saem na ordem do documento: a taxa antes da divulgação")]
    public void PartesRecusadas_SaemComATaxaAntesDaDivulgacao()
    {
        DivulgacaoETaxaLidas lidas = Ler(new([], null), new(true, null, []));

        Causas(lidas).Select(static causa => causa.Ponteiro!.Split('/')[1]).Distinct().Should().Equal("taxaDeInscricao", "divulgacao");
    }

    [Theory(DisplayName = "O valor da taxa que perderia dígito ao virar decimal é recusado no campo do valor")]
    [InlineData("1.00000000000000000000000000001")]
    [InlineData("1e40")]
    public void ValorDaTaxa_ComPrecisaoAlemDoDecimal_ERecusado(string valor)
    {
        DivulgacaoETaxaLidas lidas = Ler(null, new(true, valor, ["CADASTRO_UNICO"]));

        Causas(lidas).Should().Equal(("/taxaDeInscricao/valor", "uniplus.validacao.formato"));
    }
}
