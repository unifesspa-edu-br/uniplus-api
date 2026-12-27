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
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDoPrazoDaManifestacaoNoEndpoint;

/// <summary>
/// A equipe define, altera e consulta o prazo da manifestação de interesse pelas rotas do host real, com o banco e o código
/// que o Wolverine gera.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class PrazoDaManifestacaoEndpointTests(CascadingFixture fixture)
{
    private const string Betina = "betina.neves";
    private const string Prefixo = "uniplus.selecao.manifestacao_de_interesse.";

    private readonly ApoioDoPrazoDaManifestacaoNoEndpoint _apoio = new(fixture);

    // Em microssegundos, a precisão do banco: a resposta e o registro têm de repetir o instante enviado.
    private readonly DateTimeOffset _agora = DateTimeOffset.UtcNow.TruncadoEmMicrossegundos();

    [Fact(DisplayName = "Sem prazo, a consulta responde 404 com código próprio; definido, devolve o prazo sem a conta de quem definiu")]
    public async Task PrimeiroPrazo_DefineEConsulta()
    {
        Publicado publicado = await PublicarComAcessoAsync();
        using HttpResponseMessage antes = await _apoio.ConsultarAsync(Betina, publicado.Rota(1));
        antes.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await CodigoAsync(antes)).Should().Be(Prefixo + "prazo_nao_encontrado");

        await DefinirComSucessoAsync(publicado, 1, 10);

        PrazoDaManifestacaoDeInteresse gravado = (await _apoio.GravadosAsync(publicado.ProcessoId)).Should().ContainSingle().Subject;
        gravado.DefinidoPor.Should().Be(Betina);
        gravado.SubstituiId.Should().BeNull();
        gravado.FaseChave.Valor.Should().NotBeNullOrWhiteSpace();
        await ConferirConsultaAsync(publicado, _agora.AddDays(1), _agora.AddDays(10));
    }

    [Fact(DisplayName = "O adiamento do prazo aberto grava outro registro; repetir as mesmas datas não grava nada")]
    public async Task PrazoAberto_AdiaERepete()
    {
        Publicado publicado = await PublicarComAcessoAsync();
        await DefinirComSucessoAsync(publicado, -1, 5);

        await DefinirComSucessoAsync(publicado, -1, 8);
        await DefinirComSucessoAsync(publicado, -1, 8);

        IReadOnlyList<PrazoDaManifestacaoDeInteresse> gravados = await _apoio.GravadosAsync(publicado.ProcessoId);
        gravados.Should().HaveCount(2);
        gravados[1].SubstituiId.Should().Be(gravados[0].Id);
        gravados[1].VersaoConfiguracaoId.Should().Be(gravados[0].VersaoConfiguracaoId);
        await ConferirConsultaAsync(publicado, _agora.AddDays(-1), _agora.AddDays(8));
    }

    [Fact(DisplayName = "O prazo aberto recusa juntas a mudança do início e a antecipação do fim, e conserva o registro")]
    public async Task PrazoAberto_AlteracaoRecusada_422()
    {
        Publicado publicado = await PublicarComAcessoAsync();
        await DefinirComSucessoAsync(publicado, -1, 5);

        using HttpResponseMessage resposta = await _apoio.DefinirAsync(Betina, publicado.Rota(1), Corpo(0, 4));

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await RecusasAsync(resposta)).Should().Equal(
            ("inicio", Prefixo + "prazo_iniciado_so_pode_ser_adiado"), ("fim", Prefixo + "prazo_iniciado_so_pode_ser_adiado"));
        (await _apoio.GravadosAsync(publicado.ProcessoId)).Should().ContainSingle();
    }

    [Fact(DisplayName = "O primeiro prazo recusa de uma vez a fase, a manifestação não prevista, a chamada e as datas")]
    public async Task PrimeiroPrazo_RecusasAcumuladas_422()
    {
        Publicado publicado = await PublicarComAcessoAsync(manifestacao: null);
        await _apoio.ConcederAsync(Betina, UnidadesDeTeste.Cga.OrigemId);

        using HttpResponseMessage resposta = await _apoio.DefinirAsync(
            Betina, publicado.Rota(0, publicado.FaseSemChamadas), new { fim = _agora });

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await RecusasAsync(resposta)).Should().Equal(
            (null, Prefixo + "fase_sem_chamadas"),
            (null, Prefixo + "nao_prevista"),
            ("numero", "uniplus.selecao.cadastro_de_reserva.numero_da_chamada_invalido"),
            ("inicio", RecusaDeObrigatorioDoDominio.Codigo));
        (await _apoio.GravadosAsync(publicado.ProcessoId)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem conduz outra fase do processo não lê o prazo por ela")]
    public async Task Consulta_PelaFaseSemChamadas_422()
    {
        Publicado publicado = await PublicarComAcessoAsync();
        await DefinirComSucessoAsync(publicado, 1, 10);
        await _apoio.ConcederAsync(Betina, UnidadesDeTeste.Cga.OrigemId);

        using HttpResponseMessage resposta = await _apoio.ConsultarAsync(Betina, publicado.Rota(1, publicado.FaseSemChamadas));

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await CodigoAsync(resposta)).Should().Be(Prefixo + "fase_sem_chamadas");
    }

    [Fact(DisplayName = "O primeiro prazo que perde para outro gravado ao mesmo tempo responde 409, e só o outro fica")]
    public async Task PrimeiroPrazo_Simultaneo_409()
    {
        Publicado publicado = await PublicarComAcessoAsync();
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext outro = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await using IDbContextTransaction transacao = await outro.Database.BeginTransactionAsync();
        PrazoDaManifestacaoDeInteresse vencedor = await GravarSemConfirmarAsync(outro, publicado.ProcessoId);

        Task<HttpResponseMessage> pedido = _apoio.DefinirAsync(Betina, publicado.Rota(1), Corpo(1, 10));
        await AguardarPedidoNoIndiceAsync();
        await transacao.CommitAsync();

        using HttpResponseMessage resposta = await pedido;
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict, await resposta.Content.ReadAsStringAsync());
        (await CodigoAsync(resposta)).Should().Be("uniplus.concorrencia.conflito");
        (await _apoio.GravadosAsync(publicado.ProcessoId)).Should().ContainSingle().Which.Id.Should().Be(vencedor.Id);
    }

    [Fact(DisplayName = "Duas reaberturas simultâneas gravam uma alteração e a outra recebe conflito")]
    public async Task PrazoEncerrado_ReaberturasSimultaneas_409()
    {
        Publicado publicado = await PublicarComAcessoAsync();
        await DefinirComSucessoAsync(publicado, -5, -1);
        PrazoDaManifestacaoDeInteresse anterior = (await _apoio.GravadosAsync(publicado.ProcessoId)).Single();
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await using IDbContextTransaction transacao = await db.Database.BeginTransactionAsync();
        PrazoDaManifestacaoDeInteresse vencedor = await GravarReaberturaSemConfirmarAsync(db, anterior);
        Task<HttpResponseMessage> pedido = _apoio.DefinirAsync(Betina, publicado.Rota(1), Corpo(-5, 2));
        await AguardarPedidoNoIndiceAsync();
        await transacao.CommitAsync();
        using HttpResponseMessage resposta = await pedido;
        await ConferirReaberturaConcorrenteAsync(resposta, publicado.ProcessoId, anterior, vencedor);
    }

    private async Task ConferirReaberturaConcorrenteAsync(HttpResponseMessage resposta, Guid processoId,
        PrazoDaManifestacaoDeInteresse anterior, PrazoDaManifestacaoDeInteresse vencedor)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict, await resposta.Content.ReadAsStringAsync());
        (await CodigoAsync(resposta)).Should().Be("uniplus.concorrencia.conflito");
        IReadOnlyList<PrazoDaManifestacaoDeInteresse> gravados = await _apoio.GravadosAsync(processoId);
        gravados.Should().HaveCount(2);
        gravados.Single(prazo => prazo.Id == vencedor.Id).SubstituiId.Should().Be(anterior.Id);
    }

    private async Task<PrazoDaManifestacaoDeInteresse> GravarReaberturaSemConfirmarAsync(UniPlusDbContext db, PrazoDaManifestacaoDeInteresse anterior)
    {
        PrazoDaManifestacaoDeInteresse vencedor = anterior.Alterar(
            PeriodoDaManifestacao.Criar(anterior.Inicio, _agora.AddDays(3)).Value!, "outra-conta", _agora)!;
        db.PrazosDaManifestacaoDeInteresse.Add(vencedor);
        await db.SaveChangesAsync();
        return vencedor;
    }

    private async Task<PrazoDaManifestacaoDeInteresse> GravarSemConfirmarAsync(UniPlusDbContext db, Guid processoId)
    {
        Guid versaoId = await db.VersoesConfiguracao.Where(versao => versao.ProcessoSeletivoId == processoId)
            .Select(static versao => versao.Id).SingleAsync();
        PrazoDaManifestacaoDeInteresse prazo = PrazoDaManifestacaoDeInteresse.Definir(processoId, versaoId,
            await ChaveDaHabilitacaoAsync(db, processoId), new(NumeroDaChamada.Criar(1).Value!, PeriodoDaManifestacao.Criar(_agora.AddDays(2), _agora.AddDays(9)).Value!), "outra-conta", _agora);
        db.PrazosDaManifestacaoDeInteresse.Add(prazo);
        await db.SaveChangesAsync();
        return prazo;
    }

    // Só confirma a gravação simultânea quando o pedido já está parado no índice único: antes disso ele leria o prazo dela.
    private async Task AguardarPedidoNoIndiceAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await EsperaPorCondicao.AguardarAsync(
            token => db.Database.SqlQuery<bool>($"""
                SELECT EXISTS (SELECT 1 FROM pg_stat_activity
                WHERE wait_event_type = 'Lock' AND query LIKE '%INSERT INTO%prazos_manifestacao_interesse%') AS "Value"
                """).SingleAsync(token),
            TimeSpan.FromSeconds(20), static () => Task.FromResult("O pedido não chegou a esperar pela gravação simultânea do prazo."));
    }

    private async Task<Publicado> PublicarComAcessoAsync(string? manifestacao = "UMA_VEZ")
    {
        Publicado publicado = await _apoio.PublicarAsync(manifestacao);
        await _apoio.ConcederAsync(Betina, UnidadesDeTeste.Ceps.OrigemId);
        return publicado;
    }

    private async Task DefinirComSucessoAsync(Publicado publicado, int inicio, int fim)
    {
        using HttpResponseMessage resposta = await _apoio.DefinirAsync(Betina, publicado.Rota(1), Corpo(inicio, fim));
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private async Task ConferirConsultaAsync(Publicado publicado, DateTimeOffset inicio, DateTimeOffset fim)
    {
        using HttpResponseMessage resposta = await _apoio.ConsultarAsync(Betina, publicado.Rota(1));
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        using JsonDocument corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        corpo.RootElement.EnumerateObject().Select(static campo => campo.Name)
            .Should().Contain(["numeroDaChamada", "inicio", "fim", "definidoEm"]).And.NotContain("definidoPor");
        corpo.RootElement.GetProperty("numeroDaChamada").GetInt32().Should().Be(1);
        corpo.RootElement.GetProperty("inicio").GetDateTimeOffset().Should().Be(inicio);
        corpo.RootElement.GetProperty("fim").GetDateTimeOffset().Should().Be(fim);
    }

    private object Corpo(int inicio, int fim) => new { inicio = _agora.AddDays(inicio), fim = _agora.AddDays(fim) };
}
