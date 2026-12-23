namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Wolverine;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PublicacaoPeloEndpointDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RegistroPelaPortaDeTeste;

/// <summary>
/// Um processo publicado, no host real, com o controle que age na confirmação da transação da retificação, e a
/// retificação pelo comando real, pelo mesmo caminho do endpoint. O host é derivado do host da coleção: aponta para o
/// mesmo banco, e o que o teste conferir depois lê por outro escopo. A espera pela trava do processo é longa, para a
/// retificação que chega durante a retenção esperar a liberação em vez de ser recusada.
/// </summary>
internal sealed class CenarioDaRetificacaoAtomica : IAsyncDisposable
{
    private readonly CascadingApiFactory _preparo;
    private readonly WebApplicationFactory<HostAssemblyMarker> _host;
    private readonly bool _comInscricao;
    private readonly IConsultaDoVinculoAtivo? _vinculo;

    private CenarioDaRetificacaoAtomica(
        CascadingApiFactory preparo, Guid processoId, Guid documentoDaAbertura, DateTimeOffset? instanteDoRelogio, IConsultaDoVinculoAtivo? vinculo)
    {
        _preparo = preparo;
        Relogio = instanteDoRelogio is { } instante ? new FakeTimeProvider(instante) : null;
        _comInscricao = instanteDoRelogio is not null;
        _vinculo = vinculo;
        ProcessoId = processoId;
        DocumentoDaAbertura = documentoDaAbertura;
        _host = preparo.WithWebHostBuilder(ConfigurarOHost);
        Cliente = _host.CreateClient();
    }

    public Guid ProcessoId { get; }

    public Guid DocumentoDaAbertura { get; }

    /// <summary>O ato que criou a versão 1.</summary>
    public Guid AtoDaAbertura { get; private set; }

    public ControleDaConfirmacaoDaRetificacao Controle { get; } = new();

    public ConexoesDasRetificacoes Conexoes { get; } = new();

    /// <summary>A confirmação da inscrição, que o teste pode reter; só vale no cenário que inclui a inscrição.</summary>
    public RetencaoDaConfirmacao RetencaoDaInscricao { get; } = RetencaoDaConfirmacao.DaInscricao();

    /// <summary>O relógio do host, que o teste avança; só existe no cenário que inclui a inscrição.</summary>
    public FakeTimeProvider? Relogio { get; }

    public HttpClient Cliente { get; }

    public IServiceProvider Servicos => _host.Services;

    /// <summary>Semeia o processo, publica a versão 1 pelo comando real e devolve o cenário pronto para retificar.</summary>
    public static Task<CenarioDaRetificacaoAtomica> PublicadoAsync(CascadingFixture fixture, string nome) =>
        PublicadoAsync(fixture, nome, fimDasInscricoes: null, instanteDoRelogio: null);

    /// <summary>
    /// Como <see cref="PublicadoAsync(CascadingFixture, string)"/>, com o fim do prazo de inscrição dado, o relógio do host nas
    /// mãos do teste e a conferência de endereço que confirma o do candidato: o cenário em que a inscrição e a retificação
    /// disputam o mesmo processo.
    /// </summary>
    public static Task<CenarioDaRetificacaoAtomica> PublicadoComInscricaoAsync(CascadingFixture fixture, string nome, DateTimeOffset fimDasInscricoes) =>
        PublicadoComInscricaoAsync(fixture, nome, DateTimeOffset.UtcNow, fimDasInscricoes);

    public static Task<CenarioDaRetificacaoAtomica> PublicadoComInscricaoAsync(
        CascadingFixture fixture, string nome, DateTimeOffset instanteDoRelogio, DateTimeOffset fimDasInscricoes) =>
        PublicadoAsync(fixture, nome, fimDasInscricoes, instanteDoRelogio);

    internal static Task<CenarioDaRetificacaoAtomica> PublicadoComOpcoesAsync(
        CascadingFixture fixture, OpcoesDoProcessoSeletivoPublicavel opcoes, DateTimeOffset instante, IConsultaDoVinculoAtivo? vinculo = null) =>
        PublicadoAsync(fixture, opcoes.Nome, opcoes.FimDasInscricoes, instante, opcoes, vinculo);

    private static async Task<CenarioDaRetificacaoAtomica> PublicadoAsync(
        CascadingFixture fixture, string nome, DateTimeOffset? fimDasInscricoes, DateTimeOffset? instanteDoRelogio,
        OpcoesDoProcessoSeletivoPublicavel? opcoes = null, IConsultaDoVinculoAtivo? vinculo = null)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        (Guid processoId, Guid documentoId) = await SemearProcessoAsync(fixture.Factory, nome, fimDasInscricoes, opcoes);
        CenarioDaRetificacaoAtomica cenario = new(fixture.Factory, processoId, documentoId, instanteDoRelogio, vinculo);
        await cenario.PublicarAAberturaAsync();

