namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PublicacaoPeloEndpointDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RegistroPelaPortaDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class CorrecaoDaDivulgacaoPersistidaTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "A errata é gravada na divulgação do ato corrigido")]
    public async Task PublicarErrata_ReleDivulgacao_ContemCorrecaoNoAtoOriginal()
    {
        CascadingApiFactory api = fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        using HttpClient client = api.CreateClient();
        (Guid processoId, _) = await PublicarAtoAvulsoEndpointTests.PublicarEditalAsync(api, client);
        Guid aviso = await PublicarAsync(api, client, processoId, null);
        Guid errata = await PublicarAsync(api, client, processoId, aviso);
        CertameDivulgado divulgado = await LerDivulgacaoAsync(api, processoId);
        divulgado.AtosDivulgados.Single(a => a.AtoId == aviso).CorrigidaPor.Should()
            .Be(new CorrecaoDoAto(errata, "Aviso", "5/2026", NaturezaDaCorrecao.Errata));
        divulgado.AtosDivulgados.Single(a => a.AtoId == errata).CorrigidaPor.Should().BeNull();
    }

    [Fact(DisplayName = "A recusa do registro central não deixa correção na divulgação")]
    public async Task Retificar_RegistroCentralRecusa_DivulgacaoSemCorrecao()
    {
        CascadingApiFactory api = fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        using HttpClient client = api.CreateClient();
        (Guid processoId, Guid documento) = await SemearProcessoAsync(api, $"recusa-correcao-{Guid.CreateVersion7()}");
        using HttpResponseMessage publicacao = await PublicacaoPeloEndpointDeTeste.PublicarAsync(client, processoId, documento);
        publicacao.StatusCode.Should().Be(HttpStatusCode.NoContent);
        Guid abertura = await ObterAtoIdAsync(api, processoId);
        await RegistrarRetificacaoPorOutroCaminhoAsync(api, processoId, abertura);
        using HttpResponseMessage resposta = await RetificarAsync(client, processoId, await SemearDocumentoConfirmadoAsync(api, processoId));
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        CertameDivulgado divulgado = await LerDivulgacaoAsync(api, processoId);
        divulgado.AtosDivulgados.Should().ContainSingle().Which.CorrigidaPor.Should().BeNull();
    }

    private static async Task<CertameDivulgado> LerDivulgacaoAsync(CascadingApiFactory api, Guid processoId)
    {
        await using AsyncServiceScope escopo = api.Services.CreateAsyncScope();
        CertameDivulgado? divulgado = await escopo.ServiceProvider.GetRequiredService<ICertameDivulgadoRepository>()
            .ObterParaLeituraAsync(processoId, CancellationToken.None);
        divulgado.Should().NotBeNull();
        return divulgado!;
    }

    private static Task RegistrarRetificacaoPorOutroCaminhoAsync(CascadingApiFactory api, Guid processoId, Guid abertura) =>
        RegistrarEGravarAsync(api, AtoDoProcesso(processoId, DadosDoAtoDeTeste.TipoRetificacao, "333/2026", new AtributosDoTipoAto(true, false, false, null)) with
        {
            Retificacao = new RetificacaoDoAto(abertura, "Correção registrada por outro caminho"),
            Vinculos = [],
        });

    private static async Task<Guid> PublicarAsync(CascadingApiFactory api, HttpClient client, Guid processoId, Guid? corrigido)
    {
        Guid documento = await PublicarAtoAvulsoEndpointTests.SemearDocumentoAsync(api, processoId, TiposDeMidiaDeArquivo.Pdf, "aviso.pdf");
        using HttpResponseMessage resposta = await PublicarAtoAvulsoEndpointTests.PublicarAvisoAsync(
            client, processoId, documento, correcao: corrigido is { } id ? new(id, "Data errada") : null);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        return (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("atoId").GetGuid();
    }
}
