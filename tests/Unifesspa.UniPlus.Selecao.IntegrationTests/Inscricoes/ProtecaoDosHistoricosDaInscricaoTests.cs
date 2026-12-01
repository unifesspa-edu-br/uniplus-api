namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
[Trait("Category", "Integration")]
public sealed class ProtecaoDosHistoricosDaInscricaoTests(InscricaoDbFixture fixture)
{
    [Theory]
    [InlineData("selecao.historicos_das_respostas", "UPDATE", "SET dado_codigo = dado_codigo WHERE id = @id")]
    [InlineData("selecao.historicos_dos_documentos", "UPDATE", "SET nome_do_documento = nome_do_documento WHERE id = @id")]
    [InlineData("selecao.historicos_das_respostas", "TRUNCATE", "")]
    [InlineData("selecao.historicos_dos_documentos", "TRUNCATE", "")]
    [InlineData("selecao.historicos_das_respostas", "DELETE FROM", "WHERE id = @id")]
    [InlineData("selecao.historicos_dos_documentos", "DELETE FROM", "WHERE id = @id")]
    public async Task ProtegerHistoricos_OperacaoProibida_RecusaNoBanco(string tabela, string operacao, string complemento)
    {
        ArgumentNullException.ThrowIfNull(tabela);
        string sql = $"{operacao} {tabela} {complemento}";
        Guid id = Guid.CreateVersion7();
        await SemearAsync(id);
        await ConferirRecusaAsync(tabela, operacao, sql, id);
        await using UniPlusDbContext leitura = fixture.CreateDbContext();
        (await leitura.Set<HistoricoDaResposta>().AnyAsync(h => h.Id == id)).Should().BeTrue();
        (await leitura.Set<HistoricoDoDocumento>().AnyAsync(h => h.Id == id)).Should().BeTrue();
    }

    private async Task ConferirRecusaAsync(string tabela, string operacao, string sql, Guid id)
    {
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        if (operacao == "DELETE FROM")
            await ConferirPermissaoDeExcluirAsync(conexao, tabela);
        await using NpgsqlCommand comando = new(sql, conexao);
        comando.Parameters.AddWithValue("id", id);
        Func<Task> executar = async () => await comando.ExecuteNonQueryAsync();
        PostgresException recusa = (await executar.Should().ThrowAsync<PostgresException>()).Which;
        recusa.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        recusa.SchemaName.Should().Be("selecao");
    }

    private static async Task ConferirPermissaoDeExcluirAsync(NpgsqlConnection conexao, string tabela)
    {
        await using NpgsqlCommand permissao = new("SELECT has_table_privilege(current_user, @tabela, 'DELETE')", conexao);
        permissao.Parameters.AddWithValue("tabela", tabela);
        (await permissao.ExecuteScalarAsync()).Should().Be(true);
    }

    private async Task SemearAsync(Guid id)
    {
        Guid inscricao = Guid.CreateVersion7();
        Guid preenchimento = Guid.CreateVersion7();
        DateTimeOffset instante = CenarioDoEncerramentoDoPrazo.Fim;
        await using UniPlusDbContext db = fixture.CreateDbContext();
        db.Set<HistoricoDaResposta>().Add(Resposta(id, inscricao, preenchimento, instante));
        db.Set<HistoricoDoDocumento>().Add(Documento(id, inscricao, preenchimento, instante));
        await db.SaveChangesAsync();
    }
    private static HistoricoDaResposta Resposta(Guid id, Guid inscricao, Guid preenchimento, DateTimeOffset instante) => new()
    {
        Id = id,
        InscricaoId = inscricao,
        PreenchimentoId = preenchimento,
        FaseChave = "INSCRICAO",
        Autoria = AutoriaDoHistorico.Sistema,
        RegistradoEm = instante,
        DadoCodigo = "DADO",
        Operacao = OperacaoDoHistoricoDaResposta.Removido,
        Origem = OrigemDaResposta.Informada,
        Tipo = TipoDoValorDeResposta.Texto,
    };

    private static HistoricoDoDocumento Documento(Guid id, Guid inscricao, Guid preenchimento, DateTimeOffset instante) => new()
    {
        Id = id,
        InscricaoId = inscricao,
        PreenchimentoId = preenchimento,
        FaseChave = "INSCRICAO",
        Autoria = AutoriaDoHistorico.Sistema,
        RegistradoEm = instante,
        TipoDocumentoCodigo = "LAUDO",
        NomeDoDocumento = "Laudo",
        Formato = FormatoPermitido.Pdf,
        Operacao = OperacaoDoHistoricoDoDocumento.Removido,
    };
}
