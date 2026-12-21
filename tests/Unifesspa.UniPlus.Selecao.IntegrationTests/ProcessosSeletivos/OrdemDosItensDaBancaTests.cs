namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class OrdemDosItensDaBancaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task ItensDaBanca_AposEditarOTextoDeUmItem_ContinuamNaOrdemGravada()
    {
        Guid id = await GravarItensReordenadosAsync();
        await using UniPlusDbContext db = fixture.CreateDbContext();
        await AbrirParaLeituraAsync(db);
        ProcessoSeletivo processo = await CenarioIdentidadeDasBancas.CarregarAsync(db, id);
        IdentidadeDaBanca banca = Banca(processo);
        (await PosicoesFisicasAsync(db, banca.Id)).Should().NotEqual([1, 2, 3],
            "a leitura precisa encontrar os itens fora da ordem das posições");
        ConferirOrdem(banca);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AlterarOutraParteDoProcesso_NaoMudaAOrdemDosItensDaBanca(bool cronograma)
    {
        Guid id = await GravarItensReordenadosAsync();
        await using UniPlusDbContext db = fixture.CreateDbContext();
        await AbrirParaLeituraAsync(db);
        ProcessoSeletivo processo = await CenarioIdentidadeDasBancas.CarregarAsync(db, id);
        (await PosicoesFisicasAsync(db, Banca(processo).Id)).Should().NotEqual([1, 2, 3]);
        AlterarOutraParte(processo, cronograma);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        ConferirOrdem(Banca(await CenarioIdentidadeDasBancas.CarregarAsync(db, id)));
    }

    private async Task<Guid> GravarItensReordenadosAsync()
    {
        ProcessoSeletivo processo = CenarioIdentidadeDasBancas.Novo();
        DeclararItens(processo, [Item("a", "Documento legível"), Item("b", "Dados conferem"), Item("c", "Assinatura presente")]);
        await using UniPlusDbContext db = fixture.CreateDbContext();
        db.ProcessosSeletivos.Add(processo);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        await using UniPlusDbContext edicao = fixture.CreateDbContext();
        await AbrirParaLeituraAsync(edicao);
        ProcessoSeletivo carregado = await CenarioIdentidadeDasBancas.CarregarAsync(edicao, processo.Id);
        DeclararItens(carregado, [Item("c", "Assinatura presente"), Item("a", "Documento legível atualizado"), Item("b", "Dados conferem")]);
        await edicao.SaveChangesAsync();
        return processo.Id;
    }

    private static void DeclararItens(ProcessoSeletivo processo, ItemDeConferencia[] itens)
    {
        ChaveLocal chave = processo.Etapas.Single().Bancas.Single().Chave;
        processo.DefinirEtapas([.. processo.Etapas], new([new ConferenciaDaBancaDeclarada(chave, null, itens)]))
            .IsSuccess.Should().BeTrue();
    }

    private static ItemDeConferencia Item(string chave, string texto) =>
        ItemDeConferencia.Criar(ChaveLocal.Criar(chave).Value!, texto, 1);

    private static IdentidadeDaBanca Banca(ProcessoSeletivo processo) =>
        processo.IdentidadesDasBancas.Single(b => b.Id == processo.Etapas.Single().Bancas.Single().Id);

    private static void AlterarOutraParte(ProcessoSeletivo processo, bool cronograma)
    {
        if (cronograma)
            processo.DefinirCronogramaFases([.. processo.CronogramaFases], [], new([])).IsSuccess.Should().BeTrue();
        else
            processo.DefinirEtapas([.. processo.Etapas], new([])).IsSuccess.Should().BeTrue();
    }

    private static void ConferirOrdem(IdentidadeDaBanca banca)
    {
        banca.ItensDeConferencia.Select(i => i.Chave.Valor).Should().Equal("c", "a", "b");
        banca.ItensDeConferencia.Select(i => i.Posicao).Should().Equal(1, 2, 3);
        banca.ItensDeConferencia.Single(i => i.Chave.Valor == "a").Texto.Should().Be("Documento legível atualizado");
    }

    private static async Task AbrirParaLeituraAsync(UniPlusDbContext db)
    {
        await db.Database.OpenConnectionAsync();
        // Fixa a leitura em sequência física para que o índice não esconda uma ordem incorreta.
        await db.Database.ExecuteSqlRawAsync("SET enable_indexscan = off; SET enable_bitmapscan = off;");
    }

    private static async Task<int[]> PosicoesFisicasAsync(UniPlusDbContext db, Guid banca)
    {
        await using NpgsqlCommand comando = new("SELECT posicao FROM selecao.itens_de_conferencia_da_banca WHERE banca_id = @banca ORDER BY ctid", (NpgsqlConnection)db.Database.GetDbConnection());
        comando.Parameters.AddWithValue("banca", banca);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        List<int> posicoes = [];
        while (await leitor.ReadAsync())
            posicoes.Add(leitor.GetInt32(0));
        return [.. posicoes];
    }
}
