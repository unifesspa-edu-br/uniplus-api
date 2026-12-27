namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Ingresso.Domain.Enums;
using Unifesspa.UniPlus.Ingresso.TestSupport.Cenarios;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDaManifestacaoDoCandidatoNoEndpoint;

using ChamadaDoIngressoDeTeste = Unifesspa.UniPlus.Ingresso.TestSupport.Cenarios.ChamadaDeTeste;

/// <summary>A convocação gravada pelo Ingresso, lida pelo host real, decide se o convocado ainda confirma o interesse.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class ManifestacaoDeQuemJaFoiConvocadoEndpointTests(CascadingFixture fixture)
{
    private static readonly Candidato Helena = Persona(2);

    private readonly ApoioDoPrazoDaManifestacaoNoEndpoint _processos = new(fixture);
    private readonly ApoioDaManifestacaoDoCandidatoNoEndpoint _apoio = new(fixture);

    [Theory(DisplayName = "Com a convocação ativa, para a vaga ou para a reserva, a consulta diz já convocado e a confirmação é recusada sem gravar")]
    [InlineData(TipoDaConvocacao.Vaga)]
    [InlineData(TipoDaConvocacao.CadastroDeReserva)]
    public async Task ConvocacaoAtiva_Recusa(TipoDaConvocacao tipo)
    {
        (Guid processoId, Guid inscricaoId) = await PublicarComPrazoAbertoAsync();
        await ConvocarAsync(processoId, inscricaoId, excluida: false, tipo);

        using JsonDocument consulta = await CorpoAsync(await _apoio.ConsultarAsync(processoId, Helena));
        using HttpResponseMessage confirmacao = await _apoio.ConfirmarAsync(processoId, Helena);

        SituacaoDaUnicaChamada(consulta).Should().Be("JA_CONVOCADA");
        confirmacao.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await confirmacao.Content.ReadAsStringAsync());
        (await ApoioDoPrazoDaManifestacaoNoEndpoint.CodigoAsync(confirmacao))
            .Should().Be("uniplus.selecao.manifestacao_de_interesse.inscricao_ja_convocada");
        (await _apoio.ConfirmacoesAsync(processoId)).Should().BeEmpty();
    }

    [Fact(DisplayName = "A convocação excluída não impede a confirmação")]
    public async Task ConvocacaoExcluida_Aceita()
    {
        (Guid processoId, Guid inscricaoId) = await PublicarComPrazoAbertoAsync();
        await ConvocarAsync(processoId, inscricaoId, excluida: true);

        using JsonDocument consulta = await CorpoAsync(await _apoio.ConsultarAsync(processoId, Helena));
        using JsonDocument comprovante = await CorpoAsync(await _apoio.ConfirmarAsync(processoId, Helena));

        SituacaoDaUnicaChamada(consulta).Should().Be("ABERTO");
        (await _apoio.ConfirmacoesAsync(processoId)).Should().ContainSingle()
            .Which.Id.Should().Be(comprovante.RootElement.GetProperty("confirmacaoId").GetGuid());
    }

    private async Task<(Guid ProcessoId, Guid InscricaoId)> PublicarComPrazoAbertoAsync()
    {
        Guid processoId = (await _processos.PublicarAsync()).ProcessoId;
        Guid inscricaoId = await _apoio.InscreverAsync(processoId, Helena);
        await _apoio.DefinirPrazoAsync(processoId, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(5));
        return (processoId, inscricaoId);
    }

    private async Task ConvocarAsync(Guid processoId, Guid inscricaoId, bool excluida, TipoDaConvocacao tipo = TipoDaConvocacao.Vaga)
    {
        Chamada chamada = new ChamadaDoIngressoDeTeste { ProcessoSeletivoId = processoId }.Construir();
        Convocacao convocacao = chamada.Convocar(inscricaoId, 1, new GrupoDeVagasDeOrigemDeTeste().Construir(), tipo);
        if (excluida)
        {
            convocacao.MarkAsDeleted("conta-da-equipe", ChamadaDoIngressoDeTeste.Publicacao);
        }

        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        db.Add(chamada);
        await db.SaveChangesAsync();
    }

    private static string? SituacaoDaUnicaChamada(JsonDocument consulta) =>
        consulta.RootElement.GetProperty("chamadas").EnumerateArray().Should().ContainSingle().Subject
            .GetProperty("situacao").GetProperty("codigo").GetString();
}
