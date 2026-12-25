namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Readers;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Regras.Entradas;

public sealed class ListaDeConferenciaReaderTests
{
    [Fact(DisplayName = "A lista ativa vem com os itens na ordem declarada e diz quais têm condição")]
    public async Task ObterAtivaPorId_ListaAtiva()
    {
        using MonolitoDbContext contexto = NovoContexto();
        ListaDeConferencia lista = Lista(
            new("renda", "A renda foi comprovada.", [[new CondicaoPrecondicaoInput("COMPROVA_RENDA", "IGUAL", JsonSerializer.SerializeToElement("SIM"))]]),
            new("identidade", "O documento identifica a pessoa."));
        await Gravar(contexto, lista);

        ListaDeConferenciaView? lida = await new ListaDeConferenciaReader(contexto).ObterAtivaPorIdAsync(lista.Id);

        (lida!.Id, lida.Codigo, lida.Nome).Should().Be((lista.Id, "ANALISE_DOCUMENTAL", "Análise documental"));
        lida.Itens.Should().Equal(
            new ItemDaListaDeConferenciaView("renda", "A renda foi comprovada.", true),
            new ItemDaListaDeConferenciaView("identidade", "O documento identifica a pessoa.", false));
    }

    [Fact(DisplayName = "A lista desativada não é devolvida")]
    public async Task ObterAtivaPorId_ListaDesativada()
    {
        using MonolitoDbContext contexto = NovoContexto();
        ListaDeConferencia lista = Lista(new ItemDaListaDeclarado("identidade", "O documento identifica a pessoa."));
        lista.Desativar().IsSuccess.Should().BeTrue();
        await Gravar(contexto, lista);

        (await new ListaDeConferenciaReader(contexto).ObterAtivaPorIdAsync(lista.Id)).Should().BeNull();
    }

    [Fact(DisplayName = "A lista que não existe não é devolvida")]
    public async Task ObterAtivaPorId_ListaInexistente()
    {
        using MonolitoDbContext contexto = NovoContexto();
        await Gravar(contexto, Lista(new ItemDaListaDeclarado("identidade", "O documento identifica a pessoa.")));

        (await new ListaDeConferenciaReader(contexto).ObterAtivaPorIdAsync(Guid.CreateVersion7())).Should().BeNull();
    }

    private static MonolitoDbContext NovoContexto() =>
        new(new DbContextOptionsBuilder<MonolitoDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static ListaDeConferencia Lista(params ItemDaListaDeclarado[] itens) =>
        ListaDeConferencia.Criar("ANALISE_DOCUMENTAL", "Análise documental", null, itens).Value!;

    private static async Task Gravar(MonolitoDbContext contexto, ListaDeConferencia lista)
    {
        contexto.ListasDeConferencia.Add(lista);
        await contexto.SaveChangesAsync();
        contexto.ChangeTracker.Clear();
    }
}
