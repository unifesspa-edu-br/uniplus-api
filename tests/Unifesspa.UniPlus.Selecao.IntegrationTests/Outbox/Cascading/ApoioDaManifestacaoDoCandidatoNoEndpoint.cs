namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Inscreve candidatos fictícios em um processo publicado, grava prazos e confirmações e chama as rotas do candidato como cada um.
/// </summary>
internal sealed class ApoioDaManifestacaoDoCandidatoNoEndpoint(CascadingFixture fixture)
{
    /// <summary>Uma persona candidata, com a conta e o CPF que o token leva.</summary>
    internal sealed record Candidato(string Conta, string Cpf, string NumeroInscricao);

    internal static Candidato Persona(int posicao) =>
        new($"conta-candidata-{posicao}", PersonasDeTeste.Candidatas[posicao].Cpf, $"00000{posicao + 1}");

    /// <summary>O corpo da resposta aceita, que nunca fica em cache.</summary>
    internal static async Task<JsonDocument> CorpoAsync(HttpResponseMessage resposta)
    {
        using (resposta)
        {
            string corpo = await resposta.Content.ReadAsStringAsync();
            resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
            resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
            return JsonDocument.Parse(corpo);
        }
    }

    /// <summary>Grava a inscrição do candidato, com a oferta do processo na 1ª opção, na versão publicada.</summary>
    internal async Task<Guid> InscreverAsync(Guid processoId, Candidato candidato, SituacaoInscricao situacao = SituacaoInscricao.Enviada)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        FormularioDaInscricao formulario = Formulario(
            await VersaoAsync(db, processoId), await OfertaAsync(db, processoId), Cpf.Criar(candidato.Cpf).Value!);
        CancelamentoDaInscricao? cancelamento = situacao == SituacaoInscricao.Cancelada
            ? CancelamentoDaInscricao.Reidratar(DateTimeOffset.UtcNow, candidato.Conta, CancelamentoDaInscricao.MotivoPadraoDoCancelamento)
            : null;
        Inscricao inscricao = Inscricao.Reidratar(Guid.CreateVersion7(), processoId,
            TitularDaInscricao.Reidratar(Cpf.Criar(candidato.Cpf).Value!, candidato.Conta, TestAuthHandler.DefaultIssuer),
            EstadoDaInscricao.Reidratar(situacao, situacao == SituacaoInscricao.Rascunho ? null : candidato.NumeroInscricao, cancelamento),
            formulario, 1, new DatasDeGravacaoDaInscricao(default, null));
        await escopo.ServiceProvider.GetRequiredService<IInscricaoRepository>().AdicionarAsync(inscricao);
        await escopo.ServiceProvider.GetRequiredService<IUnitOfWork>().SalvarAlteracoesAsync();
        return inscricao.Id;
    }

    /// <summary>Grava na chamada um prazo direto no banco, porque a rota da equipe não é o que se prova aqui.</summary>
    internal async Task<PrazoDaManifestacaoDeInteresse> DefinirPrazoAsync(
        Guid processoId, DateTimeOffset inicio, DateTimeOffset fim, int chamada = 1)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        PrazoDaManifestacaoDeInteresse prazo = PrazoDaManifestacaoDeInteresse.Definir(processoId, await VersaoAsync(db, processoId),
            await ApoioDoPrazoDaManifestacaoNoEndpoint.ChaveDaHabilitacaoAsync(db, processoId),
            new(NumeroDaChamada.Criar(chamada).Value!, PeriodoDaManifestacao.Criar(inicio, fim).Value!), "conta-da-equipe", inicio);
        db.PrazosDaManifestacaoDeInteresse.Add(prazo);
        await db.SaveChangesAsync();
        return prazo;
    }

    /// <summary>Grava a confirmação da inscrição no início do prazo, ou nos minutos seguintes.</summary>
    internal async Task<ManifestacaoDeInteresseRecebida> ConfirmarNoBancoAsync(
        PrazoDaManifestacaoDeInteresse prazo, Guid inscricaoId, Candidato candidato, int minutos = 0)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ManifestacaoDeInteresseRecebida confirmacao = ManifestacaoDeInteresseRecebida.Registrar(
            prazo, inscricaoId, candidato.Conta, prazo.Inicio.AddMinutes(minutos));
        db.ManifestacoesDeInteresse.Add(confirmacao);
        await db.SaveChangesAsync();
        return confirmacao;
    }

    internal async Task<IReadOnlyList<ManifestacaoDeInteresseRecebida>> ConfirmacoesAsync(Guid processoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().ManifestacoesDeInteresse.AsNoTracking()
            .Where(confirmacao => confirmacao.ProcessoSeletivoId == processoId).ToListAsync();
    }

    internal async Task<HttpResponseMessage> ConsultarAsync(Guid processoId, Candidato? candidato)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Get, Rota(processoId));
        return await EnviarAsync(pedido, candidato);
    }

    internal Task<HttpResponseMessage> ConfirmarAsync(Guid processoId, Candidato? candidato) => ConfirmarAsync(processoId, candidato, 1);

    internal async Task<HttpResponseMessage> ConfirmarAsync(Guid processoId, Candidato? candidato, int? chamada)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Post, Rota(processoId));
        pedido.Content = JsonContent.Create(new { numeroDaChamada = chamada });
        return await EnviarAsync(pedido, candidato);
    }

    private static Uri Rota(Guid processoId) =>
        new($"/api/selecao/processos-seletivos/{processoId}/inscricao/manifestacao-de-interesse", UriKind.Relative);

    private async Task<HttpResponseMessage> EnviarAsync(HttpRequestMessage pedido, Candidato? candidato)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        if (candidato is not null)
        {
            pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
            pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, candidato.Conta);
            pedido.Headers.TryAddWithoutValidation(TestAuthHandler.CpfHeader, candidato.Cpf);
        }

        return await cliente.SendAsync(pedido);
    }

    private static Task<Guid> VersaoAsync(UniPlusDbContext db, Guid processoId) =>
        db.VersoesConfiguracao.Where(versao => versao.ProcessoSeletivoId == processoId)
            .OrderByDescending(static versao => versao.NumeroVersao).Select(static versao => versao.Id).FirstAsync();

    private static async Task<Guid> OfertaAsync(UniPlusDbContext db, Guid processoId) =>
        (await db.ProcessosSeletivos.AsNoTracking().Include(processo => processo.DistribuicaoVagas).SingleAsync(processo => processo.Id == processoId))
            .DistribuicaoVagas.First().OfertaCursoOrigemId;

    private static FormularioDaInscricao Formulario(Guid versaoId, Guid ofertaId, Cpf cpf)
    {
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(ofertaId, null),
            new Dictionary<string, JsonElement>(StringComparer.Ordinal) { ["CPF"] = JsonSerializer.SerializeToElement(cpf.Valor) },
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(StringComparer.Ordinal), []);
        Dictionary<string, DefinicaoDaResposta> definicoes = new(StringComparer.Ordinal)
        {
            ["CPF"] = new(TipoDoValorDeResposta.Texto, Multivalorado: false, Identificador: true),
        };
        return FormularioDaInscricao.Reidratar(versaoId, preenchimento, new Dictionary<string, JsonElement>(StringComparer.Ordinal),
            definicoes, FormulariosDoProcessoDeTeste.Produtores(["CPF"], []));
    }
}
