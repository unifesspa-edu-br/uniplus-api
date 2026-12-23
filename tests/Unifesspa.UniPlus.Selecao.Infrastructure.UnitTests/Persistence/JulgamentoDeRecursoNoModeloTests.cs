namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class JulgamentoDeRecursoNoModeloTests
{
    private const int MaximoDoNomeNoPostgres = 63;

    public static TheoryData<Type, string> Tabelas => new()
    {
        { typeof(JulgamentoDeRecurso), "julgamentos_de_recurso" },
        { typeof(RecursoDoJulgamento), "recursos_do_julgamento" },
        { typeof(EncaminhamentoDoRecurso), "encaminhamentos_do_recurso" },
        { typeof(PropostaDoJulgamento), "propostas_do_julgamento" },
        { typeof(NotaDaProposta), "notas_da_proposta" },
        { typeof(VotoDoJulgamento), "votos_do_julgamento" },
        { typeof(VotacaoDoJulgamento), "votacoes_do_julgamento" },
        { typeof(DevolucaoDaProposta), "devolucoes_da_proposta" },
        { typeof(DecisaoDeRecurso), "decisoes_de_recurso" },
    };

    [Theory]
    [MemberData(nameof(Tabelas))]
    public void TabelaDoJulgamento_TemComentarioNaTabelaENasColunas(Type entidade, string tabela) =>
        ComentariosDoModeloTests.ConferirTabelaEColunas(entidade, tabela);

    /// <summary>Sem isso, a linha nova encontrada pela navegação seria gravada como alteração, que o banco recusa.</summary>
    [Theory]
    [MemberData(nameof(Tabelas))]
    public void Identificador_VemDoDominio(Type entidade, string tabela) =>
        ModeloDaSelecao.Propriedade(entidade, "Id").ValueGenerated.Should().Be(ValueGenerated.Never, tabela);

    [Theory]
    [MemberData(nameof(Tabelas))]
    public void ChaveEstrangeira_RecusaApagarOReferenciadoETemIndice(Type entidade, string tabela)
    {
        IEntityType tipo = ModeloDaSelecao.Entidade(entidade);
        string[][] indices = [.. tipo.GetIndexes().Where(static indice => indice.GetFilter() is null).Select(static indice => Nomes(indice.Properties))];

        tipo.GetForeignKeys().Should().NotBeEmpty(tabela).And.OnlyContain(static chave => chave.DeleteBehavior == DeleteBehavior.Restrict);
        tipo.GetForeignKeys().Select(static chave => Nomes(chave.Properties))
            .Should().OnlyContain(chave => indices.Any(indice => indice.Take(chave.Length).SequenceEqual(chave)));
    }

    [Theory]
    [MemberData(nameof(Tabelas))]
    public void NomeDeChaveEDeIndice_CabeNoBancoSemCorte(Type entidade, string tabela)
    {
        IEntityType tipo = ModeloDaSelecao.Entidade(entidade);
        IEnumerable<string?> nomes = tipo.GetKeys().Select(static chave => chave.GetName())
            .Concat(tipo.GetForeignKeys().Select(static chave => chave.GetConstraintName()))
            .Concat(tipo.GetIndexes().Select(static indice => indice.GetDatabaseName()));

        nomes.Should().OnlyContain(static nome => nome != null && nome.Length < MaximoDoNomeNoPostgres, tabela);
    }

    [Theory]
    [InlineData("julgamentos_de_recurso", "ux_julgamentos_de_recurso_anterior", "anterior_id,processo_seletivo_id,inscricao_id")]
    [InlineData("recursos_do_julgamento", "ux_recursos_do_julgamento_decisao", "decisao_recorrida_id,processo_seletivo_id,inscricao_id")]
    [InlineData("encaminhamentos_do_recurso", "ux_encaminhamentos_do_recurso_numero", "julgamento_id,processo_seletivo_id,numero")]
    [InlineData("propostas_do_julgamento", "ux_propostas_do_julgamento_numero", "julgamento_id,numero")]
    [InlineData("notas_da_proposta", "ux_notas_da_proposta_edicao_area", "proposta_id,edicao_codigo,area_codigo")]
    [InlineData("votos_do_julgamento", "ux_votos_do_julgamento_lugar", "proposta_id,lugar_id,numero_no_lugar")]
    [InlineData("votacoes_do_julgamento", "ux_votacoes_do_julgamento_proposta", "proposta_id")]
    [InlineData("devolucoes_da_proposta", "ux_devolucoes_da_proposta_proposta", "proposta_id")]
    [InlineData("decisoes_de_recurso", "ux_decisoes_de_recurso_julgamento", "julgamento_id")]
    public void ChaveUnica_CobreAsColunasSemFiltro(string tabela, string nome, string colunas)
    {
        IndiceDoModelo indice = ModeloDaSelecao.Indice(tabela, nome);

        (indice.Unico, indice.Filtro, string.Join(',', indice.Colunas)).Should().Be((true, null, colunas));
    }

    [Fact]
    public void PrimeiroJulgamentoDaDecisao_EUnicoMesmoComColunasNulas()
    {
        IIndex indice = ModeloDaSelecao.Entidade(typeof(JulgamentoDeRecurso)).GetIndexes()
            .Single(static indice => indice.GetDatabaseName() == "ux_julgamentos_de_recurso_decisao");

        (indice.IsUnique, indice.GetAreNullsDistinct(), indice.GetFilter()).Should().Be((true, false, "anterior_id IS NULL"));
        Nomes(indice.Properties).Should().Equal(
            "InscricaoId", "TipoFaseOrigemId", "EtapaProcessoId", "TipoDeDecisao", "TipoDoAlvo", "Alvo", "ChamadaId");
    }

    [Theory]
    [InlineData("propostas_do_julgamento", "item_melhora")]
    [InlineData("votos_do_julgamento", "sentido")]
    [InlineData("votacoes_do_julgamento", "sentido_apurado")]
    [InlineData("votacoes_do_julgamento", "favoraveis")]
    [InlineData("votacoes_do_julgamento", "desfavoraveis")]
    [InlineData("decisoes_de_recurso", "sentido")]
    [InlineData("decisoes_de_recurso", "motivo_id")]
    public void ResultadoEmClaro_EDadoPessoal(string tabela, string coluna) =>
        Protecao(tabela, coluna).Should().Be(ClassificacaoDeProtecao.Pessoal);

    [Theory]
    [InlineData("edicao_codigo")]
    [InlineData("area_codigo")]
    [InlineData("nota")]
    [InlineData("situacao")]
    public void NotaCorrigida_EDadoPessoal(string coluna) =>
        Protecao("notas_da_proposta", coluna).Should().Be(ClassificacaoDeProtecao.Pessoal);

    [Theory]
    [InlineData("propostas_do_julgamento")]
    [InlineData("votos_do_julgamento")]
    [InlineData("votacoes_do_julgamento")]
    [InlineData("decisoes_de_recurso")]
    public void ResultadoCifrado_EDadoSensivel(string tabela)
    {
        Protecao(tabela, "resultado_cifrado").Should().Be(ClassificacaoDeProtecao.Sensivel);
        Protecao(tabela, "resultado_hmac").Should().Be(ClassificacaoDeProtecao.Sensivel);
    }

    private static ClassificacaoDeProtecao? Protecao(string tabela, string coluna) =>
        ClassificacaoDeProtecaoNoModelo.Resolver(ModeloDaSelecao.PropriedadeDaColuna(tabela, coluna));

    private static string[] Nomes(IReadOnlyList<IProperty> propriedades) => [.. propriedades.Select(static propriedade => propriedade.Name)];
}
