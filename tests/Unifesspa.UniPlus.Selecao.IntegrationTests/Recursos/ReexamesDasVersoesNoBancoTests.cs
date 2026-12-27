namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos.ReexamePelaRotaDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class ReexamesDasVersoesNoBancoTests(CascadingFixture fixture)
{
    [Fact]
    public async Task ListarDasVersoesAsync_ComDuasBancasEResultadosDeOutraVersao_RetornaSomenteAsVersoesPedidas()
    {
        await using ParecerPelaRotaDeTeste primeira = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        await using ParecerPelaRotaDeTeste segunda = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        RecursoComReenvio primeiro = await CriarConcluidoAsync(primeira);
        RecursoComReenvio outro = await CriarConcluidoAsync(primeira);
        RecursoComReenvio segundo = await CriarConcluidoAsync(segunda);
        await ConferirLeituraAsync(primeiro, segundo, outro);
    }

    private async Task<RecursoComReenvio> CriarConcluidoAsync(ParecerPelaRotaDeTeste parecer)
    {
        CadastroParaParecer cadastro = await ComParecerAsync(parecer);
        RecursoComReenvio recurso = await RecursoComReenvioDeTeste.GravarAsync(fixture, parecer, cadastro);
        using HttpResponseMessage resposta = await ConcluirAsync(fixture, parecer, cadastro, recurso, parecer.Leitura.Pessoa.Conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        return recurso;
    }

    private async Task ConferirLeituraAsync(RecursoComReenvio primeiro, RecursoComReenvio segundo, RecursoComReenvio outro)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        MonolitoDbContext banco = escopo.ServiceProvider.GetRequiredService<MonolitoDbContext>();
        Guid[] recursos = [primeiro.RecursoId, segundo.RecursoId, outro.RecursoId];
        var versoes = await banco.Set<VersaoDoRecurso>().AsNoTracking().Where(versao => recursos.Contains(versao.RecursoId))
            .Select(static versao => new { versao.Id, versao.RecursoId }).ToDictionaryAsync(static versao => versao.RecursoId);
        Guid[] pedidas = [versoes[primeiro.RecursoId].Id, versoes[segundo.RecursoId].Id];
        ReexamesDasVersoes lidos = await escopo.ServiceProvider.GetRequiredService<IReexamesDosRecursos>().ListarDasVersoesAsync(pedidas);
        ConferirResultados(lidos, pedidas, [primeiro.ArquivoId, segundo.ArquivoId]);
        banco.ChangeTracker.Entries().Should().BeEmpty();
    }

    private static void ConferirResultados(ReexamesDasVersoes lidos, Guid[] pedidas, Guid[] arquivos)
    {
        lidos.Arquivos.Select(static arquivo => arquivo.Arquivo.Id).Should().BeEquivalentTo(arquivos);
        lidos.Conclusoes.Select(static conclusao => conclusao.VersaoDoRecursoId).Should().BeEquivalentTo(pedidas);
        lidos.Arquivos.Select(static arquivo => arquivo.Documento.BancaId).Distinct().Should().HaveCount(2);
        lidos.Arquivos.Select(static arquivo => (arquivo.Documento.VersaoDoRecursoId, arquivo.Documento.ExigenciaId,
            arquivo.Documento.OcorrenciaId, arquivo.Documento.BancaId)).Should().BeEquivalentTo(
                lidos.Conclusoes.Select(static conclusao => (conclusao.VersaoDoRecursoId, conclusao.ExigenciaId,
                    conclusao.OcorrenciaId, conclusao.BancaId)));
    }
}
