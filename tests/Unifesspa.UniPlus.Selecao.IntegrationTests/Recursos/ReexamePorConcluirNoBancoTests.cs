namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos.ReexamePelaRotaDeTeste;

/// <summary>O que o julgamento pergunta ao reexame: quantos documentos o recurso da decisão recorrida tem por concluir.</summary>
[Collection(CascadingCollection.Name)]
public sealed class ReexamePorConcluirNoBancoTests(CascadingFixture fixture)
{
    [Fact]
    public async Task PorConcluir_DaDecisaoRecorrida_ContaAteABancaConcluirOReexame()
    {
        await using ParecerPelaRotaDeTeste parecer = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        CadastroParaParecer cadastro = await ComParecerAsync(parecer);
        RecursoComReenvio recurso = await RecursoComReenvioDeTeste.GravarAsync(fixture, parecer, cadastro);

        (await PorConcluirAsync(recurso)).Should().Equal(1);
        using HttpResponseMessage concluido = await ConcluirAsync(fixture, parecer, cadastro, recurso, parecer.Leitura.Pessoa.Conta);

        concluido.StatusCode.Should().Be(HttpStatusCode.Created, await concluido.Content.ReadAsStringAsync());
        (await PorConcluirAsync(recurso)).Should().BeEmpty();
    }

    private async Task<int[]> PorConcluirAsync(RecursoComReenvio recurso)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        MonolitoDbContext banco = escopo.ServiceProvider.GetRequiredService<MonolitoDbContext>();
        Guid[] decisoes = await banco.DecisoesRecorridas.Where(decisao => decisao.RecursoId == recurso.RecursoId)
            .Select(static decisao => decisao.Id).ToArrayAsync();
        IReadOnlyDictionary<Guid, int> porConcluir = await escopo.ServiceProvider.GetRequiredService<IReexamesDosRecursos>()
            .ContarPorConcluirAsync(decisoes, DateTimeOffset.UtcNow);

        return [.. porConcluir.Values];
    }
}
