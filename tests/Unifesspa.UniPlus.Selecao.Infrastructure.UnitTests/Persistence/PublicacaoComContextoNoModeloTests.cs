namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Converters;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class PublicacaoComContextoNoModeloTests
{
    [Theory]
    [InlineData("processo_seletivo_id", false)]
    [InlineData("versao_configuracao_id", false)]
    [InlineData("item_do_edital", false)]
    [InlineData("chamada_id", false)]
    [InlineData("ciclo", false)]
    [InlineData("banca_id", true)]
    [InlineData("antecessora_ato_id", true)]
    public void Modelo_ColunaDaPublicacao_TemNulidadeEsperada(string nome, bool anulavel)
    {
        ModeloDaSelecao.Colunas("publicacoes_com_contexto").Single(c => c.Nome == nome).Anulavel.Should().Be(anulavel);
    }

    [Theory]
    [InlineData("processo_seletivo_id")]
    [InlineData("chamada_id")]
    public void Modelo_ColunaDaComposicao_EObrigatoria(string nome)
    {
        ModeloDaSelecao.Colunas("preliminares_do_definitivo").Single(c => c.Nome == nome).Anulavel.Should().BeFalse();
    }

    [Fact]
    public void Modelo_Item_ConverteIdentidadePelaChave()
    {
        IProperty propriedade = ModeloDaSelecao.PropriedadeDaColuna("publicacoes_com_contexto", "item_do_edital");
        propriedade.GetValueConverter().Should().BeOfType<IdentidadeDoItemDoEditalValueConverter>();
        const string chave = "fase:12345678-1234-1234-1234-123456789abc|RESULTADO|PRELIMINAR";
        IdentidadeDoItemDoEdital.DaChaveGravada(chave).Chave.Should().Be(chave);
    }
}
