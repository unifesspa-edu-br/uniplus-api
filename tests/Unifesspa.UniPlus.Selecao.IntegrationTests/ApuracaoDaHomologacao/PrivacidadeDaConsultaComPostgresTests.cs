namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using System.Net;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PrivacidadeDaConsultaComPostgresTests(CascadingFixture fixture)
{
    [Theory]
    [InlineData("")]
    [InlineData("/identificadores")]
    public async Task Consultar_InscricaoEnviada_NaoExpoeNomeOuCpf(string sufixo)
    {
        ProcessoDoEnemPublicadoDeTeste.Publicado processo = await ProcessoDoEnemPublicadoDeTeste.SemearEPublicarAsync(fixture);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        AtoAutorizadoDaBanca ato = await ProcessoDoEnemPublicadoDeTeste.AtoDaBancaAsync(escopo.ServiceProvider, processo.ProcessoId);
        Guid inscricao = await InscreverAsync(escopo.ServiceProvider, processo, ato.VersaoConfiguracaoId);
        string pessoa = await AcessoDaConsultaDeTeste.ConcederAsync(fixture, processo.ProcessoId);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = AcessoDaConsultaDeTeste.Pedido(Rota(processo.ProcessoId, ato) + sufixo, pessoa);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        string json = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, json);
        json.Should().Contain(inscricao.ToString()).And.NotContain(PersonasDeTeste.Candidatas[0].Nome)
            .And.NotContain(PersonasDeTeste.Candidatas[0].Cpf).And.NotContain("\"cpf\"").And.NotContain("\"nome\"");
    }

    private static Task<Guid> InscreverAsync(IServiceProvider servicos, ProcessoDoEnemPublicadoDeTeste.Publicado processo, Guid versao) =>
        InscricoesDoEnemDeTeste.NovaInscricaoAsync(servicos.GetRequiredService<UniPlusDbContext>(),
            servicos.GetRequiredService<IUniPlusEncryptionService>(), servicos.GetRequiredService<IUniPlusBlindIndexService>(),
            new(processo.ProcessoId, PersonasDeTeste.Candidatas[0], SituacaoInscricao.Enviada, ProcessoDoEnemPublicadoDeTeste.Edicao)
            { VersaoFormularioId = versao, OfertaCursoId = processo.OfertaTecnologicaId, Nome = PersonasDeTeste.Candidatas[0].Nome });

    private static string Rota(Guid processo, AtoAutorizadoDaBanca ato) =>
        $"/api/selecao/processos-seletivos/{processo}/fases/{ato.Fase.FaseId}/bancas/{ato.Vinculos.BancaId}/apuracao-da-homologacao";
}
