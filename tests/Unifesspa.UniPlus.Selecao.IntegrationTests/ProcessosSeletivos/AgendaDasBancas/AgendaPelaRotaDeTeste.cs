namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using Chamada = Unifesspa.UniPlus.Ingresso.Domain.Entities.Chamada;

/// <summary>Uma pessoa que usa a agenda da banca pela API, com as permissões e a designação que o teste lhe dá.</summary>
internal sealed class AgendaPelaRotaDeTeste(
    MonolitoPostgresFixtureBase<CascadingApiFactory> fixture, WebApplicationFactory<HostAssemblyMarker> host, CenarioDeDesignacaoParaAutorizacao cenario, VinculosDaBanca banca) : IAsyncDisposable
{
    internal const string Sessoes = "sessoes";
    internal const string SemSessao = "convocacoes-sem-sessao";
    internal const string Resumo = "resumo-das-sessoes";
    internal const string LinkDaEntrevista = "https://salas.example.org/entrevista";
    internal const string LinkDaDiscussao = "https://salas.example.org/discussao";
    internal static readonly DateTimeOffset Inicio = DateTimeOffset.UtcNow.AddDays(10);

    internal string Conta { get; private set; } = NovaConta();
    internal Guid ChamadaId { get; } = Guid.CreateVersion7();
    internal CenarioDeDesignacaoParaAutorizacao Cenario => cenario;
    internal VinculosDaBanca Banca => banca;
    internal IServiceProvider Servicos => host.Services;

    internal IEnumerable<RegistroDecisaoAcesso> Registros =>
        host.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados.Where(registro => registro.AtorContaId == Conta);

    /// <summary>
    /// A API com o envio dos documentos terminado anteontem e, se pedido, com o registro de acesso fora do ar, para tudo ou só para um
    /// tipo de dado.
    /// </summary>
    internal static Task<AgendaPelaRotaDeTeste> CriarAsync(ApisDaAgenda apis, CascadingFixture fixture, bool porVideoconferencia = false,
        bool registroForaDoAr = false, bool comSegundaBanca = false, string? tipoSemRegistro = null, bool bancaVazia = false)
    {
        WebApplicationFactory<HostAssemblyMarker> host = apis.Obter((registroForaDoAr, tipoSemRegistro), () => fixture.Factory.WithWebHostBuilder(
            construtor => construtor.ConfigureServices(servicos => TrocarServicos(servicos, fixture, registroForaDoAr, tipoSemRegistro))));
        return CriarNoHostAsync(fixture, host, porVideoconferencia, comSegundaBanca, bancaVazia);
    }

    internal static async Task<AgendaPelaRotaDeTeste> CriarNoHostAsync(MonolitoPostgresFixtureBase<CascadingApiFactory> fixture,
        WebApplicationFactory<HostAssemblyMarker> host, bool porVideoconferencia = false, bool comSegundaBanca = false, bool bancaVazia = false)
    {
        CenarioDeDesignacaoParaAutorizacao cenario =
            await AgendaDasBancasNoBancoDeTeste.PublicarAsync(
                () => AssuncaoPelaRotaDeTeste.CriarContexto(fixture), porVideoconferencia, comSegundaBanca);
        VinculosDaBanca banca = await cenario.BancaDaEtapaAsync();
        if (!bancaVazia) await AgendaDasBancasNoBancoDeTeste.CompletarBancaAsync(cenario, banca);
        return new(fixture, host, cenario, banca);
    }

    private static void TrocarServicos(IServiceCollection servicos, CascadingFixture fixture, bool registroForaDoAr, string? tipoSemRegistro)
    {
        servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IChamadasPublicadasReader>(
            new EnvioTerminadoAnteontem(() => AssuncaoPelaRotaDeTeste.CriarContexto(fixture))));
        if (registroForaDoAr) servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IRegistroOperacionalRestrito, RegistroQueFalha>());
        if (tipoSemRegistro is not null) SemRegistroDoTipo(servicos, tipoSemRegistro);
    }

    /// <summary>Daqui em diante os pedidos são de outra pessoa, ainda sem permissão nem designação.</summary>
    internal void EntrarOutraPessoa() => Conta = NovaConta();

    /// <summary>Daqui em diante os pedidos são de quem já entrou antes, com o que lhe foi concedido.</summary>
    internal void VoltarA(string conta) => Conta = conta;

    internal Task ConcederAsync(params PermissaoSelecao[] permissoes) => ConcederNaUnidadeAsync(UnidadesDeTeste.Ceps.OrigemId, permissoes);

    /// <summary>Concede, na unidade da fase, as permissões de um perfil que a instalação cria.</summary>
    internal Task ConcederPerfilAsync(string perfil) => ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(
        fixture.Factory.Services, Conta, UnidadesDeTeste.Ceps.OrigemId, PerfisDeOperacaoDoRepositorio.PermissoesDo(perfil));

    internal Task ConcederNaUnidadeAsync(Guid unidadeId, params PermissaoSelecao[] permissoes) => ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(
        fixture.Factory.Services, Conta, unidadeId, [.. permissoes.Select(static permissao => permissao.Codigo)]);

    /// <summary>Designa a pessoa à banca dos pedidos ou à informada.</summary>
    internal Task<DesignacaoNaBanca> DesignarAsync(FuncaoNaBanca funcao = FuncaoNaBanca.Integrante, VinculosDaBanca? em = null) =>
        funcao == FuncaoNaBanca.Presidencia
            ? AgendaDasBancasNoBancoDeTeste.DesignarPresidenciaAsync(cenario, em ?? banca, new(TestAuthHandler.DefaultIssuer, Conta))
            : cenario.DesignarAsync(em ?? banca, new PessoaDaBanca(TestAuthHandler.DefaultIssuer, Conta), funcao);

    /// <summary>A pessoa com a permissão de conduzir na unidade da fase e a função informada na banca.</summary>
    internal async Task HabilitarParaConduzirAsync(FuncaoNaBanca funcao, VinculosDaBanca? em = null)
    {
        await ConcederAsync(PermissaoSelecao.SessoesDaBancaConduzir);
        await DesignarAsync(funcao, em);
    }

    /// <summary>A pessoa, vice-presidente da banca, substitui desde ontem quem a preside.</summary>
    internal async Task SubstituirAPresidenciaAsync()
    {
        DesignacaoNaBanca presidencia = await AgendaDasBancasNoBancoDeTeste.DesignarPresidenciaAsync(cenario, banca, new("emissor-de-outra", NovaConta()));
        DesignacaoNaBanca substituta = await DesignarAsync(FuncaoNaBanca.VicePresidencia);
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        cenario.Contexto.Add(SubstituicaoNaBanca.Criar(banca.BancaId, presidencia.Id, substituta.Id,
            PeriodoDaSubstituicao.Criar(agora.AddDays(-1), agora.AddDays(30)), presidencia.Pessoa, TextoSensivelCifrado.Reidratar([1, 2, 3]), agora));
        await cenario.Contexto.SaveChangesAsync();
    }

    /// <summary>A pessoa designada à banca, com a permissão de consultar na unidade da fase.</summary>
    internal async Task HabilitarParaConsultarAsync()
    {
        await ConcederAsync(PermissaoSelecao.SessoesDaBancaConsultar);
        await DesignarAsync();
    }

    internal Task<ConvocacaoDaChamada> NovaConvocacaoAsync(Guid? chamadaId = null) =>
        AgendaDasBancasNoBancoDeTeste.EncaminharNaChamadaAsync(cenario, banca.BancaId, chamadaId ?? ChamadaId);

    internal async Task<(ConvocacaoDaChamada Convocacao, Guid ChamadaId)> NovaConvocacaoComChamadaAsync(int numero)
    {
        ConvocacaoDaChamada pessoa = await EncaminhamentosDeTeste.ConvocarAsync(cenario);
        Chamada chamada = await GravarChamadaAsync(pessoa.InscricaoId, numero);
        ConvocacaoDaChamada convocacao = pessoa with { Id = chamada.Convocacoes.Single().Id };
        NumeroDaChamada numeroDaChamada = NumeroDaChamada.Criar(numero).Value
            ?? throw new InvalidOperationException("Número da chamada inválido.");
        EncaminhamentoDaConvocacao encaminhamento = EncaminhamentoDaConvocacao.Criar(
            new(chamada.Id, numeroDaChamada, cenario.ProcessoId, cenario.VersaoId), convocacao, banca.BancaId, banca.BancaId, DateTimeOffset.UtcNow);
        cenario.Contexto.AddRange(encaminhamento, AvaliacaoDaConvocacao.Do(encaminhamento));
        await cenario.Contexto.SaveChangesAsync();
        return (convocacao, chamada.Id);
    }

    private async Task<Chamada> GravarChamadaAsync(Guid inscricaoId, int numero)
    {
        Guid processo = cenario.ProcessoId;
        Guid oferta = await cenario.Contexto.Set<ConfiguracaoDistribuicaoVagas>().AsNoTracking()
            .Where(item => item.ProcessoSeletivoId == processo).Select(item => item.OfertaCursoOrigemId).SingleAsync();
        string fase = await EnvioTerminadoAnteontem.ChaveDaFaseAsync(cenario.Contexto, processo, CancellationToken.None);
        Result<ChaveLocal> chave = ChaveLocal.Criar(fase);
        chave.IsSuccess.Should().BeTrue();
        Result<Chamada> criacao = Chamada.Criar(processo, chave.Value, cenario.VersaoId, numero, ProcessoComHabilitacaoDeTeste.InicioDoEnvio,
            ProcessoComHabilitacaoDeTeste.FimDoEnvio, ProcessoComHabilitacaoDeTeste.InicioDoEnvio.AddDays(-1));
        Chamada chamada = criacao.Value ?? throw new InvalidOperationException("Chamada inválida.");
        await ProcessoComHabilitacaoDeTeste.GravarChamadaAsync(cenario.Contexto, chamada,
            () => ProcessoComHabilitacaoDeTeste.Grupo(oferta, "AC"), [inscricaoId]);
        return chamada;
    }

    /// <summary>Marca pela API uma sessão com a convocação informada, na forma que a banca declara, e devolve o identificador dela.</summary>
    internal async Task<Guid> AgendarAsync(Guid convocacaoId, bool porVideoconferencia = false, DateTimeOffset? inicio = null, Guid? chamadaId = null)
    {
        using HttpResponseMessage resposta = await GravarAsync(Sessoes, PedidoDeSessao(convocacaoId, porVideoconferencia, inicio, chamadaId));
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        return (await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta)).GetProperty("id").GetGuid();
    }

    /// <summary>Põe na sessão, direto no banco, os dois links cifrados com a chave da API.</summary>
    internal async Task GravarLinksAsync(Guid sessaoId)
    {
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
        ICifradorDeLinkDaSala cifrador = escopo.ServiceProvider.GetRequiredService<ICifradorDeLinkDaSala>();
        LinkDaSalaCifrado daEntrevista = await cifrador.CifrarAsync(LinkDaSala.Ler(LinkDaEntrevista)!, CancellationToken.None);
        LinkDaSalaCifrado daDiscussao = await cifrador.CifrarAsync(LinkDaSala.Ler(LinkDaDiscussao)!, CancellationToken.None);
        await AgendaDasBancasNoBancoDeTeste.GravarLinksAsync(cenario.Contexto, sessaoId, daEntrevista.ParaBytes(), daDiscussao.ParaBytes());
    }

    /// <summary>Quem pedia sai, e a inscrição passa a ser da pessoa que entra, com o CPF que o token de teste traz.</summary>
    internal async Task EntrarComoAPessoaAsync(Guid inscricaoId)
    {
        EntrarOutraPessoa();
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
        CalculadorDoIndiceCegoDoCpf indice = escopo.ServiceProvider.GetRequiredService<CalculadorDoIndiceCegoDoCpf>();
        InscricaoRecord inscricao = await cenario.Contexto.Inscricoes.SingleAsync(gravada => gravada.Id == inscricaoId);
        inscricao.CpfIndice = await indice.ComputarAsync(TestAuthHandler.CpfPadrao, CancellationToken.None);
        (inscricao.EmissorToken, inscricao.ContaId) = (TestAuthHandler.DefaultIssuer, Conta);
        await cenario.Contexto.SaveChangesAsync();
    }

    internal object PedidoDeSessao(Guid convocacaoId, bool porVideoconferencia = false, DateTimeOffset? inicio = null, Guid? chamadaId = null) => new
    {
        chamadaId = chamadaId ?? ChamadaId,
        inicio = inicio ?? Inicio,
        termino = (inicio ?? Inicio).AddHours(1),
        local = porVideoconferencia ? null : "Sala 3 do prédio de teste",
        participantes = new[] { new { convocacaoId } },
    };

    internal string Rota(string caminho, Guid? processoId = null) => RotaNaBanca(banca, caminho, processoId);

    internal string RotaNaBanca(VinculosDaBanca lugar, string caminho, Guid? processoId = null) => LeituraPelaRotaDeTeste.RotaDe(
        processoId ?? cenario.ProcessoId, lugar.FaseId, lugar.EtapaId!.Value, lugar.BancaId, caminho);

    internal Task<HttpResponseMessage> ObterAsync(string caminho) => EnviarAsync(HttpMethod.Get, Rota(caminho));

    /// <summary>As bancas cuja agenda a pessoa pode abrir, como a consulta das capacidades as devolve.</summary>
    internal async Task<JsonElement[]> BancasComSessoesAsync()
    {
        using HttpResponseMessage resposta = await EnviarAsync(
            HttpMethod.Get, $"/api/selecao/processos-seletivos/{cenario.ProcessoId}/capacidades-na-banca");
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return [.. (await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta)).GetProperty("bancasComSessoes").EnumerateArray()];
    }

    internal Task<HttpResponseMessage> GravarAsync(string caminho, object corpo, string? ifMatch = null, string? chave = null,
        VinculosDaBanca? em = null) =>
        EnviarAsync(HttpMethod.Post, RotaNaBanca(em ?? banca, caminho), corpo, pedido =>
        {
            pedido.Headers.TryAddWithoutValidation("Idempotency-Key", chave ?? Guid.NewGuid().ToString());
            if (ifMatch is not null) pedido.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        });

    internal async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string rota, object? corpo = null,
        Action<HttpRequestMessage>? completar = null, bool autenticada = true)
    {
        using HttpClient cliente = host.CreateClient();
        using HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        if (corpo is not null) pedido.Content = JsonContent.Create(corpo);
        if (autenticada)
        {
            pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
            pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, Conta);
        }

        completar?.Invoke(pedido);
        return await cliente.SendAsync(pedido);
    }

    /// <summary>O corpo da resposta 200 do tipo informado, depois de conferir que ela não se guarda.</summary>
    internal async Task<JsonElement> CorpoAsync(string caminho, string tipo)
    {
        using HttpResponseMessage resposta = await ObterAsync(caminho);
        return await CorpoAsync(resposta, HttpStatusCode.OK, tipo);
    }

    internal static async Task<JsonElement> CorpoAsync(HttpResponseMessage resposta, HttpStatusCode status, string tipo)
    {
        resposta.StatusCode.Should().Be(status, await resposta.Content.ReadAsStringAsync());
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        resposta.Content.Headers.ContentType!.MediaType.Should().Be($"application/vnd.uniplus.{tipo}.v1+json");
        return await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta);
    }

    public ValueTask DisposeAsync() => cenario.DisposeAsync();

    private static void SemRegistroDoTipo(IServiceCollection servicos, string tipo) =>
        servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IRegistroOperacionalRestrito>(
            sp => new RegistroSemUmTipo(sp.GetRequiredService<RegistroDeDecisoesDeTeste>(), tipo)));

    private static string NovaConta() => $"pessoa.ficticia.{Guid.NewGuid():N}";

    private sealed class RegistroSemUmTipo(IRegistroOperacionalRestrito registro, string tipo) : IRegistroOperacionalRestrito
    {
        public Task RegistrarAsync(IReadOnlyList<RegistroDecisaoAcesso> registros, CancellationToken cancellationToken) =>
            registros.Any(gravado => gravado.ResourceTipo == tipo)
                ? throw new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("o registro não pôde ser gravado"))
                : registro.RegistrarAsync(registros, cancellationToken);
    }

    private sealed class RegistroQueFalha : IRegistroOperacionalRestrito
    {
        public Task RegistrarAsync(IReadOnlyList<RegistroDecisaoAcesso> registros, CancellationToken cancellationToken) =>
            throw new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("o registro não pôde ser gravado"));
    }
}
