namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Chamadas;

using System.Net.Http.Headers;
using System.Net.Http.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Processo publicado com a fase de habilitação organizada em chamadas, duas inscrições enviadas e uma pessoa com as
/// permissões de publicar chamadas e de conferir quem é convocado, na unidade da fase.
/// </summary>
internal sealed partial class CenarioDaPublicacaoDeChamada : IAsyncDisposable
{
    public const string ContaComPermissao = "conta-que-publica-chamadas";
    public const string PrimeiroNumero = "000901";
    public const string SegundoNumero = "000902";

    /// <summary>Tudo o que a publicação exige na unidade da fase, na ordem em que confere.</summary>
    public static readonly IReadOnlyList<string> PermissoesDePublicar =
    [
        "ingresso:chamadas:publicar",
        "ingresso:chamadas:consultar",
        "selecao:documentos-da-fase:publicar",
        "ingresso:convocacoes:consultar",
        "ingresso:dados-identificadores:consultar",
        "ingresso:dados-sensiveis:consultar",
    ];

    public static readonly DateTimeOffset Agora = ApoioDaRetificacaoDeFases.Inicio.AddDays(4);

    private readonly WebApplicationFactory<HostAssemblyMarker> _host;
    private readonly HttpClient _cliente;
    private Guid _ofertaCursoId;
    private Guid _unidadeDaFaseId;
    private string _modalidadeCodigo = string.Empty;

