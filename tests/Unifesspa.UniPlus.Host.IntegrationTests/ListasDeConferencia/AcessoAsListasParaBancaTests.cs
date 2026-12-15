namespace Unifesspa.UniPlus.Host.IntegrationTests.ListasDeConferencia;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(MonolitoHostCollection.Name)]
public sealed class AcessoAsListasParaBancaTests(MonolitoPostgresFixture fixture) : IAsyncLifetime
{
    private const string Conta = "teste.acesso.listas.banca";
    private readonly Guid _unidade = Guid.NewGuid();
    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Conta);
    public Task DisposeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Conta);

    [Fact]
    public async Task Consulta_ComPermissoesNaUnidadeDona_Permite()
    {
        Guid processo = await SemearProcessoAsync();
        await ConcederConsultaAsync();
        await ConcederConfiguracaoAsync(_unidade);
        using HttpResponseMessage resposta = await ConsultarAsync(processo);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Consulta_ComConfiguracaoEmOutraUnidade_RecusaComoProcessoInexistente()
    {
        Guid processo = await SemearProcessoAsync();
        await ConcederConsultaAsync();
        await ConcederConfiguracaoAsync(Guid.NewGuid());
        using HttpResponseMessage negada = await ConsultarAsync(processo);
        using HttpResponseMessage inexistente = await ConsultarAsync(Guid.NewGuid());
        negada.StatusCode.Should().Be(HttpStatusCode.NotFound);
        inexistente.StatusCode.Should().Be(HttpStatusCode.NotFound);
        JsonElement primeira = await negada.Content.ReadFromJsonAsync<JsonElement>();
        JsonElement segunda = await inexistente.Content.ReadFromJsonAsync<JsonElement>();
        primeira.GetProperty("code").GetString().Should().Be(segunda.GetProperty("code").GetString());
        primeira.GetProperty("detail").GetString().Should().Be(segunda.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Consulta_SomenteComConsulta_RecusaComoProcessoInexistente()
    {
        Guid processo = await SemearProcessoAsync();
        await ConcederConsultaAsync();
        using HttpResponseMessage resposta = await ConsultarAsync(processo);
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Consulta_SomenteComConfiguracao_RecusaComProibido()
    {
        Guid processo = await SemearProcessoAsync();
        await ConcederConfiguracaoAsync(_unidade);
        using HttpResponseMessage resposta = await ConsultarAsync(processo);
        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Consulta_RascunhoSemProcesso_PermiteNaUnidadeDona()
    {
        Guid rascunho = await SemearRascunhoAsync();
        await ConcederConsultaAsync();
        await ConcederConfiguracaoAsync(_unidade);
        using HttpResponseMessage resposta = await ConsultarAsync(rascunho);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Consulta_PessoaInscrita_RecusaComoProcessoInexistente()
    {
        Guid processo = await SemearProcessoAsync();
        await SemearInscricaoAsync(processo);
        await ConcederConsultaAsync();
        await ConcederConfiguracaoAsync(_unidade);
        using HttpResponseMessage resposta = await ConsultarAsync(processo);
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private async Task<Guid> SemearProcessoAsync()
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar("Processo de teste", TiposDeProcessoDeTeste.Sisu,
            OrigemCandidatos.InscricaoPropria, _unidade,
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value ?? throw new InvalidOperationException(),
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value ?? throw new InvalidOperationException(),
            IdentificadorLegivel.Criar($"ps-{Guid.NewGuid():N}").Value);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        banco.Add(processo);
        await banco.SaveChangesAsync();
        return processo.Id;
    }

    private async Task<Guid> SemearRascunhoAsync()
    {
        DocumentoDoRascunho documento = DocumentoDoRascunho.Criar("{}", null).Value ?? throw new InvalidOperationException();
        RascunhoDeProcessoSeletivo rascunho = RascunhoDeProcessoSeletivo.Criar(_unidade, documento).Value ?? throw new InvalidOperationException();
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        banco.Add(rascunho);
        await banco.SaveChangesAsync();
        return rascunho.Id;
    }

    private async Task SemearInscricaoAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        banco.Add(new InscricaoRecord
        {
            Id = Guid.NewGuid(),
            ProcessoSeletivoId = processo,
            ContaId = Conta,
            EmissorToken = TestAuthHandler.DefaultIssuer,
            CpfIndice = Guid.NewGuid().ToByteArray(),
            Situacao = SituacaoInscricao.Enviada,
            VersaoFormularioId = Guid.NewGuid(),
            CreatedAt = DateTimeOffset.UtcNow
        });
        await banco.SaveChangesAsync();
    }

    private Task ConcederConsultaAsync() => ConcederAsync(PermissaoConfiguracao.ListasDeConferenciaConsultar.Codigo, EscopoDaConcessao.DaInstituicao());
    private Task ConcederConfiguracaoAsync(Guid unidade) => ConcederAsync(PermissaoSelecao.ProcessosConfigurar.Codigo, EscopoDaConcessao.DaUnidade(unidade));

    private async Task ConcederAsync(string permissao, EscopoDaConcessao escopo)
    {
        IServiceProvider servicos = fixture.Factory.Services;
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(servicos, permissao);
        await ConcessoesDeTeste.ConcederAsync(servicos, Conta, perfil, escopo);
    }

    private async Task<HttpResponseMessage> ConsultarAsync(Guid processo)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Get, new Uri($"/api/configuracao/admin/processos-seletivos/{processo}/listas-de-conferencia-para-banca", UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, Conta);
        return await cliente.SendAsync(pedido);
    }
}
