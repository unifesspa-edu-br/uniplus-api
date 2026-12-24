namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class AgendaDasBancasNoModeloTests
{
    private const string Sessoes = "sessoes_da_banca";
    private const string Alteracoes = "alteracoes_da_sessao";
    private const string Participantes = "participantes_da_sessao";

    [Theory(DisplayName = "Uma primeira participação por avaliação, uma sucessora por participação e um número por alteração")]
    [InlineData(Participantes, "ux_participantes_da_sessao_primeira", "participacao_anterior_id IS NULL", "avaliacao_id")]
    [InlineData(Participantes, "ux_participantes_da_sessao_anterior", "participacao_anterior_id IS NOT NULL", "participacao_anterior_id", "avaliacao_id")]
    [InlineData(Alteracoes, "ux_alteracoes_da_sessao_sessao_numero", null, "sessao_id", "numero")]
    public void Indices_ImpedemARepeticao(string tabela, string nome, string? filtro, params string[] colunas)
    {
        IndiceDoModelo indice = ModeloDaSelecao.Indice(tabela, nome);

        (indice.Unico, indice.Filtro).Should().Be((true, filtro));
        indice.Colunas.Should().Equal(colunas);
    }

    [Theory]
    [InlineData(typeof(SessaoAgendada), "fk_sessoes_da_banca_versao", "VersaoConfiguracaoId", "ProcessoSeletivoId")]
    [InlineData(typeof(SessaoAgendada), "fk_sessoes_da_banca_banca", "BancaId", "ProcessoSeletivoId")]
    [InlineData(typeof(AlteracaoDaSessao), "fk_alteracoes_da_sessao_sessao", "SessaoId")]
    [InlineData(typeof(ParticipanteDaSessao), "fk_participantes_da_sessao_sessao", "SessaoId")]
    [InlineData(typeof(ParticipanteDaSessao), "fk_participantes_da_sessao_avaliacao", "AvaliacaoId")]
    [InlineData(typeof(ParticipanteDaSessao), "fk_participantes_da_sessao_anterior", "ParticipacaoAnteriorId", "AvaliacaoId")]
    public void Vinculos_NaoPermitemExcluirOReferido(Type entidade, string nome, params string[] propriedades)
    {
        IForeignKey vinculo = ModeloDaSelecao.Entidade(entidade).GetForeignKeys().Single(f => f.GetConstraintName() == nome);

        vinculo.Properties.Select(p => p.Name).Should().Equal(propriedades);
        vinculo.DeleteBehavior.Should().Be(DeleteBehavior.Restrict);
    }

    [Fact(DisplayName = "A gravação da sessão não toma a linha do processo, que a retificação bloqueia antes da banca")]
    public void Sessao_NaoTemVinculoDiretoComOProcesso() =>
        ModeloDaSelecao.Entidade(typeof(SessaoAgendada)).GetForeignKeys().Select(vinculo => vinculo.PrincipalEntityType.ClrType)
            .Should().NotContain(typeof(ProcessoSeletivo));

    [Theory]
    [InlineData(typeof(SessaoAgendada), "ck_sessoes_da_banca_periodo", "termina_em > inicia_em")]
    [InlineData(typeof(SessaoAgendada), "ck_sessoes_da_banca_acesso",
        "CASE forma WHEN 'PRESENCIAL' THEN num_nonnulls(link_da_entrevista_cifrado, link_da_discussao_cifrado) = 0 ELSE local IS NULL END")]
    [InlineData(typeof(SessaoAgendada), "ck_sessoes_da_banca_numeros", "versao_da_sessao >= 1 AND numero_do_aviso >= 1 AND numero_da_ultima_alteracao >= 0")]
    [InlineData(typeof(AlteracaoDaSessao), "ck_alteracoes_da_sessao_autoria", "num_nonnulls(alterada_por_emissor, alterada_por_conta_id) IN (0, 2)")]
    [InlineData(typeof(ParticipanteDaSessao), "ck_participantes_da_sessao_anterior", "participacao_anterior_id <> id")]
    public void Restricoes_RepetemNoBancoAsRegrasDaSessao(Type entidade, string nome, string sql) =>
        ModeloDaSelecao.SqlDaRestricao(entidade, nome).Should().Be(sql);

    [Theory]
    [InlineData(typeof(SessaoAgendada), Sessoes, "link_da_entrevista_cifrado", "ck_sessoes_da_banca_link_da_entrevista")]
    [InlineData(typeof(SessaoAgendada), Sessoes, "link_da_discussao_cifrado", "ck_sessoes_da_banca_link_da_discussao")]
    [InlineData(typeof(AlteracaoDaSessao), Alteracoes, "link_da_entrevista_anterior_cifrado", "ck_alteracoes_da_sessao_link_da_entrevista")]
    [InlineData(typeof(AlteracaoDaSessao), Alteracoes, "link_da_discussao_anterior_cifrado", "ck_alteracoes_da_sessao_link_da_discussao")]
    public void Links_FicamEmBytesComoDadoSensivelETamanhoLimitado(Type entidade, string tabela, string coluna, string restricao)
    {
        IProperty propriedade = ModeloDaSelecao.PropriedadeDaColuna(tabela, coluna);

        propriedade.GetColumnType().Should().Be("bytea");
        ClassificacaoDeProtecaoNoModelo.Resolver(propriedade).Should().Be(ClassificacaoDeProtecao.Sensivel);
        ModeloDaSelecao.SqlDaRestricao(entidade, restricao).Should().Be(RestricaoDoTextoCifrado.TamanhoDoLink(coluna));
    }

    [Theory(DisplayName = "A banca e a participação revelam a cota da pessoa; a data, o local e a autoria são dados pessoais")]
    [InlineData(Sessoes, "banca_id", ClassificacaoDeProtecao.Sensivel)]
    [InlineData(Participantes, "sessao_id", ClassificacaoDeProtecao.Sensivel)]
    [InlineData(Participantes, "avaliacao_id", ClassificacaoDeProtecao.Sensivel)]
    [InlineData(Sessoes, "inicia_em", ClassificacaoDeProtecao.Pessoal)]
    [InlineData(Sessoes, "local", ClassificacaoDeProtecao.Pessoal)]
    [InlineData(Sessoes, "agendada_por_conta_id", ClassificacaoDeProtecao.Pessoal)]
    [InlineData(Alteracoes, "local_anterior", ClassificacaoDeProtecao.Pessoal)]
    [InlineData(Participantes, "incluida_por_conta_id", ClassificacaoDeProtecao.Pessoal)]
    [InlineData(Sessoes, "versao_da_sessao", ClassificacaoDeProtecao.Interno)]
    public void Colunas_TemAClassificacaoDoQueRevelam(string tabela, string coluna, ClassificacaoDeProtecao classificacao) =>
        ClassificacaoDeProtecaoNoModelo.Resolver(ModeloDaSelecao.PropriedadeDaColuna(tabela, coluna)).Should().Be(classificacao);

    [Theory]
    [InlineData(typeof(SessaoAgendada), Sessoes, 19)]
    [InlineData(typeof(AlteracaoDaSessao), Alteracoes, 11)]
    [InlineData(typeof(ParticipanteDaSessao), Participantes, 7)]
    public void Tabelas_DescrevemTodasAsColunas(Type entidade, string tabela, int colunas) =>
        ModeloDaSelecao.Colunas(tabela).Where(coluna => coluna.Nome != "xmin").Should().HaveCount(colunas)
            .And.OnlyContain(coluna => !string.IsNullOrWhiteSpace(coluna.Comentario), ModeloDaSelecao.ComentarioDaTabela(entidade)!);

    [Fact]
    public void Sessao_ConfereAVersaoDaLinhaNaGravacao() =>
        ModeloDaSelecao.PropriedadeDaColuna(Sessoes, "xmin").IsConcurrencyToken.Should().BeTrue();
}
