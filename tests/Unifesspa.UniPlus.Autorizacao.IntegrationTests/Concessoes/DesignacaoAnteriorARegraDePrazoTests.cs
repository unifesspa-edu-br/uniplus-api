namespace Unifesspa.UniPlus.Autorizacao.IntegrationTests.Concessoes;

using System.Net;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Autorizacao.IntegrationTests.Infrastructure;

/// <summary>
/// A designação de Representante do controlador gravada com prazo, como ficou de antes da regra que a dispensa de prazo:
/// ela vale até o vencimento, deixa de valer nele e, vencida, é revogada sem a conferência do último Representante. A
/// designação é concedida sem prazo pelo caminho real e o prazo é gravado no banco, porque a criação atual não o admite.
/// </summary>
[Collection(AutorizacaoEndpointCollection.Name)]
public sealed class DesignacaoAnteriorARegraDePrazoTests : ConcessoesEmVigenciaTestBase
{
    public DesignacaoAnteriorARegraDePrazoTests(AutorizacaoEndpointFixture fixture)
        : base(fixture)
    {
    }

    [Fact(DisplayName = "A designação com prazo anterior à regra é vigente antes do vencimento e deixa de ser nele, e só a vigente deixaria sem Representante")]
    public async Task ComPrazo_VigenteAteOVencimento()
    {
        DateTimeOffset vencimento = Agora.AddHours(1);
        Concessao designacao = await ReleraAsync(await DesignarComValidadeAsync(vencimento));

        ContinuidadeDoRepresentante.EDesignacaoVigente(designacao, Agora).Should().BeTrue();
        ContinuidadeDoRepresentante.RevogacaoDeixariaSemRepresentante(designacao, Agora, haOutraPessoaVigente: false).Should().BeTrue();
        ContinuidadeDoRepresentante.EDesignacaoVigente(designacao, vencimento).Should().BeFalse();
        ContinuidadeDoRepresentante.RevogacaoDeixariaSemRepresentante(designacao, vencimento, haOutraPessoaVigente: false).Should().BeFalse();
    }

    [Fact(DisplayName = "A designação anterior à regra e já vencida não conta como Representante vigente e é revogada pelo gestor")]
    public async Task Vencida_NaoContaERevoga()
    {
        Guid id = await DesignarComValidadeAsync(Agora.AddMinutes(-1));
        Concessao vencida = await ReleraAsync(id);
        using HttpClient diogo = await ClienteDoGestorAsync(Diogo);

        ContinuidadeDoRepresentante.EDesignacaoVigente(vencida, DateTimeOffset.UtcNow).Should().BeFalse();
        ContinuidadeDoRepresentante.RevogacaoDeixariaSemRepresentante(vencida, DateTimeOffset.UtcNow, haOutraPessoaVigente: false).Should().BeFalse();
        using HttpResponseMessage resposta = await RevogarAsync(diogo, id);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        (await ReleraAsync(id)).RevogadaEm.Should().NotBeNull();
    }

    // A pessoa é exclusiva do teste: a contagem de Representantes vigentes do banco compartilhado não entra na prova.
    private async Task<Guid> DesignarComValidadeAsync(DateTimeOffset validaAte)
    {
        Identidade pessoa = Pessoa($"designacao.{Guid.NewGuid():N}");
        Guid id = await ConcederAsync(RepresentanteDoControladorId, pessoa, EscopoDaConcessao.DaInstituicao());
        await DefinirValidadeAsync(id, validaAte);

        return id;
    }

    private async Task<Concessao> ReleraAsync(Guid id)
    {
        await using AsyncServiceScope scope = Fixture.Factory.Services.CreateAsyncScope();

        return (await scope.ServiceProvider.GetRequiredService<IConcessaoRepository>().ObterParaAlterarAsync(id))!;
    }
}
