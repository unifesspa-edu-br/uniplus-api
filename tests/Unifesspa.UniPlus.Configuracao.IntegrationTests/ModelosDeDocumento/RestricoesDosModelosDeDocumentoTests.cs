namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosDeDocumento;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using Npgsql;

using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

[Collection(ConfiguracaoDbCollection.Name)]
public sealed class RestricoesDosModelosDeDocumentoTests(ConfiguracaoDbFixture fixture)
{
    [Fact]
    public async Task Commit_DoisModelosAtivosDoMesmoTipo_RecusaExclusao()
    {
        await using UniPlusDbContext db = fixture.CreateDbContext("admin");
        Guid tipo = await db.TiposDocumento.Select(t => t.Id).FirstAsync();
        await using IDbContextTransaction tx = await db.Database.BeginTransactionAsync();
        await InserirModeloAsync(db, Guid.NewGuid(), tipo, "ATIVO");
        await InserirModeloAsync(db, Guid.NewGuid(), tipo, "ATIVO");
        Func<Task> commit = () => tx.CommitAsync();
        PostgresException ex = (await commit.Should().ThrowAsync<PostgresException>()).Which;
        ex.SqlState.Should().Be("23P01");
        ex.ConstraintName.Should().Be("ex_modelos_documento_ativo_por_tipo");
    }

    [Fact]
    public async Task TrocaDeAtivo_NaMesmaGravacao_AceitaEstadoFinal()
    {
        await using UniPlusDbContext db = fixture.CreateDbContext("admin");
        Guid anterior = Guid.NewGuid();
        Guid novo = Guid.NewGuid();
        await using IDbContextTransaction tx = await db.Database.BeginTransactionAsync();
        Guid tipo = TipoDocumentoDeTeste.Criar(db).Id;
        await db.SaveChangesAsync();
        await InserirModeloAsync(db, anterior, tipo, "ATIVO");
        await InserirModeloAsync(db, novo, tipo, "INATIVO");
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE configuracao.modelos_documento SET situacao = 'ATIVO' WHERE id = {novo}");
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE configuracao.modelos_documento SET situacao = 'INATIVO' WHERE id = {anterior}");
        await tx.CommitAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM configuracao.modelos_documento WHERE id = {anterior} OR id = {novo}");
        await db.TiposDocumento.Where(t => t.Id == tipo).ExecuteDeleteAsync();
    }

    [Fact]
    public async Task Arquivos_MesmoFormato_IndiceRecusaConfirmadoEEmVerificacaoMasAceitaPendente()
    {
        await using UniPlusDbContext db = fixture.CreateDbContext("admin");
        Guid tipo = await db.TiposDocumento.Select(t => t.Id).FirstAsync();
        Guid modelo = Guid.NewGuid();
        await using IDbContextTransaction tx = await db.Database.BeginTransactionAsync();
        await InserirModeloAsync(db, modelo, tipo, "INATIVO");
        await InserirArquivoAsync(db, modelo, "CONFIRMADO");
        await InserirArquivoAsync(db, modelo, "PENDENTE");
        Func<Task> inserir = () => InserirArquivoAsync(db, modelo, "EM_VERIFICACAO");
        PostgresException ex = (await inserir.Should().ThrowAsync<PostgresException>()).Which;
        ex.SqlState.Should().Be("23505");
        ex.ConstraintName.Should().Be("ux_arquivos_modelo_documento_formato_ocupado");
    }

    private static Task<int> InserirModeloAsync(UniPlusDbContext db, Guid id, Guid tipo, string situacao) =>
        db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO configuracao.modelos_documento (id, nome, tipo_documento_id, situacao, created_at) VALUES ({id}, {"Modelo"}, {tipo}, {situacao}, now())");

    private static Task<int> InserirArquivoAsync(UniPlusDbContext db, Guid modelo, string situacao) =>
        db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO configuracao.arquivos_modelo_documento (id, modelo_documento_id, formato, situacao, nome_arquivo, object_key, expira_em, created_at) VALUES ({Guid.NewGuid()}, {modelo}, {"PDF"}, {situacao}, {"a.pdf"}, {"chave"}, now(), now())");
}
