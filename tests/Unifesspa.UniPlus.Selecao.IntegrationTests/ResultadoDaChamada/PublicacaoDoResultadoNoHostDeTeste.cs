namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using System.Security.Claims;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessoComHabilitacaoDeTeste;

/// <summary>
/// As chamadas prontas para publicar e o comando que as publica, enviado ao host num relógio logo depois do fim do envio, que o calendário
/// de dias úteis do processo cobre.
/// </summary>
internal sealed class PublicacaoDoResultadoNoHostDeTeste(
    CascadingFixture fixture, ResultadoDaChamadaNoHostDeTeste dados, WebApplicationFactory<HostAssemblyMarker> api)
{
    internal const string Assinante = "Presidente de teste";
    internal static readonly DateTimeOffset Agora = FimDoEnvio.AddDays(1);

    private PareceresDaChamadaDeTeste? _ultimaBanca;

    internal ListaAssinadaNoHostDeTeste Listas => new(dados, api);

    /// <summary>Convoca as pessoas, que enviaram e foram à banca documental; as primeiras têm parecer.</summary>
    internal Task<ConvocadosDaChamadaDeTeste> ConvocarAsync(int numero, int pessoas, int comParecer) => dados.NoBancoComCifraAsync(async (db, cifrador) =>
    {
        BancaRequerida banca = dados.Fase.BancasRequeridas.Single(static banca => banca.Tipo.Codigo == TipoDeBanca.AnaliseDocumental);
        ConvocadosDaChamadaDeTeste convocados = await ConvocadosDaChamadaDeTeste.ConvocarAsync(db, dados.Processo, numero, pessoas);
        PareceresDaChamadaDeTeste pareceres =
            await PareceresDaChamadaDeTeste.CriarAsync(db, cifrador, convocados, banca, dados.Fase.TipoFaseOrigemId);
        _ultimaBanca = pareceres;
        foreach ((int posicao, ConvocadoDeTeste convocado) in convocados.Pessoas.Index())
        {
            await convocados.EnviarAsync(convocado);
            await (posicao < comParecer ? pareceres.IndeferirAsync(convocado, $"9.{posicao + 1}") : convocados.EncaminharAsync(convocado, banca.Id));
        }

        return convocados;
    });

    /// <summary>O motivo de indeferimento que o edital publicou para a banca da última chamada convocada.</summary>
    internal Guid MotivoDaUltimaBanca => _ultimaBanca!.MotivoId;

    /// <summary>A banca da última chamada convocada troca, na sessão de banco do escopo, o parecer de quem já o tinha.</summary>
    internal Task SubstituirParecerAsync(IServiceProvider escopo, ConvocadoDeTeste convocado) =>
        _ultimaBanca!.SubstituirParecerAsync(
            escopo.GetRequiredService<UniPlusDbContext>(), escopo.GetRequiredService<ICifradorDoParecer>(), convocado);

    /// <summary>Convoca uma pessoa que enviou e tem parecer, e a inscrição dada, que não enviou.</summary>
    internal Task<ConvocadosDaChamadaDeTeste> ConvocarComQuemNaoEnviouAsync(int numero, Guid inscricaoId) =>
        dados.NoBancoComCifraAsync(async (db, cifrador) =>
        {
            BancaRequerida banca = dados.Fase.BancasRequeridas.Single(static banca => banca.Tipo.Codigo == TipoDeBanca.AnaliseDocumental);
            ConvocadosDaChamadaDeTeste convocados = await ConvocadosDaChamadaDeTeste.ConvocarAsync(
                db, dados.Processo, numero, pessoas: 1, jaInscrita: inscricaoId);
            PareceresDaChamadaDeTeste pareceres =
                await PareceresDaChamadaDeTeste.CriarAsync(db, cifrador, convocados, banca, dados.Fase.TipoFaseOrigemId);
            ConvocadoDeTeste enviou = convocados.Pessoas.Single(pessoa => pessoa.InscricaoId != inscricaoId);
            await convocados.EnviarAsync(enviou);
            await pareceres.IndeferirAsync(enviou, "9.1");
            return convocados;
        });

    /// <summary>Um cliente do host no mesmo instante da publicação, dentro do prazo do recurso.</summary>
    internal HttpClient CriarCliente() => api.CreateClient();

    /// <summary>O texto do ato enviado para a fase: quem publica só na unidade da fase não usa o arquivo da unidade dona do processo.</summary>
    internal async Task<Guid> DocumentoAsync()
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendenteDaFase(
            dados.Processo.Id, dados.Fase.Id, "resultado.pdf", TiposDeMidiaDeArquivo.Pdf, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        new DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, new string('d', 64), TimeProvider.System).IsSuccess.Should().BeTrue();
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        db.DocumentosAPublicar.Add(documento);
        await db.SaveChangesAsync();
        return documento.Id;
    }

    internal async Task<Result<AtoPublicadoDto>> PublicarAsync(Guid chamadaId) => await EnviarAsync(await PedidoProntoAsync(chamadaId));

    /// <summary>Publica sem preparar a lista, que não pode ser pedida enquanto falta avaliação.</summary>
    internal async Task<Result<AtoPublicadoDto>> PublicarSemListaAsync(Guid chamadaId) =>
        await EnviarAsync(Pedido(chamadaId, await DocumentoAsync()));

    /// <summary>O pedido com o texto do ato e a lista assinada, que exige todas as avaliações concluídas.</summary>
    internal async Task<PublicarResultadoPreliminarDaChamadaCommand> PedidoProntoAsync(Guid chamadaId) =>
        Pedido(chamadaId, await DocumentoAsync(), await Listas.ProntaAsync(chamadaId));

    /// <summary>Envia o comando ao host em nome da conta.</summary>
    internal async Task<Result<AtoPublicadoDto>> EnviarAsync(
        PublicarResultadoPreliminarDaChamadaCommand comando, string conta = ResultadoDaChamadaNoHostDeTeste.PublicaNoCga)
    {
        await using AsyncServiceScope escopo = api.Services.CreateAsyncScope();
        DefinirIdentidade(escopo.ServiceProvider, conta);
        return await escopo.ServiceProvider.GetRequiredService<ICommandBus>().Send(comando);
    }

    internal async Task<Result<AtoPublicadoDto>> PublicarDefinitivoAsync(Guid chamadaId)
    {
        Guid produto = dados.Fase.Produtos.Single(static item => item.Papel == PapelDaPublicacaoPrevista.Definitivo).Id;
        PublicarResultadoDefinitivoDaChamadaCommand comando = new(
            dados.Processo.Id, chamadaId, produto, "6/2026", new DateOnly(2026, 2, 11), Assinante, await DocumentoAsync(), true);
        await using AsyncServiceScope escopo = api.Services.CreateAsyncScope();
        DefinirIdentidade(escopo.ServiceProvider, ResultadoDaChamadaNoHostDeTeste.PublicaNoCga);
        return await escopo.ServiceProvider.GetRequiredService<ICommandBus>().Send(comando);
    }

    /// <summary>Publica pela rota do item do edital, que não diz de qual chamada é o resultado.</summary>
    internal async Task<HttpResponseMessage> PublicarPelaRotaDoItemAsync(Guid produtoId)
    {
        using HttpClient cliente = api.CreateClient();
        using HttpRequestMessage pedido = EnvioPelaUnidadeDaFaseDeTeste.Pedido(
            HttpMethod.Post,
            ResultadoDaChamadaNoHostDeTeste.PublicaNoCga,
            $"/api/selecao/processos-seletivos/{dados.Processo.Id}/produtos-previstos/{produtoId}/publicacoes",
            ApoioDasRecusasJuntasDosAtos.CamposDoItem(await DocumentoAsync()));
        return await cliente.SendAsync(pedido);
    }

    /// <param name="lista">A lista assinada; sem ela, o pedido não a informa.</param>
    internal PublicarResultadoPreliminarDaChamadaCommand Pedido(Guid chamadaId, Guid documento, ListaDaChamadaAssinada? lista = null) => new(
        dados.Processo.Id, chamadaId, dados.Preliminar.Id, "5/2026", new DateOnly(2026, 2, 11), documento,
        PoliticaDeDivulgacaoConfirmada: true, lista?.DocumentoId, lista?.Assinados);

    /// <summary>A conta logada vem da requisição: o host não aceita trocar o serviço que a lê.</summary>
    internal static void DefinirIdentidade(IServiceProvider servicos, string conta)
    {
        DefaultHttpContext requisicao = new() { RequestServices = servicos };
        requisicao.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("sub", conta), new Claim("iss", TestAuthHandler.DefaultIssuer), new Claim("jti", Guid.NewGuid().ToString())], "Test"));
        servicos.GetRequiredService<IHttpContextAccessor>().HttpContext = requisicao;
    }
}