    private CenarioDaPublicacaoDeChamada(
        CascadingFixture fixture, CenarioDaRetificacaoAtomica publicado, IClassificacaoDefinitivaPublicada? resultado)
    {
        Publicado = publicado;
        _host = fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
        {
            servicos.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(Retencao, Falha));
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(publicado.Relogio!));
            servicos.TrocarServicoDeTeste(FaseLida.SobreALeituraDeProducao(servicos));
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IConsultaDoVinculoAtivo>(Academico));
            if (resultado is not null)
            {
                servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton(resultado));
            }
        }));
        _cliente = _host.CreateClient();
    }

    public CenarioDaRetificacaoAtomica Publicado { get; }

    public RetencaoAposGravarAChamada Retencao { get; } = new();

    /// <summary>O que o teste muda na versão lida do edital; sem mudança, vale o edital publicado.</summary>
    public FaseLidaDeTeste FaseLida { get; } = new();

    /// <summary>O sistema acadêmico, que não responde enquanto o teste não diz o que responder.</summary>
    public SistemaAcademicoDeTeste Academico { get; } = new();

    public FalhaAposGravarAChamada Falha { get; } = new();

    public IServiceProvider Servicos => _host.Services;

    public Guid FaseId { get; private set; }

    /// <summary>Outra fase do mesmo processo, conduzida pela mesma unidade.</summary>
    public Guid OutraFaseId { get; private set; }

    public Guid UnidadeDaFaseId => _unidadeDaFaseId;

    public Guid PrimeiraInscricaoId { get; private set; }

    public Guid SegundaInscricaoId { get; private set; }

    /// <summary>O ato que sai com a chamada.</summary>
    public ConvocacaoDoCenario Convocacao { get; private set; } = null!;

    /// <summary>O resultado montado pelo teste; nulo quando o host lê o de produção.</summary>
    public ResultadoDefinitivoDeTeste? Resultado { get; private set; }

    public Guid OfertaCursoId => _ofertaCursoId;

    public string ModalidadeCodigo => _modalidadeCodigo;

    /// <param name="resultado">O resultado definitivo que o host lê; sem ele, vale a leitura de produção.</param>
    /// <param name="pessoasDaReservaPorVaga">O cadastro de reserva da 1ª chamada; zero deixa o processo sem reserva.</param>
    /// <param name="bancasDaFase">As bancas que o edital declara na fase das chamadas; sem elas, a fase não tem banca.</param>
    public static async Task<CenarioDaPublicacaoDeChamada> CriarAsync(
        CascadingFixture fixture, string nome, IClassificacaoDefinitivaPublicada? resultado = null, int pessoasDaReservaPorVaga = 0,
        IReadOnlyList<BancaRequerida>? bancasDaFase = null)
    {
        await TiposDeAtoSeeder.SemearTiposAsync(fixture.Factory.Services, [(ConvocacaoDoCenario.TipoDoAto, "Convocação", false)]);
        CenarioDaRetificacaoAtomica publicado = await CenarioDaRetificacaoAtomica.PublicadoComOpcoesAsync(
            fixture, Opcoes(nome, pessoasDaReservaPorVaga, bancasDaFase), Agora);
        CenarioDaPublicacaoDeChamada cenario = new(fixture, publicado, resultado);
        await cenario.LerConfiguracaoAsync();
        cenario.Convocacao = await ConvocacaoDoCenario.PrepararAsync(cenario.Servicos, publicado.ProcessoId, cenario.FaseId);
        cenario.PrimeiraInscricaoId = await cenario.SemearInscricaoAsync(
            PersonasDeTeste.FernandaDrumond, "conta-fernanda-drumond", Enviada(PrimeiroNumero), RespostasDaFernanda());
        cenario.SegundaInscricaoId = await cenario.SemearInscricaoAsync(
            PersonasDeTeste.KevinCarvalho, "conta-kevin-carvalho", Enviada(SegundoNumero), RespostasDoKevin());
        await cenario.ConcederAsync();
        return cenario;
    }

    /// <summary>Grava a inscrição que foi enviada, recebeu número e depois foi cancelada pela própria pessoa.</summary>
    public Task<Guid> SemearCanceladaAsync(string numero) => SemearInscricaoAsync(
        PersonasDeTeste.ErickIsaacRamos, "conta-erick-ramos",
        EstadoDaInscricao.Reidratar(
            SituacaoInscricao.Cancelada, numero, CancelamentoDaInscricao.Reidratar(Agora.AddDays(-1), "conta-erick-ramos", "Desistência")),
        []);

    public Task<HttpResponseMessage> PublicarAsync(
        object pedido, string? chave = null, string? conta = ContaComPermissao, Guid? faseId = null) =>
        EnviarAsync(_cliente, RotaDasChamadas(faseId ?? FaseId), pedido, chave, conta);

    public Task<HttpResponseMessage> ProrrogarAsync(
        Guid chamadaId, object pedido, string? chave = null, string? conta = ContaComPermissao, Guid? faseId = null) =>
        EnviarAsync(_cliente, $"{RotaDasChamadas(faseId ?? FaseId)}/{chamadaId}/prorrogacoes", pedido, chave, conta);

    public Task<HttpResponseMessage> ConsultarAsync(
        string caminho = "", string conta = ContaComPermissao, Guid? faseId = null, HttpClient? cliente = null) =>
        ConsultarAsync(cliente ?? _cliente, $"{RotaDasChamadas(faseId ?? FaseId)}{caminho}", conta);

    public WebApplicationFactory<HostAssemblyMarker> HostComTransacoesDoPedido(string rota) => TransacoesDoPedido.Instalar(_host, rota);

    /// <summary>A consulta num host em que o registro do acesso a uma inscrição não se grava.</summary>
    public async Task<HttpResponseMessage> ConsultarSemRegistroDasInscricoesAsync(string caminho)
    {
        await using WebApplicationFactory<HostAssemblyMarker> comFalha = ComServicoTrocado(
            ServiceDescriptor.Singleton<IRegistroOperacionalRestrito, RegistroDasInscricoesQueFalha>());
        using HttpClient cliente = comFalha.CreateClient();
        return await ConsultarAsync(cliente, $"{RotaDasChamadas(FaseId)}{caminho}", ContaComPermissao);
    }

    /// <summary>Publica num host com um serviço trocado, como o registro central que recusa o ato, com tudo o mais conferido.</summary>
    public async Task<HttpResponseMessage> PublicarComServicoTrocadoAsync(object pedido, ServiceDescriptor servico)
    {
        await using WebApplicationFactory<HostAssemblyMarker> trocado = ComServicoTrocado(servico);
        using HttpClient cliente = trocado.CreateClient();
        return await EnviarAsync(cliente, RotaDasChamadas(FaseId), pedido, chave: null, ContaComPermissao);
    }

    private WebApplicationFactory<HostAssemblyMarker> ComServicoTrocado(ServiceDescriptor servico) =>
        _host.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos => servicos.TrocarServicoDeTeste(servico)));

    /// <summary>Publica o item da convocação pela rota dos itens do edital: sozinho, ou como errata do ato informado.</summary>
    public async Task<HttpResponseMessage> PublicarOItemDaConvocacaoAsync(Guid? atoCorrigidoId = null) => await EnviarAsync(
        _cliente, await Convocacao.RotaDoItemAsync(), await Convocacao.PedidoDoItemAsync(atoCorrigidoId), chave: null, ContaComPermissao);

    /// <summary>Segue um endereço devolvido pela própria consulta.</summary>
    public Task<HttpResponseMessage> SeguirAsync(string endereco) => ConsultarAsync(_cliente, endereco, ContaComPermissao);

    /// <summary>
    /// Outra transação segura o processo como quem lê o prazo de uma chamada, até a conexão devolvida ser descartada.
    /// </summary>
    public async Task<NpgsqlConnection> SegurarProcessoParaLeituraAsync()
    {
        NpgsqlConnection conexao = await AbrirConexaoAsync();
        await ExecutarSobreOProcessoAsync(conexao, "BEGIN; SELECT 1 FROM selecao.processos_seletivos WHERE id = @id FOR SHARE");
        return conexao;
    }

    /// <summary>Executa a consulta sobre a linha do processo numa conexão própria, sem transação.</summary>
    public async Task ConsultarProcessoAsync(string consulta)
    {
        await using NpgsqlConnection conexao = await AbrirConexaoAsync();
        await ExecutarSobreOProcessoAsync(conexao, consulta);
    }

    private async Task<NpgsqlConnection> AbrirConexaoAsync()
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        NpgsqlConnection conexao = new(
            escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Database.GetConnectionString());
        await conexao.OpenAsync();
        return conexao;
    }

    private async Task ExecutarSobreOProcessoAsync(NpgsqlConnection conexao, string consulta)
    {
        await using NpgsqlCommand comando = new(consulta, conexao);
        comando.Parameters.AddWithValue("id", Publicado.ProcessoId);
        await comando.ExecuteNonQueryAsync();
    }

    public async Task<List<ProrrogacaoDaChamada>> ProrrogacoesAsync(Guid chamadaId)
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Set<ProrrogacaoDaChamada>()
            .AsNoTracking()
            .Where(prorrogacao => prorrogacao.ChamadaId == chamadaId)
            .ToListAsync();
    }

    public async Task ExecutarNoBancoAsync(string comando)
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Database.ExecuteSqlRawAsync(comando);
    }

    /// <summary>Espera outra sessão do banco parar numa consulta que casa, barrada pela conexão informada.</summary>
    public Task AguardarEsperaAsync(int pid, string consulta) =>
        EsperaPorCondicao.AguardarAsync(
            async token => await EstadoDaRetificacaoNoBanco
                .SessoesEsperandoAsync(Servicos, pid, consulta, null, true, false, token) > 0,
            TimeSpan.FromSeconds(30),
            () => Task.FromResult($"Nenhuma sessão ficou esperando pela transação da chamada (conexão {pid})."));

    private string RotaDasChamadas(Guid faseId) =>
        $"/api/ingresso/processos-seletivos/{Publicado.ProcessoId}/fases/{faseId}/chamadas";

    private static async Task<HttpResponseMessage> EnviarAsync(
        HttpClient cliente, string rota, object pedido, string? chave, string? conta)
    {
        using HttpRequestMessage requisicao = new(HttpMethod.Post, new Uri(rota, UriKind.Relative))
        {
            Content = JsonContent.Create(pedido),
        };
        requisicao.Headers.TryAddWithoutValidation("Idempotency-Key", chave ?? Guid.CreateVersion7().ToString("N"));
        if (conta is not null)
        {
            Autenticar(requisicao, conta);
        }

        return await cliente.SendAsync(requisicao);
    }

    private static async Task<HttpResponseMessage> ConsultarAsync(HttpClient cliente, string endereco, string conta)
    {
        using HttpRequestMessage requisicao = new(HttpMethod.Get, new Uri(endereco, UriKind.RelativeOrAbsolute));
        Autenticar(requisicao, conta);
        return await cliente.SendAsync(requisicao);
    }

    private static void Autenticar(HttpRequestMessage requisicao, string conta)
    {
        requisicao.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        requisicao.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
    }

    public async Task<List<Chamada>> ChamadasAsync()
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Set<Chamada>()
            .AsNoTracking()
            .Include(chamada => chamada.Convocacoes)
            .Where(chamada => chamada.ProcessoSeletivoId == Publicado.ProcessoId)
            .OrderBy(chamada => chamada.Numero)
            .ToListAsync();
    }

    public async Task<Guid> VersaoVigenteAsync()
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().VersoesConfiguracao
            .AsNoTracking()
            .Where(versao => versao.ProcessoSeletivoId == Publicado.ProcessoId)
            .OrderByDescending(versao => versao.NumeroVersao)
            .Select(versao => versao.Id)
            .FirstAsync();
    }

    public async ValueTask DisposeAsync()
    {
        Retencao.Liberar();
        _cliente.Dispose();
        await _host.DisposeAsync();
        await Publicado.DisposeAsync();
    }

    /// <summary>O que a retificação enxerga agora sobre a fase das chamadas.</summary>
    public async Task<(FasesIniciadas Iniciadas, FaseCronograma Fase)> FasesIniciadasAsync()
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        FaseCronograma fase = await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().ProcessosSeletivos
            .AsNoTracking()
            .Where(p => p.Id == Publicado.ProcessoId)
            .SelectMany(p => p.CronogramaFases)
            .SingleAsync(f => f.Id == FaseId);
        FasesIniciadasNoInstante lidas = await escopo.ServiceProvider.GetRequiredService<IFasesIniciadasDoProcesso>()
            .ObterAgoraAsync(Publicado.ProcessoId);
        return (lidas.Fases, fase);
    }

    private static OpcoesDoProcessoSeletivoPublicavel Opcoes(
        string nome, int pessoasDaReservaPorVaga, IReadOnlyList<BancaRequerida>? bancasDaFase) => new()
        {
            Nome = $"Chamada {nome} {Guid.CreateVersion7()}",
            InicioDaFaseDeResultado = ApoioDaRetificacaoDeFases.Inicio,
            FimDasInscricoes = ApoioDaRetificacaoDeFases.Inicio.AddDays(10),
            FasesAdicionais = [FaseEmChamadas(bancasDaFase), FaseSemChamada()],
            // A fase organizada em chamadas só se publica com um formulário obrigatório ligado a ela.
            Complementar = processo =>
            {
                FormularioDeTeste.GarantirFormulario(processo, PapelDoFormularioDeTeste.Habilitacao);
                DeclararReserva(processo, pessoasDaReservaPorVaga);
            },
        };

    private static FaseCronograma FaseEmChamadas(IReadOnlyList<BancaRequerida>? bancas) => FaseDoCronogramaPublicavelDeTeste.Criar(
        FaseDoCronogramaPublicavelDeTeste.OrigemNoEdital("HABILITACAO") with { OrganizadaEmChamadas = true },
        2, ApoioDaRetificacaoDeFases.Inicio.AddDays(20), ApoioDaRetificacaoDeFases.Inicio.AddDays(30),
        produtos: [ProdutoDaFase.Criar(ConvocacaoDoCenario.TipoDoAto, papel: null)], bancas: bancas);

    // Fase que ainda não começou e não tem chamada, para a retificação poder retirar.
    private static FaseCronograma FaseSemChamada() => FaseDoCronogramaPublicavelDeTeste.Criar(
        FaseDoCronogramaPublicavelDeTeste.OrigemNoEdital("ENSALAMENTO"),
        3, ApoioDaRetificacaoDeFases.Inicio.AddDays(31), ApoioDaRetificacaoDeFases.Inicio.AddDays(40));

    private static void DeclararReserva(ProcessoSeletivo processo, int pessoasPorVaga)
    {
        if (pessoasPorVaga > 0)
        {
            processo.DefinirCadastroDeReserva([new(1, pessoasPorVaga, "ANTECIPA_A_HABILITACAO")]).IsSuccess.Should().BeTrue();
        }
    }

    private async Task LerConfiguracaoAsync()
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        ProcessoSeletivo processo = await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().ProcessosSeletivos
            .AsNoTracking()
            .AsSplitQuery()
            .Include(p => p.CronogramaFases)
            .Include(p => p.DistribuicaoVagas).ThenInclude(d => d.Modalidades)
            .SingleAsync(p => p.Id == Publicado.ProcessoId);
        FaseCronograma habilitacao = processo.CronogramaFases.Single(fase => fase.OrganizadaEmChamadas);
        FaseId = habilitacao.Id;
        OutraFaseId = processo.CronogramaFases.First(fase =>
            fase.Id != habilitacao.Id && fase.UnidadeResponsavel?.OrigemId == habilitacao.UnidadeResponsavel!.OrigemId).Id;
        _unidadeDaFaseId = habilitacao.UnidadeResponsavel!.OrigemId;
        _ofertaCursoId = processo.DistribuicaoVagas.First().OfertaCursoOrigemId;
        _modalidadeCodigo = processo.DistribuicaoVagas.First().Modalidades.First().Codigo;
    }

    private async Task ConcederAsync()
    {
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(_host.Services, [.. PermissoesDePublicar]);
        // A permissão vale na unidade que conduz a fase.
        await ConcessoesDeTeste.ConcederAsync(
            _host.Services, ContaComPermissao, perfil, EscopoDaConcessao.DaUnidade(_unidadeDaFaseId));
    }

    private sealed class RegistroDasInscricoesQueFalha : IRegistroOperacionalRestrito
    {
        public Task RegistrarAsync(IReadOnlyList<RegistroDecisaoAcesso> registros, CancellationToken cancellationToken) =>
            registros.Any(static registro => registro.InscricaoId is not null)
                ? throw new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("tópico fora"))
                : Task.CompletedTask;
    }
}
