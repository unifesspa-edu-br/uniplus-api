namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class EscolhasDeListaDeConferenciaNoModeloTests
{
    private const string Tabela = "escolhas_de_lista_conferencia";
    private const string TabelaDosItens = "itens_da_escolha_de_lista";
    private static readonly Type Escolha = typeof(EscolhaDaListaDeConferencia);
    private static readonly Type Item = typeof(ItemDaEscolhaDaListaDeConferencia);

    [Fact(DisplayName = "Só o nome de quem escolheu pode faltar, e toda coluna é descrita")]
    public void Modelo_ColunasDaEscolha() =>
        ComentariosDoModeloTests.ConferirTabelaEColunas(Escolha, Tabela).Where(static coluna => coluna.Anulavel)
            .Select(static coluna => coluna.Nome).Should().Equal("escolhida_por_nome");

    [Fact(DisplayName = "Os itens têm só a escolha, a posição, a chave e o texto, todos obrigatórios e descritos")]
    public void Modelo_ColunasDosItens()
    {
        IReadOnlyList<ColunaDoModelo> colunas = ComentariosDoModeloTests.ConferirTabelaEColunas(Item, TabelaDosItens);

        colunas.Select(static coluna => coluna.Nome).Should().BeEquivalentTo("escolha_id", "posicao", "chave", "texto");
        colunas.Should().OnlyContain(static coluna => !coluna.Anulavel);
    }

    [Theory(DisplayName = "Os textos têm a largura do cadastro e da identificação de quem escolhe")]
    [InlineData(Tabela, "lista_codigo", 60)]
    [InlineData(Tabela, "lista_nome", 200)]
    [InlineData(Tabela, "escolhida_por_emissor", 255)]
    [InlineData(Tabela, "escolhida_por_conta_id", 255)]
    [InlineData(Tabela, "escolhida_por_nome", 255)]
    [InlineData(TabelaDosItens, "chave", 64)]
    [InlineData(TabelaDosItens, "texto", 500)]
    public void Modelo_Larguras(string tabela, string coluna, int largura) =>
        ModeloDaSelecao.Colunas(tabela).Single(c => c.Nome == coluna).LarguraMaxima.Should().Be(largura);

    [Fact(DisplayName = "A escolha pertence à banca do mesmo processo, que não se apaga enquanto houver escolha")]
    public void Modelo_VinculaABancaDoProcesso()
    {
        IForeignKey vinculo = ModeloDaSelecao.Entidade(Escolha).GetForeignKeys().Should().ContainSingle().Which;

        vinculo.PrincipalEntityType.ClrType.Should().Be<IdentidadeDaBanca>();
        vinculo.Properties.Select(static propriedade => propriedade.GetColumnName()).Should().Equal("banca_id", "processo_seletivo_id");
        vinculo.PrincipalKey.GetName().Should().Be("uq_bancas_id_processo");
        vinculo.GetConstraintName().Should().Be("fk_escolhas_de_lista_conferencia_banca");
        vinculo.DeleteBehavior.Should().Be(DeleteBehavior.Restrict);
    }

    [Fact(DisplayName = "O item pertence à escolha, sem exclusão em cascata")]
    public void Modelo_VinculaOItemAEscolha()
    {
        IForeignKey vinculo = ModeloDaSelecao.Entidade(Item).GetForeignKeys().Should().ContainSingle().Which;

        vinculo.PrincipalEntityType.ClrType.Should().Be<EscolhaDaListaDeConferencia>();
        vinculo.GetConstraintName().Should().Be("fk_itens_da_escolha_de_lista_escolha");
        vinculo.DeleteBehavior.Should().Be(DeleteBehavior.Restrict);
        vinculo.PrincipalToDependent!.Name.Should().Be(nameof(EscolhaDaListaDeConferencia.Itens));
    }

    [Theory(DisplayName = "Cada análise tem um só número de escolha, e cada escolha uma só chave de item")]
    [InlineData(Tabela, "ux_escolhas_de_lista_conferencia_banca_numero", true, "banca_id", "numero")]
    [InlineData(Tabela, "ix_escolhas_de_lista_conferencia_banca_processo", false, "banca_id", "processo_seletivo_id")]
    [InlineData(TabelaDosItens, "ux_itens_da_escolha_de_lista_chave", true, "escolha_id", "chave")]
    public void Modelo_Indices(string tabela, string nome, bool unico, string primeira, string segunda)
    {
        IndiceDoModelo indice = ModeloDaSelecao.Indice(tabela, nome);

        indice.Unico.Should().Be(unico);
        indice.Filtro.Should().BeNull();
        indice.Colunas.Should().Equal(primeira, segunda);
    }

    [Fact(DisplayName = "O item é identificado pela escolha e pela posição")]
    public void Modelo_ChaveDoItem()
    {
        IKey chave = ModeloDaSelecao.Entidade(Item).FindPrimaryKey()!;

        chave.GetName().Should().Be("pk_itens_da_escolha_de_lista");
        chave.Properties.Select(static propriedade => propriedade.GetColumnName()).Should().Equal("escolha_id", "posicao");
    }

    [Fact(DisplayName = "O banco confere o número da escolha")]
    public void Modelo_Restricao() =>
        ModeloDaSelecao.SqlDaRestricao(Escolha, $"ck_{Tabela}_numero").Should().Be("numero >= 1");

    [Theory(DisplayName = "Quem escolheu é dado pessoal")]
    [InlineData(nameof(EscolhaDaListaDeConferencia.EscolhidaPorEmissor))]
    [InlineData(nameof(EscolhaDaListaDeConferencia.EscolhidaPorContaId))]
    [InlineData(nameof(EscolhaDaListaDeConferencia.EscolhidaPorNome))]
    public void Modelo_AutoriaEhPessoal(string propriedade) =>
        ClassificacaoDeProtecaoNoModelo.Resolver(ModeloDaSelecao.Propriedade(Escolha, propriedade)).Should().Be(ClassificacaoDeProtecao.Pessoal);

    [Fact(DisplayName = "O texto do item é dado interno, gravado como texto, sem cifra")]
    public void Modelo_TextoDoItemEhInternoESemCifra()
    {
        IProperty texto = ModeloDaSelecao.Propriedade(Item, nameof(ItemDaEscolhaDaListaDeConferencia.Texto));

        ClassificacaoDeProtecaoNoModelo.Resolver(texto).Should().Be(ClassificacaoDeProtecao.Interno);
        texto.GetValueConverter().Should().BeNull();
        texto.GetColumnType().Should().Be("character varying(500)");
    }
}
