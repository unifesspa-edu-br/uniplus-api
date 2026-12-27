namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDaManifestacaoDoCandidatoNoEndpoint;

/// <summary>
/// O candidato consulta e confirma o interesse pelas rotas do host real, com o banco e o código que o Wolverine gera.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class ManifestacaoDoCandidatoEndpointTests(CascadingFixture fixture)
{
    private const string Prefixo = "uniplus.selecao.manifestacao_de_interesse.";
    private const string InscricaoNaoEncontrada = "uniplus.selecao.inscricao.nao_encontrada";
    private static readonly Candidato Helena = Persona(2);
    private static readonly Candidato Marlene = Persona(6);

    private readonly ApoioDoPrazoDaManifestacaoNoEndpoint _processos = new(fixture);
    private readonly ApoioDaManifestacaoDoCandidatoNoEndpoint _apoio = new(fixture);

    // Em microssegundos, a precisão do banco: a resposta tem de repetir o instante gravado.
    private readonly DateTimeOffset _agora = DateTimeOffset.UtcNow.TruncadoEmMicrossegundos();

    [Fact(DisplayName = "Com o prazo aberto, consulta, confirma e recebe o comprovante; repetir devolve o mesmo, e só um registro fica")]
    public async Task PrazoAberto_ConsultaConfirmaERepete()
    {
        Guid processoId = await PublicarComInscricaoAsync();
        await _apoio.DefinirPrazoAsync(processoId, _agora.AddDays(-1), _agora.AddDays(5));
        using JsonDocument antes = await CorpoAsync(await _apoio.ConsultarAsync(processoId, Helena));
        ConferirUnicaChamada(antes.RootElement, "ABERTO").GetProperty("confirmacao").ValueKind.Should().Be(JsonValueKind.Null);

        using JsonDocument comprovante = await CorpoAsync(await _apoio.ConfirmarAsync(processoId, Helena));
        using JsonDocument repetido = await CorpoAsync(await _apoio.ConfirmarAsync(processoId, Helena));
        using JsonDocument depois = await CorpoAsync(await _apoio.ConsultarAsync(processoId, Helena));

        ManifestacaoDeInteresseRecebida gravada = (await _apoio.ConfirmacoesAsync(processoId)).Should().ContainSingle().Subject;
        gravada.ConfirmadaPor.Should().Be(Helena.Conta);
        ConferirComprovante(comprovante.RootElement, gravada);
        ConferirComprovante(repetido.RootElement, gravada);
        ConferirComprovante(ConferirUnicaChamada(depois.RootElement, "CONFIRMADA").GetProperty("confirmacao"), gravada);
    }

    [Fact(DisplayName = "Com a 1ª e a 2ª chamadas abertas, repetir a 1ª não confirma a 2ª, e o comprovante da 1ª continua na consulta")]
    public async Task DuasChamadasAbertas_CadaPedidoConfirmaSoASua()
    {
        Guid processoId = await PublicarComInscricaoAsync("CONFIRMA_A_CADA_CHAMADA");
        await _apoio.DefinirPrazoAsync(processoId, _agora.AddDays(-5), _agora.AddDays(2));
        await _apoio.DefinirPrazoAsync(processoId, _agora.AddDays(-1), _agora.AddDays(5), chamada: 2);
        await ConferirChamadasAsync(processoId, (1, "ABERTO", null), (2, "ABERTO", null));

        Guid daPrimeira = await ConfirmarNaChamadaAsync(processoId, 1);
        (await ConfirmarNaChamadaAsync(processoId, 1)).Should().Be(daPrimeira);
        (await _apoio.ConfirmacoesAsync(processoId)).Should().ContainSingle();
        await ConferirChamadasAsync(processoId, (1, "CONFIRMADA", daPrimeira), (2, "ABERTO", null));

        Guid daSegunda = await ConfirmarNaChamadaAsync(processoId, 2);
        await ConferirChamadasAsync(processoId, (1, "CONFIRMADA", daPrimeira), (2, "CONFIRMADA", daSegunda));
    }

    [Theory(DisplayName = "Cada chamada da consulta diz se o processo pede a manifestação uma só vez ou a cada chamada")]
    [InlineData("UMA_VEZ")]
    [InlineData("CONFIRMA_A_CADA_CHAMADA")]
    public async Task Consulta_DizComoSeManifesta(string manifestacao)
    {
        Guid processoId = await PublicarComInscricaoAsync(manifestacao);
        await _apoio.DefinirPrazoAsync(processoId, _agora.AddDays(-1), _agora.AddDays(5));

        using JsonDocument corpo = await CorpoAsync(await _apoio.ConsultarAsync(processoId, Helena));

        ConferirUnicaChamada(corpo.RootElement, "ABERTO").GetProperty("manifestacaoDeInteresse").GetProperty("codigo").GetString()
            .Should().Be(manifestacao);
    }

    [Theory(DisplayName = "A chamada sem número ou menor que 1 é recusada no campo")]
    [InlineData(null)]
    [InlineData(0)]
    public async Task ChamadaInvalida_422(int? chamada)
    {
        Guid processoId = await PublicarComInscricaoAsync();
        await _apoio.DefinirPrazoAsync(processoId, _agora.AddDays(-1), _agora.AddDays(5));

        using HttpResponseMessage resposta = await _apoio.ConfirmarAsync(processoId, Helena, chamada);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
        (await ApoioDoPrazoDaManifestacaoNoEndpoint.RecusasAsync(resposta)).Should().Equal(
            ("numeroDaChamada", "uniplus.selecao.cadastro_de_reserva.numero_da_chamada_invalido"));
        (await _apoio.ConfirmacoesAsync(processoId)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Depois do fim do prazo, quem não confirmou é recusado e quem confirmou recebe o comprovante")]
    public async Task PrazoEncerrado_RecusaEDevolveOComprovante()
    {
        Guid processoId = await PublicarComInscricaoAsync();
        Guid inscricaoDaMarlene = await _apoio.InscreverAsync(processoId, Marlene);
        PrazoDaManifestacaoDeInteresse prazo = await _apoio.DefinirPrazoAsync(processoId, _agora.AddDays(-5), _agora.AddDays(-1));
        ManifestacaoDeInteresseRecebida confirmacao = await _apoio.ConfirmarNoBancoAsync(prazo, inscricaoDaMarlene, Marlene);

        await ConferirRecusaAsync(await _apoio.ConfirmarAsync(processoId, Helena), HttpStatusCode.UnprocessableEntity, Prefixo + "prazo_encerrado");
        await ConferirChamadasAsync(processoId, (1, "ENCERRADO", null));
        using JsonDocument comprovante = await CorpoAsync(await _apoio.ConfirmarAsync(processoId, Marlene));

        comprovante.RootElement.GetProperty("confirmacaoId").GetGuid().Should().Be(confirmacao.Id);
        (await _apoio.ConfirmacoesAsync(processoId)).Should().ContainSingle();
    }

    [Fact(DisplayName = "No dia seguinte ao fim, a reabertura aceita nova confirmação e conserva o comprovante anterior")]
    public async Task PrazoReaberto_AceitaConfirmacaoEConservaComprovante()
    {
        (ApoioDoPrazoDaManifestacaoNoEndpoint.Publicado publicado, PrazoDaManifestacaoDeInteresse anterior, ManifestacaoDeInteresseRecebida confirmacao) = await PrepararPrazoEncerradoAsync();
        Guid processoId = publicado.ProcessoId;
        await ConferirRecusaAsync(await _apoio.ConfirmarAsync(processoId, Helena), HttpStatusCode.UnprocessableEntity, Prefixo + "prazo_encerrado");
        await ReabrirAsync(publicado, anterior);
        using JsonDocument novo = await CorpoAsync(await _apoio.ConfirmarAsync(processoId, Helena));
        using JsonDocument comprovante = await CorpoAsync(await _apoio.ConfirmarAsync(processoId, Marlene));
        ConferirComprovante(comprovante.RootElement, confirmacao, Marlene);
        novo.RootElement.GetProperty("confirmacaoId").GetGuid().Should().NotBe(confirmacao.Id);
        (await _apoio.ConfirmacoesAsync(processoId)).Should().HaveCount(2);
    }

    private async Task<(ApoioDoPrazoDaManifestacaoNoEndpoint.Publicado, PrazoDaManifestacaoDeInteresse, ManifestacaoDeInteresseRecebida)> PrepararPrazoEncerradoAsync()
    {
        ApoioDoPrazoDaManifestacaoNoEndpoint.Publicado publicado = await _processos.PublicarAsync();
        await _apoio.InscreverAsync(publicado.ProcessoId, Helena);
        Guid inscricao = await _apoio.InscreverAsync(publicado.ProcessoId, Marlene);
        PrazoDaManifestacaoDeInteresse prazo = await _apoio.DefinirPrazoAsync(publicado.ProcessoId, _agora.AddDays(-5), _agora.AddDays(-1));
        return (publicado, prazo, await _apoio.ConfirmarNoBancoAsync(prazo, inscricao, Marlene));
    }

    private async Task ReabrirAsync(ApoioDoPrazoDaManifestacaoNoEndpoint.Publicado publicado, PrazoDaManifestacaoDeInteresse prazo)
    {
        await _processos.ConcederAsync("conta-da-equipe", UnidadesDeTeste.Ceps.OrigemId);
        using HttpResponseMessage resposta = await _processos.DefinirAsync(
            "conta-da-equipe", publicado.Rota(1), new { inicio = prazo.Inicio, fim = _agora.AddDays(2) });
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "Antes do início do prazo, a consulta diz que ele ainda não abriu e a confirmação é recusada")]
    public async Task PrazoPorAbrir_Recusa()
    {
        Guid processoId = await PublicarComInscricaoAsync();
        await _apoio.DefinirPrazoAsync(processoId, _agora.AddDays(1), _agora.AddDays(5));

        await ConferirChamadasAsync(processoId, (1, "AINDA_NAO_ABERTO", null));
        await ConferirRecusaAsync(await _apoio.ConfirmarAsync(processoId, Helena), HttpStatusCode.UnprocessableEntity, Prefixo + "prazo_ainda_nao_aberto");
    }

    [Theory(DisplayName = "Sem prazo, a resposta diz se o processo não prevê a manifestação ou se falta definir o prazo")]
    [InlineData(null, "NAO_PREVISTA", "nao_prevista")]
    [InlineData("UMA_VEZ", "SEM_PRAZO_DEFINIDO", "prazo_nao_definido")]
    public async Task SemPrazo_DizOMotivo(string? manifestacao, string situacao, string codigo)
    {
        Guid processoId = await PublicarComInscricaoAsync(manifestacao);

        using JsonDocument corpo = await CorpoAsync(await _apoio.ConsultarAsync(processoId, Helena));
        corpo.RootElement.GetProperty("situacaoSemChamada").GetProperty("codigo").GetString().Should().Be(situacao);
        corpo.RootElement.GetProperty("chamadas").GetArrayLength().Should().Be(0);
        await ConferirRecusaAsync(await _apoio.ConfirmarAsync(processoId, Helena), HttpStatusCode.UnprocessableEntity, Prefixo + codigo);
    }

    [Theory(DisplayName = "O rascunho e a inscrição cancelada respondem o mesmo 404 de quem não tem inscrição")]
    [InlineData(SituacaoInscricao.Rascunho)]
    [InlineData(SituacaoInscricao.Cancelada)]
    [InlineData(null)]
    public async Task SemInscricaoEnviada_404(SituacaoInscricao? situacao)
    {
        Guid processoId = (await _processos.PublicarAsync()).ProcessoId;
        await _apoio.DefinirPrazoAsync(processoId, _agora.AddDays(-1), _agora.AddDays(5));
        if (situacao is { } gravada)
        {
            await _apoio.InscreverAsync(processoId, Helena, gravada);
        }

        await ConferirRecusaAsync(await _apoio.ConsultarAsync(processoId, Helena), HttpStatusCode.NotFound, InscricaoNaoEncontrada);
        await ConferirRecusaAsync(await _apoio.ConfirmarAsync(processoId, Helena), HttpStatusCode.NotFound, InscricaoNaoEncontrada);
        (await _apoio.ConfirmacoesAsync(processoId)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem identificação responde 401; o mesmo CPF em outra conta, 403; outra pessoa, o 404 de quem não tem inscrição")]
    public async Task QuemNaoEDono_Recusado()
    {
        Guid processoId = await PublicarComInscricaoAsync();
        await _apoio.DefinirPrazoAsync(processoId, _agora.AddDays(-1), _agora.AddDays(5));

        foreach (Func<Guid, Candidato?, Task<HttpResponseMessage>> rota in
            new Func<Guid, Candidato?, Task<HttpResponseMessage>>[] { _apoio.ConsultarAsync, _apoio.ConfirmarAsync })
        {
            using HttpResponseMessage semToken = await rota(processoId, null);
            semToken.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            await ConferirRecusaAsync(await rota(processoId, Helena with { Conta = "outra-conta" }), HttpStatusCode.Forbidden, "uniplus.selecao.inscricao.dono_divergente");
            await ConferirRecusaAsync(await rota(processoId, Marlene), HttpStatusCode.NotFound, InscricaoNaoEncontrada);
        }

        (await _apoio.ConfirmacoesAsync(processoId)).Should().BeEmpty();
    }

    [Fact(DisplayName = "A confirmação que perde para outra gravada ao mesmo tempo devolve o comprovante da que ficou")]
    public async Task Simultaneas_DevolveAGravada()
    {
        Guid processoId = (await _processos.PublicarAsync()).ProcessoId;
        Guid inscricaoId = await _apoio.InscreverAsync(processoId, Helena);
        PrazoDaManifestacaoDeInteresse prazo = await _apoio.DefinirPrazoAsync(processoId, _agora.AddDays(-1), _agora.AddDays(5));
        ManifestacaoDeInteresseRecebida vencedora = ManifestacaoDeInteresseRecebida.Registrar(prazo, inscricaoId, Helena.Conta, prazo.Inicio);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        await using IDbContextTransaction transacao = await GravarSemConcluirAsync(
            escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>(), vencedora);

        Task<Guid> pedido = ConfirmarNaChamadaAsync(processoId, 1);
        await AguardarPedidoNoIndiceAsync();
        await transacao.CommitAsync();

        (await pedido).Should().Be(vencedora.Id);
        (await _apoio.ConfirmacoesAsync(processoId)).Should().ContainSingle().Which.Id.Should().Be(vencedora.Id);
    }

    private static async Task<IDbContextTransaction> GravarSemConcluirAsync(UniPlusDbContext db, ManifestacaoDeInteresseRecebida confirmacao)
    {
        IDbContextTransaction transacao = await db.Database.BeginTransactionAsync();
        db.ManifestacoesDeInteresse.Add(confirmacao);
        await db.SaveChangesAsync();
        return transacao;
    }

    // Só confirma a gravação simultânea quando o pedido já está parado no índice único: antes disso ele leria a confirmação dela.
    private async Task AguardarPedidoNoIndiceAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await EsperaPorCondicao.AguardarAsync(
            token => db.Database.SqlQuery<bool>($"""
                SELECT EXISTS (SELECT 1 FROM pg_stat_activity
                WHERE wait_event_type = 'Lock' AND query LIKE '%INSERT INTO%manifestacoes_de_interesse%') AS "Value"
                """).SingleAsync(token),
            TimeSpan.FromSeconds(20), static () => Task.FromResult("O pedido não chegou a esperar pela confirmação simultânea."));
    }

    private async Task<Guid> PublicarComInscricaoAsync(string? manifestacao = "UMA_VEZ")
    {
        Guid processoId = (await _processos.PublicarAsync(manifestacao)).ProcessoId;
        await _apoio.InscreverAsync(processoId, Helena);
        return processoId;
    }

    private async Task<Guid> ConfirmarNaChamadaAsync(Guid processoId, int chamada)
    {
        using JsonDocument comprovante = await CorpoAsync(await _apoio.ConfirmarAsync(processoId, Helena, chamada));
        comprovante.RootElement.GetProperty("numeroDaChamada").GetInt32().Should().Be(chamada);
        return comprovante.RootElement.GetProperty("confirmacaoId").GetGuid();
    }

    private async Task ConferirChamadasAsync(Guid processoId, params (int Numero, string? Situacao, Guid? ConfirmacaoId)[] esperadas)
    {
        using JsonDocument corpo = await CorpoAsync(await _apoio.ConsultarAsync(processoId, Helena));
        corpo.RootElement.GetProperty("chamadas").EnumerateArray().Select(static chamada => (
            chamada.GetProperty("numeroDaChamada").GetInt32(),
            chamada.GetProperty("situacao").GetProperty("codigo").GetString(),
            chamada.GetProperty("confirmacao") is { ValueKind: JsonValueKind.Object } comprovante
                ? comprovante.GetProperty("confirmacaoId").GetGuid() : (Guid?)null)).Should().Equal(esperadas);
    }

    private JsonElement ConferirUnicaChamada(JsonElement manifestacao, string situacao)
    {
        manifestacao.GetProperty("situacaoSemChamada").ValueKind.Should().Be(JsonValueKind.Null);
        manifestacao.GetProperty("curso").GetProperty("nome").GetString().Should().NotBeNullOrWhiteSpace();
        JsonElement chamada = manifestacao.GetProperty("chamadas").EnumerateArray().Should().ContainSingle().Subject;
        chamada.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be(situacao);
        chamada.GetProperty("numeroDaChamada").GetInt32().Should().Be(1);
        chamada.GetProperty("inicio").GetDateTimeOffset().Should().Be(_agora.AddDays(-1));
        chamada.GetProperty("fim").GetDateTimeOffset().Should().Be(_agora.AddDays(5));
        return chamada;
    }

    private static void ConferirComprovante(JsonElement comprovante, ManifestacaoDeInteresseRecebida gravada, ApoioDaManifestacaoDoCandidatoNoEndpoint.Candidato? de = null)
    {
        comprovante.EnumerateObject().Select(static campo => campo.Name).Should().BeEquivalentTo(
            ["confirmacaoId", "numeroInscricao", "processoSeletivoId", "nomeDoProcesso", "numeroDaChamada", "curso", "confirmadaEm"],
            "o comprovante não traz o nome nem o CPF");
        comprovante.GetProperty("confirmacaoId").GetGuid().Should().Be(gravada.Id);
        comprovante.GetProperty("numeroInscricao").GetString().Should().Be((de ?? Helena).NumeroInscricao);
        comprovante.GetProperty("nomeDoProcesso").GetString().Should().NotBeNullOrWhiteSpace();
        comprovante.GetProperty("numeroDaChamada").GetInt32().Should().Be(1);
        comprovante.GetProperty("curso").GetProperty("nome").GetString().Should().NotBeNullOrWhiteSpace();
        comprovante.GetProperty("confirmadaEm").GetDateTimeOffset().Should().Be(gravada.ConfirmadaEm);
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta, HttpStatusCode esperado, string codigo)
    {
        using (resposta)
        {
            resposta.StatusCode.Should().Be(esperado, await resposta.Content.ReadAsStringAsync());
            (await ApoioDoPrazoDaManifestacaoNoEndpoint.CodigoAsync(resposta)).Should().Be(codigo);
        }
    }
}
