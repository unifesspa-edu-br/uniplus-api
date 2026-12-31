namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class CadastroDasBancasNoModeloTests
{
    [Theory(DisplayName = "Toda coluna é descrita, e só pode faltar o que a unidade ou o momento não exige")]
    [InlineData(typeof(CadastroDaBanca), "cadastros_das_bancas",
        "nome", "local", "cadastrada_em", "encerrada_em", "encerrada_por_emissor", "encerrada_por_conta_id", "updated_at")]
    [InlineData(typeof(PeriodoDeTrabalhoDaBanca), "periodos_de_trabalho_da_banca", "numero_da_chamada")]
    [InlineData(typeof(DefinicaoDosParametrosDaEntrevista), "parametros_da_entrevista",
        "tolerancia_de_atraso_da_pessoa_candidata_em_minutos", "tolerancia_de_atraso_da_banca_em_minutos",
        "antecedencia_minima_de_aviso_em_horas", "discussao_gravada", "definida_por_nome")]
    [InlineData(typeof(AlteracaoDaBanca), "alteracoes_da_banca", "valor_anterior", "valor_novo", "feita_por_nome")]
    public void Modelo_ColunasDescritasEObrigatorias(Type entidade, string tabela, params string[] anulaveis) =>
        ComentariosDoModeloTests.ConferirTabelaEColunas(entidade, tabela).Where(static coluna => coluna.Anulavel)
            .Select(static coluna => coluna.Nome).Should().BeEquivalentTo(anulaveis);

    [Theory(DisplayName = "O cadastro e os parâmetros da entrevista pertencem a uma banca do mesmo processo, que não se apaga")]
    [InlineData(typeof(CadastroDaBanca), "fk_cadastros_das_bancas_banca", "id")]
    [InlineData(typeof(DefinicaoDosParametrosDaEntrevista), "fk_parametros_da_entrevista_banca", "banca_id")]
    public void Modelo_VinculaABancaDoProcesso(Type entidade, string restricao, string coluna)
    {
        IForeignKey vinculo = ModeloDaSelecao.Entidade(entidade).GetForeignKeys().Should().ContainSingle().Which;

        vinculo.PrincipalEntityType.ClrType.Should().Be<IdentidadeDaBanca>();
        vinculo.Properties.Select(static propriedade => propriedade.GetColumnName()).Should().Equal(coluna, "processo_seletivo_id");
        vinculo.GetConstraintName().Should().Be(restricao);
        vinculo.DeleteBehavior.Should().Be(DeleteBehavior.Restrict);
    }

    [Fact(DisplayName = "A banca cadastrada tem a origem no mesmo processo e no mesmo lugar")]
    public void Modelo_OrigemNoMesmoProcessoELugar()
    {
        IForeignKey vinculo = ModeloDaSelecao.Entidade(typeof(IdentidadeDaBanca)).GetForeignKeys()
            .Single(static chave => chave.PrincipalEntityType.ClrType == typeof(IdentidadeDaBanca));

        vinculo.Properties.Select(static propriedade => propriedade.GetColumnName()).Should().Equal("banca_de_origem_id", "processo_seletivo_id", "lugar");
        vinculo.PrincipalKey.GetName().Should().Be("uq_bancas_id_processo_lugar");
        vinculo.GetConstraintName().Should().Be("fk_bancas_banca_de_origem");
        vinculo.IsRequired.Should().BeFalse();
        vinculo.DeleteBehavior.Should().Be(DeleteBehavior.Restrict);
    }

    [Fact(DisplayName = "Os cadastros de um processo se acham por um índice do processo")]
    public void Modelo_IndiceDosCadastrosDoProcesso()
    {
        IndiceDoModelo indice = ModeloDaSelecao.Indice("cadastros_das_bancas", "ix_cadastros_das_bancas_processo");

        indice.Colunas.Should().Equal("processo_seletivo_id");
    }

    [Fact(DisplayName = "Cada análise tem uma só definição de parâmetros de cada número")]
    public void Modelo_NumeroUnicoPorAnalise()
    {
        IndiceDoModelo indice = ModeloDaSelecao.Indice("parametros_da_entrevista", "ux_parametros_da_entrevista_banca_numero");

        indice.Unico.Should().BeTrue();
        indice.Colunas.Should().Equal("banca_id", "numero");
    }

    [Theory(DisplayName = "O banco confere os dados do cadastro")]
    [InlineData(typeof(IdentidadeDaBanca), "ck_bancas_banca_de_origem", "banca_de_origem_id <> id")]
    [InlineData(typeof(CadastroDaBanca), "ck_cadastros_das_bancas_nome", "btrim(nome) <> ''")]
    [InlineData(typeof(CadastroDaBanca), "ck_cadastros_das_bancas_sem_nome", "nome IS NOT NULL OR (cadastrada_em IS NULL AND encerrada_em IS NOT NULL)")]
    [InlineData(typeof(PeriodoDeTrabalhoDaBanca), "ck_periodos_de_trabalho_da_banca_termino", "termina_em > inicia_em")]
    [InlineData(typeof(PeriodoDeTrabalhoDaBanca), "ck_periodos_de_trabalho_da_banca_chamada", "numero_da_chamada >= 1")]
    [InlineData(typeof(DefinicaoDosParametrosDaEntrevista), "ck_parametros_da_entrevista_duracao", "duracao_em_minutos >= 1")]
    [InlineData(typeof(DefinicaoDosParametrosDaEntrevista), "ck_parametros_da_entrevista_tolerancia_da_pessoa_candidata",
        "tolerancia_de_atraso_da_pessoa_candidata_em_minutos >= 0")]
    [InlineData(typeof(DefinicaoDosParametrosDaEntrevista), "ck_parametros_da_entrevista_tolerancia_da_banca",
        "tolerancia_de_atraso_da_banca_em_minutos >= 0")]
    [InlineData(typeof(DefinicaoDosParametrosDaEntrevista), "ck_parametros_da_entrevista_antecedencia",
        "antecedencia_minima_de_aviso_em_horas >= 0")]
    [InlineData(typeof(AlteracaoDaBanca), "ck_alteracoes_da_banca_dado", "dado IN ('NOME', 'LOCAL', 'PERIODOS_DE_TRABALHO')")]
    public void Modelo_Restricoes(Type entidade, string restricao, string sql) =>
        ModeloDaSelecao.SqlDaRestricao(entidade, restricao).Should().Be(sql);

    [Theory(DisplayName = "Quem encerrou, definiu ou mudou é dado pessoal")]
    [InlineData(typeof(CadastroDaBanca), nameof(CadastroDaBanca.EncerradaPorEmissor))]
    [InlineData(typeof(CadastroDaBanca), nameof(CadastroDaBanca.EncerradaPorContaId))]
    [InlineData(typeof(DefinicaoDosParametrosDaEntrevista), nameof(DefinicaoDosParametrosDaEntrevista.DefinidaPorEmissor))]
    [InlineData(typeof(DefinicaoDosParametrosDaEntrevista), nameof(DefinicaoDosParametrosDaEntrevista.DefinidaPorContaId))]
    [InlineData(typeof(DefinicaoDosParametrosDaEntrevista), nameof(DefinicaoDosParametrosDaEntrevista.DefinidaPorNome))]
    [InlineData(typeof(AlteracaoDaBanca), nameof(AlteracaoDaBanca.FeitaPorEmissor))]
    [InlineData(typeof(AlteracaoDaBanca), nameof(AlteracaoDaBanca.FeitaPorContaId))]
    [InlineData(typeof(AlteracaoDaBanca), nameof(AlteracaoDaBanca.FeitaPorNome))]
    public void Modelo_AutoriaEhPessoal(Type entidade, string propriedade) =>
        ClassificacaoDeProtecaoNoModelo.Resolver(ModeloDaSelecao.Propriedade(entidade, propriedade)).Should().Be(ClassificacaoDeProtecao.Pessoal);

    [Theory(DisplayName = "O nome, o local e o valor mudado são de uso interno")]
    [InlineData(typeof(CadastroDaBanca), nameof(CadastroDaBanca.Nome))]
    [InlineData(typeof(CadastroDaBanca), nameof(CadastroDaBanca.Local))]
    [InlineData(typeof(AlteracaoDaBanca), nameof(AlteracaoDaBanca.ValorNovo))]
    public void Modelo_DadosDaBancaSaoInternos(Type entidade, string propriedade) =>
        ClassificacaoDeProtecaoNoModelo.Resolver(ModeloDaSelecao.Propriedade(entidade, propriedade)).Should().Be(ClassificacaoDeProtecao.Interno);
}
