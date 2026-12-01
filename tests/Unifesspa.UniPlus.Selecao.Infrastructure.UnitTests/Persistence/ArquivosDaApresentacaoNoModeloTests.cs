namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class ArquivosDaApresentacaoNoModeloTests
{
    [Theory]
    [InlineData("ApresentacaoId", ClassificacaoDeProtecao.Interno)]
    [InlineData("ApresentacaoDaAlteracaoId", ClassificacaoDeProtecao.Interno)]
    [InlineData("ExigenciaId", ClassificacaoDeProtecao.Interno)]
    [InlineData("RecursoId", ClassificacaoDeProtecao.Interno)]
    [InlineData("GrupoCodigo", ClassificacaoDeProtecao.Interno)]
    [InlineData("MembroId", ClassificacaoDeProtecao.Interno)]
    [InlineData("ApresentadoEm", ClassificacaoDeProtecao.Pessoal)]
    public void Coluna_DoArquivo_AceitaNuloETemProtecao(string nome, ClassificacaoDeProtecao protecao)
    {
        IProperty coluna = ModeloDaSelecao.Propriedade(typeof(ArquivoDaApresentacao), nome);
        coluna.IsNullable.Should().BeTrue();
        coluna.GetComment().Should().NotBeNullOrWhiteSpace();
        ClassificacaoDeProtecaoNoModelo.Resolver(coluna).Should().Be(protecao);
    }

    [Theory]
    [InlineData("PreenchimentoId", false)]
    [InlineData("RecursoId", true)]
    public void Coluna_DaApresentacao_TemProtecaoInterna(string nome, bool anulavel)
    {
        IProperty coluna = ModeloDaSelecao.Propriedade(typeof(ApresentacaoDeDocumento), nome);
        coluna.IsNullable.Should().Be(anulavel);
        coluna.GetComment().Should().NotBeNullOrWhiteSpace();
        ClassificacaoDeProtecaoNoModelo.Resolver(coluna).Should().Be(ClassificacaoDeProtecao.Interno);
    }

    [Theory]
    [InlineData(typeof(ArquivoDaApresentacao), typeof(ApresentacaoDaAlteracao), "fk_arquivos_da_apresentacao_apresentacoes_da_alteracao", "ApresentacaoDaAlteracaoId", DeleteBehavior.Cascade)]
    [InlineData(typeof(ApresentacaoDeDocumento), typeof(PreenchimentoDoFormularioRecord), "fk_apresentacoes_de_documento_preenchimentos_do_formulario", "PreenchimentoId", DeleteBehavior.NoAction)]
    public void Chave_Estrangeira_TemNomeColunaEExclusao(Type entidade, Type principal, string nome, string coluna, DeleteBehavior exclusao)
    {
        IForeignKey chave = ModeloDaSelecao.Entidade(entidade).GetForeignKeys().Single(f => f.PrincipalEntityType.ClrType == principal);
        chave.GetConstraintName().Should().Be(nome);
        chave.Properties.Select(p => p.Name).Should().Equal(coluna);
        chave.DeleteBehavior.Should().Be(exclusao);
    }

    [Theory]
    [InlineData("arquivos_da_apresentacao", "ix_arquivos_da_apresentacao_apresentacao_da_alteracao", "apresentacao_da_alteracao_id")]
    [InlineData("arquivos_da_apresentacao", "ix_arquivos_da_apresentacao_solto_exigencia", "inscricao_id,exigencia_id")]
    [InlineData("apresentacoes_de_documento", "ix_apresentacoes_de_documento_preenchimento", "preenchimento_id")]
    public void Indice_DeConsulta_TemColunas(string tabela, string nome, string colunas)
    {
        ArgumentNullException.ThrowIfNull(colunas);
        ModeloDaSelecao.Indice(tabela, nome).Colunas.Should().Equal(colunas.Split(','));
    }

    [Fact]
    public void Indice_DoArquivoSolto_FiltraAsApresentacoes() =>
        ModeloDaSelecao.Indice("arquivos_da_apresentacao", "ix_arquivos_da_apresentacao_solto_exigencia").Filtro
            .Should().Be("apresentacao_id IS NULL AND apresentacao_da_alteracao_id IS NULL");

    [Theory]
    [InlineData("ck_arquivos_da_apresentacao_documento_ou_solto", "(situacao IN ('SUBSTITUIDO', 'RETIRADO') AND apresentacao_id IS NULL AND apresentacao_da_alteracao_id IS NULL AND apresentado_em IS NOT NULL AND exigencia_id IS NOT NULL) OR (situacao NOT IN ('SUBSTITUIDO', 'RETIRADO') AND num_nonnulls(apresentacao_id, apresentacao_da_alteracao_id) = 1)")]
    [InlineData("ck_arquivos_da_apresentacao_copias_so_no_solto", "situacao IN ('SUBSTITUIDO', 'RETIRADO') OR num_nonnulls(exigencia_id, recurso_id, grupo_codigo, membro_id) = 0")]
    [InlineData("ck_arquivos_da_apresentacao_apresentado", "apresentado_em IS NULL OR (situacao IN ('VERIFICADO', 'SUBSTITUIDO', 'RETIRADO') AND apresentacao_da_alteracao_id IS NULL)")]
    public void Restricao_DoArquivo_TemExpressaoEsperada(string nome, string sql) =>
        ModeloDaSelecao.SqlDaRestricao(typeof(ArquivoDaApresentacao), nome).Should().Be(sql);
}
