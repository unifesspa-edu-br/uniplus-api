namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ListasDeConferencia;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Entradas;

[Collection(ConfiguracaoDbCollection.Name)]
public sealed class ListaDeConferenciaPersistenceTests(ConfiguracaoDbFixture fixture)
{
    [Fact]
    public async Task Atualizar_ReordenaEReconciliaPorChave_ConservaIdentificadores()
    {
        ListaDeConferencia criada = Nova();
        await GravarAsync(criada);
        await using UniPlusDbContext contexto = fixture.CreateDbContext("admin-a");
        ListaDeConferencia lista = await contexto.ListasDeConferencia.SingleAsync(l => l.Id == criada.Id);
        ItemDaListaDeConferencia primeiro = lista.Itens.Single(i => i.Chave.Valor == "a");
        Guid itemId = primeiro.Id;
        Guid comparacaoId = primeiro.Condicoes.Single().Id;
        lista.Atualizar("Editada", null, [new("b", "B", []), Condicionado("a", "SP")]).IsSuccess.Should().BeTrue();
        await contexto.SaveChangesAsync();
        ListaDeConferencia lida = await LerAsync(criada.Id);
        lida.Itens.Select(i => i.Chave.Valor).Should().Equal("b", "a");
        ConferirIdentidade(lida, itemId, comparacaoId);
    }

    [Fact]
    public async Task Gravar_TresEstadosDeCondicoes_RecarregaIntegralmente()
    {
        ListaDeConferencia lista = ListaDeConferencia.Criar(Codigo(), "Lista", null,
            [new("a", "A"), new("b", "B", []), ComAlternativas()]).Value!;
        await GravarAsync(lista);
        ListaDeConferencia lida = await LerAsync(lista.Id);
        ItemDaListaDeConferencia[] itens = [.. lida.Itens];
        itens.Select(i => i.Chave.Valor).Should().Equal("a", "b", "c");
        itens[0].Predicado.Should().BeNull();
        itens[1].Predicado!.Clausulas.Should().BeEmpty();
        itens[2].Predicado!.Clausulas.Should().HaveCount(2);
        itens[2].Predicado!.Clausulas[0].Condicoes[0].Valor[0].GetString().Should().Be("PA");
    }

    [Fact]
    public async Task Gravar_EntradaReordenada_RecarregaColecoesNaOrdemDeclarada()
    {
        ListaDeConferencia lista = ListaDeConferencia.Criar(Codigo(), "Lista", null,
            [new("b", "B"), ComAlternativas()]).Value!;
        lista.Atualizar("Lista", null, [ComAlternativas(), new("b", "B")]).IsSuccess.Should().BeTrue();
        await GravarAsync(lista);
        ListaDeConferencia lida = await LerAsync(lista.Id);
        lida.Itens.Select(static item => item.Chave.Valor).Should().Equal("c", "b");
        ItemDaListaDeConferencia item = lida.Itens.First();
        item.Condicoes.Select(static condicao => (condicao.Alternativa, condicao.Posicao)).Should().Equal((1, 1), (1, 2), (2, 1));
        item.Condicoes.First().Valores.Select(static valor => valor.Texto).Should().Equal("PA", "SP");
        item.Condicoes.First().Valores.Select(static valor => valor.Posicao).Should().Equal(1, 2);
    }

    [Fact]
    public async Task Gravar_FalhaNaTransacao_NaoPersisteListaParcial()
    {
        ListaDeConferencia lista = Nova();
        FalhaNaInsercaoDasCondicoes falha = new();
        await using UniPlusDbContext contexto = falha.CriarContexto(fixture);
        ListaDeConferenciaRepository repositorio = new(contexto);
        await repositorio.AdicionarAsync(lista, CancellationToken.None);
        Func<Task> gravar = async () => await contexto.SalvarAlteracoesAsync(CancellationToken.None);
        (await gravar.Should().ThrowAsync<DbUpdateException>()).Which.InnerException.Should()
            .BeOfType<InvalidOperationException>().Which.Message.Should().Be(FalhaNaInsercaoDasCondicoes.Mensagem);
        falha.ListaInserida.Should().BeTrue();
        falha.ItemInserido.Should().BeTrue();
        await using UniPlusDbContext leitura = fixture.CreateDbContext(null);
        (await leitura.ListasDeConferencia.AnyAsync(l => l.Id == lista.Id)).Should().BeFalse();
        int quantidade = await leitura.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM configuracao.itens_da_lista_de_conferencia WHERE lista_id = {lista.Id}").SingleAsync();
        quantidade.Should().Be(0);
    }

    private static void ConferirIdentidade(ListaDeConferencia lista, Guid itemId, Guid comparacaoId)
    {
        ItemDaListaDeConferencia mantido = lista.Itens.Single(i => i.Chave.Valor == "a");
        mantido.Id.Should().Be(itemId);
        mantido.Condicoes.Single().Id.Should().Be(comparacaoId);
        mantido.Predicado!.Clausulas[0].Condicoes[0].Valor[0].GetString().Should().Be("SP");
    }

    private static ListaDeConferencia Nova() => ListaDeConferencia.Criar(Codigo(), "Lista", null,
        [Condicionado("a", "PA"), new("b", "B", [])]).Value!;
    private static string Codigo() => $"LISTA_{Guid.NewGuid():N}".ToUpperInvariant();
    private static ItemDaListaDeclarado ComAlternativas() => new("c", "C", [
        [new("UF", "ALGUM_DE", JsonSerializer.SerializeToElement(new[] { "PA", "SP" })),
         new("IDADE", "IGUAL", JsonSerializer.SerializeToElement(18))],
        [new("QUILOMBOLA", "IGUAL", JsonSerializer.SerializeToElement(true))]]);
    private static ItemDaListaDeclarado Condicionado(string chave, string uf) =>
        new(chave, "Texto", [[new CondicaoPrecondicaoInput("UF", "ALGUM_DE", JsonSerializer.SerializeToElement(new[] { uf, "SP" }))]]);
    private async Task GravarAsync(ListaDeConferencia lista)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext("admin-a");
        contexto.ListasDeConferencia.Add(lista);
        await contexto.SaveChangesAsync();
    }
    private async Task<ListaDeConferencia> LerAsync(Guid id)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext(null);
        return await contexto.ListasDeConferencia.SingleAsync(l => l.Id == id);
    }
}
