namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class FormasDeEncaminhamentoNoModeloTests
{
    private const string Tabela = "formas_de_encaminhamento";
    private static readonly Type Entidade = typeof(DefinicaoDaFormaDeEncaminhamento);

    [Fact(DisplayName = "Só a forma anterior e o nome de quem definiu podem faltar, e toda coluna é descrita")]
    public void Modelo_ColunasDescritasEObrigatorias() =>
        ComentariosDoModeloTests.ConferirTabelaEColunas(Entidade, Tabela).Where(static coluna => coluna.Anulavel)
            .Select(static coluna => coluna.Nome).Should().BeEquivalentTo("forma_anterior", "definida_por_nome");

    [Fact(DisplayName = "A definição pertence à banca do mesmo processo, que não se apaga enquanto houver definição")]
    public void Modelo_VinculaABancaDoProcesso()
    {
        IForeignKey vinculo = ModeloDaSelecao.Entidade(Entidade).GetForeignKeys().Should().ContainSingle().Which;

        vinculo.PrincipalEntityType.ClrType.Should().Be<IdentidadeDaBanca>();
        vinculo.Properties.Select(static propriedade => propriedade.GetColumnName()).Should().Equal("banca_id", "processo_seletivo_id");
        vinculo.PrincipalKey.GetName().Should().Be("uq_bancas_id_processo");
        vinculo.GetConstraintName().Should().Be("fk_formas_de_encaminhamento_banca");
        vinculo.DeleteBehavior.Should().Be(DeleteBehavior.Restrict);
    }

    [Fact(DisplayName = "Cada análise tem uma só definição de cada número")]
    public void Modelo_NumeroUnicoPorBanca()
    {
        IndiceDoModelo indice = ModeloDaSelecao.Indice(Tabela, "ux_formas_de_encaminhamento_banca_numero");

        indice.Unico.Should().BeTrue();
        indice.Filtro.Should().BeNull();
        indice.Colunas.Should().Equal("banca_id", "numero");
    }

    [Theory(DisplayName = "O banco confere o número, a forma anterior e os códigos")]
    [InlineData("numero", "numero >= 1")]
    [InlineData("primeira", "(numero = 1) = (forma_anterior IS NULL)")]
    [InlineData("mudanca", "forma_anterior <> forma")]
    [InlineData("forma", "forma IN ('AUTOMATICA', 'MANUAL')")]
    [InlineData("forma_anterior", "forma_anterior IN ('AUTOMATICA', 'MANUAL')")]
    public void Modelo_Restricoes(string restricao, string sql) =>
        ModeloDaSelecao.SqlDaRestricao(Entidade, $"ck_{Tabela}_{restricao}").Should().Be(sql);

    [Theory(DisplayName = "Quem definiu é dado pessoal")]
    [InlineData(nameof(DefinicaoDaFormaDeEncaminhamento.DefinidaPorEmissor))]
    [InlineData(nameof(DefinicaoDaFormaDeEncaminhamento.DefinidaPorContaId))]
    [InlineData(nameof(DefinicaoDaFormaDeEncaminhamento.DefinidaPorNome))]
    public void Modelo_AutoriaEhPessoal(string propriedade) =>
        ClassificacaoDeProtecaoNoModelo.Resolver(ModeloDaSelecao.Propriedade(Entidade, propriedade)).Should().Be(ClassificacaoDeProtecao.Pessoal);
}