        return cenario;
    }

    public Task<Guid> SemearDocumentoAsync() => SemearDocumentoConfirmadoAsync(_preparo, ProcessoId);

    /// <summary>O sufixo troca cada dígito hexadecimal por uma letra, preservando a unicidade e o formato válido.</summary>
    private static string SufixoSoComLetras() =>
        string.Concat(Guid.CreateVersion7().ToString("N", System.Globalization.CultureInfo.InvariantCulture)
            .Select(c => (char)('A' + Convert.ToInt32(c.ToString(), 16))));

    /// <summary>Semeia um tipo de ato que admite um único ato vivo por objeto e devolve o código dele.</summary>
    public async Task<string> SemearTipoDeAtoUnicoPorObjetoAsync()
    {
        string codigo = $"RETIFICACAO_UNICA_{SufixoSoComLetras()}";
        await TiposDeAtoSeeder.SemearTipoAsync(_preparo.Services, codigo, unicoPorObjeto: true);

        return codigo;
    }

    /// <summary>Registra, pela porta de Publicações e como outra linhagem, um ato do tipo no mesmo objeto do processo.</summary>
    public Task OcuparAVagaDoObjetoAsync(string tipoDoAto) =>
        RegistrarEGravarAsync(
            _preparo,
            AtoDoProcesso(ProcessoId, tipoDoAto, "888/2026", new AtributosDoTipoAto(CongelaConfiguracao: true, UnicoPorObjeto: true, EfeitoIrreversivel: false, Nome: null)));

    /// <summary>Retifica pelo comando real, num escopo próprio; sem tipo de ato, usa o tipo de retificação do edital.</summary>
    public async Task<Result> RetificarAsync(Guid documentoId, string? tipoDoAto = null, Action<JsonObject>? alterarODocumento = null)
    {
        Conexoes.Marcar(documentoId);
        DadosDoAto ato = tipoDoAto is null ? DadosDoAtoDeTeste.Retificacao : DadosDoAtoDeTeste.Retificacao with { TipoAtoCodigo = tipoDoAto };
        RetificarProcessoSeletivoCommand comando = await RetificacaoPeloBarramentoDeTeste.ComandoAsync(
            Servicos, ProcessoId, "Correção do prazo de inscrição", "001/2026-R1", documentoId, ato, alterarODocumento);
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();

        return await RetificacaoPeloBarramentoDeTeste.InvocarAsync(escopo.ServiceProvider.GetRequiredService<IMessageBus>(), comando);
    }

    public async ValueTask DisposeAsync()
    {
        Controle.Liberar();
        Cliente.Dispose();
        await _host.DisposeAsync();
    }

    private void ConfigurarOHost(IWebHostBuilder builder)
    {
        EsperaPelaTravaNoHost.DefinirAEspera(builder, EsperaPelaTravaNoHost.EsperaLonga);
        builder.ConfigureTestServices(servicos =>
        {
            servicos.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(Controle, Conexoes, RetencaoDaInscricao));
            if (_comInscricao)
            {
                ConfigurarAInscricao(servicos);
            }

            if (_vinculo is not null)
            {
                servicos.TrocarServicoDeTeste(ServiceDescriptor.Scoped(_ => _vinculo));
            }
        });
    }

    private void ConfigurarAInscricao(IServiceCollection servicos)
    {
        servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(Relogio!));
        servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IConferenciaEnderecoGeo>(new FakeConferenciaEnderecoGeo()
            .ComMunicipio("1504208", "PA", "Marabá")
            .ComCep("68500000", "1504208", "PA")));
    }

    private static async Task<(Guid ProcessoId, Guid DocumentoId)> SemearProcessoAsync(
        CascadingApiFactory api, string nome, DateTimeOffset? fimDasInscricoes, OpcoesDoProcessoSeletivoPublicavel? opcoes)
    {
        if (fimDasInscricoes is null && opcoes is null)
        {
            return await PublicacaoPeloEndpointDeTeste.SemearProcessoAsync(api, nome);
        }

        await using AsyncServiceScope escopo = api.Services.CreateAsyncScope();
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(
            escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>(),
            opcoes ?? new OpcoesDoProcessoSeletivoPublicavel { Nome = $"{nome} {Guid.CreateVersion7()}", FimDasInscricoes = fimDasInscricoes });

        return (processo.Id, documento.Id);
    }

    private async Task PublicarAAberturaAsync()
    {
        Result publicada = await InvocarAsync(new PublicarProcessoSeletivoCommand(
            ProcessoId, Numero: null, PeriodoInscricaoInicio: null, PeriodoInscricaoFim: null,
            DocumentoEditalId: DocumentoDaAbertura, Ato: DadosDoAtoDeTeste.Padrao));
        publicada.IsSuccess.Should().BeTrue(publicada.Error?.Message);
        AtoDaAbertura = (await EstadoDaRetificacaoNoBanco.VersoesAsync(Servicos, ProcessoId)).Single().AtoCriadorId;
    }

    private async Task<Result> InvocarAsync(object comando)
    {
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();

        return await escopo.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync<Result>(comando);
    }
}
