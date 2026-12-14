namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.AcessoAosDadosDoProcesso;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

[Collection(CascadingCollection.Name)]
public sealed class EnviosNoDetalheAdministrativoTests(CascadingFixture fixture) : IAsyncLifetime
{
    private readonly ConcessoesDasPersonas _concessoes = new(fixture);
    private readonly RequisicoesAutenticadas _http = new(fixture);
    private readonly SemeadorDoCenarioDeAcesso _cenarios = new(fixture);

    public Task InitializeAsync() => _concessoes.RemoverDeTodasAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Detalhe_ComEnvio_RespeitaPermissaoPessoal()
    {
        CenarioDeAcessoAosDados cenario = await _cenarios.SemearAsync(nameof(Detalhe_ComEnvio_RespeitaPermissaoPessoal));
        await MarcarEnvioAsync(cenario.InscricaoId);
        await _concessoes.ConcederAsync(PersonasDoAcesso.Diogo, cenario.Processo.UnidadeId, PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosPessoaisConsultar);
        await _concessoes.ConcederAsync(PersonasDoAcesso.Leandro, cenario.Processo.UnidadeId, PermissaoSelecao.InscricoesConsultar);
        using HttpResponseMessage permitido = await _http.GetAsync(PersonasDoAcesso.Diogo, cenario.RotaDoDetalhe(cenario.InscricaoId));
        using HttpResponseMessage negado = await _http.GetAsync(PersonasDoAcesso.Leandro, cenario.RotaDoDetalhe(cenario.InscricaoId));
        permitido.StatusCode.Should().Be(HttpStatusCode.OK);
        negado.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument jsonPermitido = JsonDocument.Parse(await permitido.Content.ReadAsStringAsync());
        using JsonDocument jsonNegado = JsonDocument.Parse(await negado.Content.ReadAsStringAsync());
        jsonPermitido.RootElement.GetProperty("formulariosEnviados").GetArrayLength().Should().Be(1);
        jsonNegado.RootElement.TryGetProperty("formulariosEnviados", out _).Should().BeFalse();
    }

    private async Task MarcarEnvioAsync(Guid inscricaoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        PreenchimentoDoFormularioRecord preenchimento = await contexto.PreenchimentosDoFormulario.FirstAsync(p => p.InscricaoId == inscricaoId);
        preenchimento.Situacao = SituacaoDoPreenchimento.Enviado;
        preenchimento.EnviadoEm = DateTimeOffset.UnixEpoch;
        await contexto.SaveChangesAsync();
    }
}
