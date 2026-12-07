namespace Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosAPublicar;

using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class PublicacaoDoRascunhoAposRemocaoTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Publicar_DocumentoDoEditalRemovido_RecusaSemPublicar()
    {
        const string pessoa = "pessoa.publicacao.documento.removido";
        await using CenarioDaPublicacaoDoRascunho cenario = new(fixture);
        await cenario.ConcederConfigurarEPublicarAsync(pessoa, UnidadesDeTeste.Ceps.OrigemId);
        CenarioDaPublicacaoDoRascunho.RascunhoPronto rascunho = await cenario.CriarRascunhoCompletoAsync(pessoa);
        using HttpResponseMessage remocao = await ApoioDaRemocaoDeDocumento.RemoverAsync(cenario.Cliente, pessoa, rascunho.Id, rascunho.DocumentoDoEditalId);
        remocao.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using HttpResponseMessage resposta = await cenario.PublicarAsync(pessoa, rascunho);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("uniplus.selecao.processo_seletivo.documento_nao_encontrado");
        (await cenario.ContarAsync(rascunho.Id)).Should().Be(new CenarioDaPublicacaoDoRascunho.ContagemDaPublicacao(0, 0, 0, 0, 1));
    }
    [Fact]
    public async Task Publicar_AnexoRemovido_PublicaOsDemaisNaOrdem()
    {
        const string pessoa = "pessoa.publicacao.anexo.removido";
        await using CenarioDaPublicacaoDoRascunho cenario = new(fixture);
        await cenario.ConcederConfigurarEPublicarAsync(pessoa, UnidadesDeTeste.Ceps.OrigemId);
        CenarioDaPublicacaoDoRascunho.RascunhoPronto rascunho = await cenario.CriarRascunhoCompletoAsync(pessoa);
        Guid[] anexos = await SemearAnexosAsync(rascunho.Id);
        using HttpResponseMessage remocao = await ApoioDaRemocaoDeDocumento.RemoverAsync(cenario.Cliente, pessoa, rascunho.Id, anexos[1]);
        remocao.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using HttpResponseMessage resposta = await cenario.PublicarAsync(pessoa, rascunho);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        await ConferirAnexosAsync(rascunho.Id, anexos);
    }

    private async Task<Guid[]> SemearAnexosAsync(Guid id)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DocumentoAPublicar[] anexos = [CriarAnexo(id, 0, "Primeiro"), CriarAnexo(id, 1, "Removido"), CriarAnexo(id, 2, "Último")];
        db.DocumentosAPublicar.AddRange(anexos);
        await db.SaveChangesAsync();
        return [.. anexos.Select(a => a.Id)];
    }

    private static DocumentoAPublicar CriarAnexo(Guid id, int ordem, string nome)
    {
        DocumentoAPublicar documento = EnviosPendentesDeTeste.Documento(id, finalidade: FinalidadeDoDocumento.AnexoDoEdital);
        new DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, new string('a', 64), TimeProvider.System).IsSuccess.Should().BeTrue();
        documento.DefinirApresentacaoNoEdital(ordem, nome);
        return documento;
    }

    private async Task ConferirAnexosAsync(Guid id, Guid[] anexos)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        AtoDoProcesso ato = await db.AtosDoProcesso.AsNoTracking().Include(a => a.Anexos).SingleAsync(a => a.ProcessoSeletivoId == id);
        ato.Anexos.OrderBy(a => a.Ordem).Select(a => (a.DocumentoAPublicarId, a.NomeDeExibicao))
            .Should().Equal((anexos[0], "Primeiro.pdf"), (anexos[2], "Último.pdf"));
    }
}
