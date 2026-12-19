namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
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
        ProcessoDoEnemPublicadoDeTeste.Publicado processo = await ProcessoDoEnemPublicadoDeTeste.SemearEPublicarAsync(fixture, importacaoDoInepJaEncerrada: true);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        AtoAutorizadoDaBanca ato = await CenarioDaRegraVazia.AtoAsync(escopo.ServiceProvider, processo.ProcessoId);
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

    [Theory]
    [InlineData("", false)]
    [InlineData("", true)]
    [InlineData("/identificadores", false)]
    [InlineData("/identificadores", true)]
    public async Task Consultar_PermissaoDeParecer_ControlaAcesso(string sufixo, bool permitida)
    {
        ProcessoDoEnemPublicadoDeTeste.Publicado processo = await ProcessoDoEnemPublicadoDeTeste.SemearEPublicarAsync(fixture, importacaoDoInepJaEncerrada: true);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        AtoAutorizadoDaBanca ato = await CenarioDaRegraVazia.AtoAsync(escopo.ServiceProvider, processo.ProcessoId);
        Guid inscricao = await InscreverAsync(escopo.ServiceProvider, processo, ato.VersaoConfiguracaoId);
        string pessoa = await AcessoDaConsultaDeTeste.ConcederAsync(fixture, processo.ProcessoId, permitida);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = AcessoDaConsultaDeTeste.Pedido(Rota(processo.ProcessoId, ato) + sufixo, pessoa);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(permitida ? HttpStatusCode.OK : HttpStatusCode.NotFound);
        if (!permitida) return;
        ConferirNumero(await resposta.Content.ReadAsStringAsync(), inscricao, sufixo);
    }

    private static void ConferirNumero(string corpo, Guid inscricao, string sufixo)
    {
        using JsonDocument json = JsonDocument.Parse(corpo);
        JsonElement item = json.RootElement.EnumerateArray().Single();
        item.GetProperty("inscricaoId").GetGuid().Should().Be(inscricao);
        item.GetProperty("numeroInscricao").GetString().Should().NotBeNullOrEmpty();
        if (sufixo == string.Empty)
        {
            item.GetProperty("sugestao").ValueKind.Should().Be(JsonValueKind.Object);
            item.GetProperty("alternativas").ValueKind.Should().Be(JsonValueKind.Array);
        }
    }

    [Fact]
    public void Conferir_DtosDaApuracao_UsaClassificacaoDoModelo()
    {
        using IServiceScope escopo = fixture.Factory.Services.CreateScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        IReadOnlyDictionary<string, ClassificacaoDeProtecao> mapa = ConferenciaDaClassificacaoDoModelo.Classificacoes(contexto.Model);
        ConferenciaDoDtoClassificado.Conferir([typeof(ApuracaoDaInscricaoDto), typeof(IdentificadorDaInscricaoDto)], mapa).Should().BeEmpty();
    }

    private static async Task<Guid> InscreverAsync(IServiceProvider servicos, ProcessoDoEnemPublicadoDeTeste.Publicado processo, Guid versao)
    {
        UniPlusDbContext banco = servicos.GetRequiredService<UniPlusDbContext>();
        Guid inscricao = await InscricoesDoEnemDeTeste.NovaInscricaoAsync(banco,
            servicos.GetRequiredService<IUniPlusEncryptionService>(), servicos.GetRequiredService<IUniPlusBlindIndexService>(),
            new(processo.ProcessoId, PersonasDeTeste.Candidatas[0], SituacaoInscricao.Enviada, ProcessoDoEnemPublicadoDeTeste.Edicao)
            { VersaoFormularioId = versao, OfertaCursoId = processo.OfertaTecnologicaId, Nome = PersonasDeTeste.Candidatas[0].Nome });
        await ComprovanteDeTeste.InserirAsync(banco, [inscricao]);
        return inscricao;
    }

    private static string Rota(Guid processo, AtoAutorizadoDaBanca ato) =>
        $"/api/selecao/processos-seletivos/{processo}/fases/{ato.Fase.FaseId}/bancas/{ato.Vinculos.BancaId}/apuracao-da-homologacao";
}
