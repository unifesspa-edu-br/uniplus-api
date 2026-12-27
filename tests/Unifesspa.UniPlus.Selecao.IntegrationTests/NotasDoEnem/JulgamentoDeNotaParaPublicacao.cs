namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

internal sealed record JulgamentoDeNotaParaPublicacao(
    RecursoApresentado Recurso, JulgamentoDeRecurso Julgamento, MotivoDeDecisao Motivo, DesignacaoNaBanca Presidencia)
{
    internal static async Task<JulgamentoDeNotaParaPublicacao> PrepararAsync(
        CascadingFixture fixture, WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario, Guid preliminar, FakeTimeProvider relogio)
    {
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        IServiceProvider servicos = escopo.ServiceProvider;
        RecursoApresentado recurso = await RecursoSobreNotaParaPublicacao.ApresentarAsync(servicos, cenario, preliminar, prazoExistente: true);
        PrazoDeRecurso prazo = await servicos.GetRequiredService<UniPlusDbContext>().PrazosDeRecurso.SingleAsync(p => p.Id == recurso.PrazoDeRecursoId);
        relogio.SetUtcNow(prazo.FimExclusivo.AddMinutes(1));
        AtoAutorizadoDaBanca ato = await AtoDaClassificacaoAsync(servicos, recurso.ProcessoSeletivoId);
        DesignacaoNaBanca[] lugares = await DesignarBancaAsync(fixture, recurso.ProcessoSeletivoId, ato);
        JulgamentoDeRecurso julgamento = await PrepararVotacaoAsync(servicos, recurso, ato, lugares, relogio.GetUtcNow());
        MotivoDeDecisao motivo = await GravarJulgamentoAsync(servicos, julgamento);
        DesignacaoNaBanca presidencia = lugares.Single(p => p.FuncaoNaBanca == FuncaoNaBanca.Presidencia);
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(fixture.Factory.Services, presidencia.Pessoa.ContaId,
            UnidadesDeTeste.Cga.OrigemId, PermissaoSelecao.RecursosJulgar.Codigo, PermissaoSelecao.RecursosPresidirJulgamento.Codigo);
        return new(recurso, julgamento, motivo, presidencia);
    }

    private static async Task<AtoAutorizadoDaBanca> AtoDaClassificacaoAsync(IServiceProvider servicos, Guid processo)
    {
        UniPlusDbContext banco = servicos.GetRequiredService<UniPlusDbContext>();
        VersaoConfiguracao versao = await banco.VersoesConfiguracao.AsNoTracking().SingleAsync(v => v.ProcessoSeletivoId == processo);
        ConfiguracaoPublicada configuracao = servicos.GetRequiredService<IRegistroCodecsEnvelope>().Reidratar(versao).ValorEsperado().Configuracao;
        Guid banca = configuracao.Cronograma.CronogramaFases.Single(f => f.Id == FaseDoResultadoDeTeste.Fase.Id).BancasRequeridas.Single().Id;
        return (await servicos.GetRequiredService<ResolvedorDoAtoDaBancaDaClassificacao>()
            .ResolverAsync(processo, FaseDoResultadoDeTeste.Fase.Id, banca, CancellationToken.None))!;
    }

    private static async Task<DesignacaoNaBanca[]> DesignarBancaAsync(CascadingFixture fixture, Guid processo, AtoAutorizadoDaBanca ato)
    {
        List<DesignacaoNaBanca> lugares = [];
        foreach (FuncaoNaBanca funcao in new[] { FuncaoNaBanca.Presidencia, FuncaoNaBanca.VicePresidencia, FuncaoNaBanca.Integrante })
        {
            PessoaDaBanca pessoa = new(TestAuthHandler.DefaultIssuer, $"julgamento-{Guid.NewGuid():N}");
            lugares.Add(await ProcessoDoEnemPublicadoDeTeste.DesignarAsync(fixture, (processo, ato), pessoa, funcao));
        }
        return [.. lugares];
    }

    private static async Task<MotivoDeDecisao> GravarJulgamentoAsync(IServiceProvider servicos, JulgamentoDeRecurso julgamento)
    {
        MotivoDeDecisao motivo = MotivoFicticioDeTeste.Novo(TipoMotivoDeDecisao.Classificacao, SentidoDoMotivo.Favoravel);
        UniPlusDbContext banco = servicos.GetRequiredService<UniPlusDbContext>();
        banco.AddRange(motivo, MotivoFicticioDeTeste.EscolhidoPara(julgamento, motivo));
        await servicos.GetRequiredService<IJulgamentosDeRecurso>().AdicionarAsync(julgamento);
        await banco.SaveChangesAsync();
        return motivo;
    }

    private static async Task<JulgamentoDeRecurso> PrepararVotacaoAsync(IServiceProvider servicos, RecursoApresentado recurso,
        AtoAutorizadoDaBanca ato, DesignacaoNaBanca[] lugares, DateTimeOffset agora)
    {
        ContextoDasNotasDaProposta contexto = (await servicos.GetRequiredService<LeituraDoContextoDasNotas>()
            .LerAsync(recurso.ProcessoSeletivoId, recurso.InscricaoId, agora, default)).ValorEsperado();
        NotaInformadaNaProposta[] notas = [.. AreaDoEnem.Todas.Select(area => new NotaInformadaNaProposta(
            ProcessoDoEnemPublicadoDeTeste.Edicao, area, 900m, SituacaoDaProvaNoEnem.Presente))];
        JulgamentoDeRecurso julgamento = JulgamentoDeRecurso.Abrir(recurso.ProcessoSeletivoId, recurso.InscricaoId, recurso.Decisoes[0].Decisao, agora);
        julgamento.Receber(recurso.Decisoes[0]);
        julgamento.Encaminhar(ato.Vinculos.BancaId, ato.VersaoConfiguracaoId, agora).ValorEsperado();
        Votar(julgamento, lugares, agora, new(notas), contexto);
        return julgamento;
    }

    private static void Votar(JulgamentoDeRecurso julgamento, DesignacaoNaBanca[] lugares, DateTimeOffset agora,
        PedidoDeProposta proposta, ContextoDasNotasDaProposta contexto)
    {
        AtuacaoNoJulgamento presidente = DecisaoDeRecursoSobreNotaDeTeste.Atuacao(lugares, FuncaoNaBanca.Presidencia, agora);
        AtuacaoNoJulgamento integrante = DecisaoDeRecursoSobreNotaDeTeste.Atuacao(lugares, FuncaoNaBanca.Integrante, agora);
        julgamento.Propor(presidente, proposta, contexto).ValorEsperado();
        julgamento.Votar(presidente, julgamento.PropostaAtual!.Id, SentidoDoMotivo.Favoravel).ValorEsperado();
        julgamento.Votar(integrante, julgamento.PropostaAtual.Id, SentidoDoMotivo.Favoravel).ValorEsperado();
        julgamento.Encerrar(presidente, julgamento.PropostaAtual.Id).ValorEsperado();
    }

    internal async Task<Guid> DecidirAsync(WebApplicationFactory<HostAssemblyMarker> host)
    {
        string rota = $"/api/selecao/processos-seletivos/{Recurso.ProcessoSeletivoId}/fases/{FaseDoResultadoDeTeste.Fase.Id}/bancas/{Julgamento.Encaminhamentos[^1].BancaId}/julgamentos-de-recurso/{Julgamento.Id}/decisao";
        using HttpClient cliente = host.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri(rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, Presidencia.Pessoa.ContaId);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        pedido.Content = JsonContent.Create(new { propostaId = Julgamento.PropostaAtual!.Id, motivoId = Motivo.Id, justificativa = "Justificativa fictícia." });
        JsonElement resposta = await CorpoAsync(await cliente.SendAsync(pedido), HttpStatusCode.Created);
        return resposta.GetProperty("id").GetGuid();
    }
}
