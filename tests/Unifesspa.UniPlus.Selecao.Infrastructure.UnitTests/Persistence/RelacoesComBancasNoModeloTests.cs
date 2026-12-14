namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class RelacoesComBancasNoModeloTests
{
    [Theory]
    [InlineData(typeof(DesignacaoNaBanca), "fk_designacoes_na_banca_banca")]
    [InlineData(typeof(SubstituicaoNaBanca), "fk_substituicoes_na_banca_banca")]
    public void Modelo_DaEntidade_VinculaBancaComExclusaoRestrita(Type entidade, string nomeDaRestricao)
    {
        IForeignKey chave = ModeloDaSelecao.Entidade(entidade).GetForeignKeys()
            .Single(item => item.Properties.Select(propriedade => propriedade.Name).SequenceEqual(["BancaId"]));
        chave.PrincipalEntityType.ClrType.Should().Be<IdentidadeDaBanca>();
        chave.PrincipalEntityType.GetSchema().Should().Be("selecao");
        chave.PrincipalEntityType.GetTableName().Should().Be("bancas");
        chave.PrincipalKey.Properties.Select(propriedade => propriedade.GetColumnName()).Should().Equal("id");
        chave.GetConstraintName().Should().Be(nomeDaRestricao);
        chave.DeleteBehavior.Should().Be(DeleteBehavior.Restrict);
        ModeloDaSelecao.Entidade(entidade).GetIndexes().Should().Contain(indice =>
            indice.Properties[0].Name == "BancaId" && indice.GetFilter() == null);
    }

    [Theory]
    [InlineData("designacoes_na_banca", "versao_configuracao_id")]
    [InlineData("termos_assinados_da_banca", "designacao_id")]
    public void Modelo_DaChaveEstrangeira_PossuiIndiceSemFiltro(string tabela, string coluna)
    {
        string nome = $"ix_{tabela}_{coluna}";
        IndiceDoModelo indice = ModeloDaSelecao.Indice(tabela, nome);
        nome.Length.Should().BeLessThanOrEqualTo(63);
        indice.Filtro.Should().BeNull();
        indice.Colunas.Should().Equal(coluna);
    }
}
