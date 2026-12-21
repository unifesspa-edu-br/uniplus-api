namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Collections.ObjectModel;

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
    private const string TextoDoItemAAtualizado = "Documento legível atualizado";
    private static readonly ReadOnlyDictionary<string, string> TextosDosItens = new(new Dictionary<string, string>
    {
        ["a"] = "Documento legível",
        ["b"] = "Dados conferem",
        ["c"] = "Assinatura presente",
        ["d"] = "Cópia completa",
        ["e"] = "Prazo válido",
        ["f"] = "Formulário preenchido",
    });
    private static readonly string[] ChavesNaOrdemInicial = ["a", "b", "c", "d", "e", "f"];
    private static readonly string[] ChavesNaNovaOrdem = ["d", "f", "b", "e", "a", "c"];

    [Fact]
    public async Task ItensDaBanca_AposEditarOTextoDeUmItem_ContinuamNaOrdemGravada()
    {
        Guid id = await GravarItensReordenadosAsync();
        await using UniPlusDbContext db = fixture.CreateDbContext();
        await AbrirParaLeituraAsync(db);
        ProcessoSeletivo processo = await CenarioIdentidadeDasBancas.CarregarAsync(db, id);
        IdentidadeDaBanca banca = Banca(processo);
        (await PosicoesFisicasAsync(db, banca.Id)).Should().NotEqual([1, 2, 3, 4, 5, 6],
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
        (await PosicoesFisicasAsync(db, Banca(processo).Id)).Should().NotEqual([1, 2, 3, 4, 5, 6],
            "a leitura precisa encontrar os itens fora da ordem das posições");
        AlterarOutraParte(processo, cronograma);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        ConferirOrdem(Banca(await CenarioIdentidadeDasBancas.CarregarAsync(db, id)));
    }

    private async Task<Guid> GravarItensReordenadosAsync()
    {
        ProcessoSeletivo processo = CenarioIdentidadeDasBancas.Novo();
        DeclararItens(processo, ChavesNaOrdemInicial.Select(chave => Item(chave, TextosDosItens[chave])).ToArray());
        await using UniPlusDbContext db = fixture.CreateDbContext();
        db.ProcessosSeletivos.Add(processo);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        await using UniPlusDbContext edicao = fixture.CreateDbContext();
        await AbrirParaLeituraAsync(edicao);
        ProcessoSeletivo carregado = await CenarioIdentidadeDasBancas.CarregarAsync(edicao, processo.Id);
        DeclararItens(carregado, ChavesNaNovaOrdem.Select(chave => Item(chave, TextoNaNovaOrdem(chave))).ToArray());
        await edicao.SaveChangesAsync();
        await ReorganizarItensFisicamenteAsync();
        return processo.Id;
    }

    // O PostgreSQL não garante a ordem física das linhas após uma atualização.
    // O CLUSTER reescreve a tabela na ordem do índice por chave, sempre diferente da ordem das posições.
    private async Task ReorganizarItensFisicamenteAsync()
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        await contexto.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS ix_teste_itens_banca_chave ON selecao.itens_de_conferencia_da_banca (chave_local)");
        await contexto.Database.ExecuteSqlRawAsync("CLUSTER selecao.itens_de_conferencia_da_banca USING ix_teste_itens_banca_chave");
    }

    private static void DeclararItens(ProcessoSeletivo processo, ItemDeConferencia[] itens)
    {
        ChaveLocal chave = processo.Etapas.Single().Bancas.Single().Chave;
        processo.DefinirEtapas([.. processo.Etapas], new([new ConferenciaDaBancaDeclarada(chave, null, itens)]))
            .IsSuccess.Should().BeTrue();
    }

    private static ItemDeConferencia Item(string chave, string texto) =>
        ItemDeConferencia.Criar(ChaveLocal.Criar(chave).Value!, texto, 1);

    private static string TextoNaNovaOrdem(string chave) =>
        chave == "a" ? TextoDoItemAAtualizado : TextosDosItens[chave];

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
        banca.ItensDeConferencia.Select(i => i.Chave.Valor).Should().Equal(ChavesNaNovaOrdem);
        banca.ItensDeConferencia.Select(i => i.Posicao).Should().Equal(1, 2, 3, 4, 5, 6);
        banca.ItensDeConferencia.Single(i => i.Chave.Valor == "a").Texto.Should().Be(TextoDoItemAAtualizado);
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
