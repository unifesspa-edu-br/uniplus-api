namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.DocumentosDaConvocacaoPelaBordaDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros.PreAnalisePelaRotaDeTeste;

/// <summary>A pré-análise de ponta a ponta pela API: concluir com pedido de reenvio, a pessoa ler e reenviar, reabrir e concluir de novo.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PreAnaliseDaConvocacaoEndpointTests(CascadingFixture fixture)
{
    private const string JaRegistrado = "uniplus.selecao.pedido_de_reenvio.ja_registrado";

    [Fact]
    public async Task ConcluirComPedido_ReenvioEReabertura_PercorremAsRotas()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await ConvocadaNaPreAnaliseDeTeste.CriarAsync(
            fixture, nameof(ConcluirComPedido_ReenvioEReabertura_PercorremAsRotas));
        object pedido = await PrepararAsync(caso);
        await ConferirRecusadaAsync(caso, null, CodigosDeValidacao.Obrigatorio);

        DateTimeOffset concluidaEm = await ConcluirAsync(caso, pedido);
        await ConferirSituacaoParaAPessoaAsync(caso, "ABERTO");
        caso.Candidata.IrPara(concluidaEm.AddMinutes(1));
        await ReenviarEReabrirAsync(caso);

        await ConferirRecusadaAsync(caso, [pedido], JaRegistrado);
        await ConcluirAsync(caso);
        await ConferirSituacaoParaAPessoaAsync(caso, "ABERTO");
    }

    [Fact]
    public async Task Concluir_ComOReenvioAntesDeGravar_OReenvioNaoEsperaEAConclusaoEhRecusada()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await ConvocadaNaPreAnaliseDeTeste.CriarAsync(
            fixture, nameof(Concluir_ComOReenvioAntesDeGravar_OReenvioNaoEsperaEAConclusaoEhRecusada));
        object pedido = await PrepararAsync(caso);
        CifraRetidaDeTeste cifra = new();
        await using WebApplicationFactory<HostAssemblyMarker> retido = ComACifra(caso, cifra);
        (JsonElement aberto, string etag) = await LerCadastroAsync(caso);
        string chave = Guid.CreateVersion7().ToString("N");
        cifra.Armar();

        Task<HttpResponseMessage> conclusao = PedirAsync(caso, HttpMethod.Post, "/conclusoes", Conclusao(aberto, [pedido]), etag, (retido, chave));
        await ReenviarComACifraRetidaAsync(caso, cifra, conclusao);
        await ConferirCadastroAlteradoAsync(conclusao);
        await ConcluirComAChaveAsync(caso, pedido, chave);
    }

    [Fact]
    public async Task Assumir_ConclusaoDaPreAnaliseAindaNaoConfirmada_NaoEsperaPorEla()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await ConvocadaNaPreAnaliseDeTeste.CriarAsync(
            fixture, nameof(Assumir_ConclusaoDaPreAnaliseAindaNaoConfirmada_NaoEsperaPorEla), bancaDeAnalise: BancaDeAnalise());
        object pedido = await PrepararAsync(caso);
        await using AssuncaoPelaRotaDeTeste analista = await HabilitarAnalistaAsync(fixture, caso);
        Guid daAnalise = await caso.Avaliadora.Cenario.EncaminharTambemAsync(caso.Convocado.Cadastro, analista.Cenario.Banca.BancaId);
        await using WebApplicationFactory<HostAssemblyMarker> paciente = JaNoAr(EsperaPelaTravaNoHost.Derivar(caso.Candidata.Host));

        await ConcluirEnquantoRetidaAsync(caso, pedido, () => ConferirAssumidaDepoisDoPrazoAsync(caso, analista, daAnalise, paciente));
    }

    private static async Task ConcluirEnquantoRetidaAsync(ConvocadaNaPreAnaliseDeTeste caso, object pedido, Func<Task> outraOperacao)
    {
        RetencaoDaConfirmacaoDeTeste retencao = RetencaoDaConfirmacaoDeTeste.DaConclusao(caso.Convocado.Cadastro);
        await using WebApplicationFactory<HostAssemblyMarker> retido = JaNoAr(caso.Candidata.HostComPausa(retencao));
        (JsonElement aberto, string etag) = await LerCadastroAsync(caso);
        Task<HttpResponseMessage> conclusao = PedirAsync(caso, HttpMethod.Post, "/conclusoes", Conclusao(aberto, [pedido]), etag,
            (retido, Guid.CreateVersion7().ToString("N")));
        await retencao.EnquantoRetidoAsync(conclusao, outraOperacao, HttpStatusCode.Created);
    }

    // A conclusão retida já leu o instante dela, dentro do prazo de envio; a banca de análise assume depois de ele terminar.
    private static async Task ConferirAssumidaDepoisDoPrazoAsync(ConvocadaNaPreAnaliseDeTeste caso,
        AssuncaoPelaRotaDeTeste analista, Guid cadastro, WebApplicationFactory<HostAssemblyMarker> host)
    {
        caso.Candidata.IrPara(ProcessoComHabilitacaoDeTeste.FimDoEnvio.AddDays(1));
        using HttpResponseMessage assumida = await analista.AssumirAsync(analista.Rota(cadastro), host: host);
        assumida.StatusCode.Should().Be(HttpStatusCode.Created, await assumida.Content.ReadAsStringAsync());
    }

    // O host sobe já aqui: a retenção, armada depois, só pega o que o pedido cifrar.
    private static WebApplicationFactory<HostAssemblyMarker> ComACifra(ConvocadaNaPreAnaliseDeTeste caso, CifraRetidaDeTeste cifra)
    {
        WebApplicationFactory<HostAssemblyMarker> host = caso.Candidata.Host.WithWebHostBuilder(
            construtor => construtor.ConfigureTestServices(cifra.Instalar));
        _ = host.Services;
        return host;
    }

    private static async Task ReenviarComACifraRetidaAsync(
        ConvocadaNaPreAnaliseDeTeste caso, CifraRetidaDeTeste cifra, Task<HttpResponseMessage> conclusao)
    {
        try
        {
            await cifra.AguardarRetidaAsync(conclusao);
            await EnviarAsync(caso);
            conclusao.IsCompleted.Should().BeFalse();
        }
        finally
        {
            cifra.Liberar();
        }
    }

    private static async Task ConferirCadastroAlteradoAsync(Task<HttpResponseMessage> conclusao)
    {
        using HttpResponseMessage recusada = await conclusao.WaitAsync(CifraRetidaDeTeste.Prazo);
        string corpo = await recusada.Content.ReadAsStringAsync();

        recusada.StatusCode.Should().Be(HttpStatusCode.PreconditionFailed, corpo);
        corpo.Should().Contain("uniplus.selecao.avaliacao.precondicao_falhou");
    }

    // Nada ficou gravado e a chave ficou livre: o mesmo pedido, sobre o cadastro relido, conclui.
    private static async Task ConcluirComAChaveAsync(ConvocadaNaPreAnaliseDeTeste caso, object pedido, string chave)
    {
        (JsonElement aberto, string etag) = await LerCadastroAsync(caso);
        using HttpResponseMessage concluida = await PedirAsync(
            caso, HttpMethod.Post, "/conclusoes", Conclusao(aberto, [pedido]), etag, (caso.Candidata.Host, chave));

        concluida.StatusCode.Should().Be(HttpStatusCode.Created, await concluida.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Reabrir_ProrrogacaoAindaNaoConfirmada_EsperaEReabrePeloPrazoNovo()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await ConvocadaNaPreAnaliseDeTeste.CriarAsync(
            fixture, nameof(Reabrir_ProrrogacaoAindaNaoConfirmada_EsperaEReabrePeloPrazoNovo));
        await ConcluirParaReverAsync(caso);
        await EnviarAsync(caso);
        await using WebApplicationFactory<HostAssemblyMarker> paciente = JaNoAr(EsperaPelaTravaNoHost.Derivar(caso.Candidata.Host));
        caso.Candidata.IrPara(ProcessoComHabilitacaoDeTeste.FimDoEnvio.AddDays(1));
        string etag = (await LerCadastroAsync(caso)).ETag;

        using HttpResponseMessage reaberta = await EnquantoProrrogaAsync(caso, () => ReabrirAsync(caso, etag, paciente));

        reaberta.StatusCode.Should().Be(HttpStatusCode.Created, await reaberta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Reabrir_ReenvioAindaNaoConfirmado_EsperaEPedeParaLerDeNovo()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await ConvocadaNaPreAnaliseDeTeste.CriarAsync(
            fixture, nameof(Reabrir_ReenvioAindaNaoConfirmado_EsperaEPedeParaLerDeNovo));
        await ConcluirParaReverAsync(caso);
        await using WebApplicationFactory<HostAssemblyMarker> paciente = JaNoAr(EsperaPelaTravaNoHost.Derivar(caso.Candidata.Host));

        using HttpResponseMessage recusada = await ReabrirEnquantoReenviaAsync(caso, paciente);

        string corpo = await recusada.Content.ReadAsStringAsync();
        recusada.StatusCode.Should().Be(HttpStatusCode.PreconditionFailed, corpo);
        corpo.Should().Contain("uniplus.selecao.avaliacao.precondicao_falhou").And.NotContain("sem_reenvio_para_rever");
        using HttpResponseMessage reaberta = await ReabrirAsync(caso, (await LerCadastroAsync(caso)).ETag, caso.Candidata.Host);
        reaberta.StatusCode.Should().Be(HttpStatusCode.Created, await reaberta.Content.ReadAsStringAsync());
    }

    private static async Task ConcluirParaReverAsync(ConvocadaNaPreAnaliseDeTeste caso)
    {
        object pedido = await PrepararAsync(caso);
        caso.Candidata.IrPara((await ConcluirAsync(caso, pedido)).AddMinutes(1));
    }

    // A mesma trava e a mesma mudança do adiamento da chamada, confirmadas só depois que a reabertura espera por elas.
    private Task<HttpResponseMessage> EnquantoProrrogaAsync(
        ConvocadaNaPreAnaliseDeTeste caso, Func<Task<HttpResponseMessage>> reabrir) =>
        caso.Candidata.ConsultarAsync(async contexto =>
        {
            await using IDbContextTransaction adiamento = await contexto.Database.BeginTransactionAsync();
            await ProcessoSeletivoRepositoryDeTeste.Criar(contexto).TravarAsync(caso.Candidata.Processo.Id);
            DateTimeOffset fim = ProcessoComHabilitacaoDeTeste.FimDoEnvio.AddDays(3);
            await contexto.Database.ExecuteSqlAsync(
                $"UPDATE ingresso.chamadas SET fim_do_envio = {fim} WHERE processo_seletivo_id = {caso.Candidata.Processo.Id}");
            Task<HttpResponseMessage> esperando = reabrir();
            await SessaoEsperandoBloqueio.AguardarAsync(fixture.ConnectionString, "FROM selecao.processos_seletivos WHERE id = ");
            await adiamento.CommitAsync();
            return await esperando;
        });

    private async Task<HttpResponseMessage> ReabrirEnquantoReenviaAsync(
        ConvocadaNaPreAnaliseDeTeste caso, WebApplicationFactory<HostAssemblyMarker> paciente)
    {
        string etag = (await LerCadastroAsync(caso)).ETag;
        RetencaoDaConfirmacaoDeTeste retencao = RetencaoDaConfirmacaoDeTeste.DoReenvio(caso.ConvocacaoId);
        await using WebApplicationFactory<HostAssemblyMarker> retido = JaNoAr(caso.Candidata.HostComPausa(retencao));
        using HttpClient cliente = retido.CreateClient();
        Task<HttpResponseMessage>? esperando = null;
        await retencao.EnquantoRetidoAsync(EnviarAsync(caso, cliente), async () =>
        {
            esperando = ReabrirAsync(caso, etag, paciente);
            await SessaoEsperandoBloqueio.AguardarAsync(fixture.ConnectionString, "FOR NO KEY UPDATE OF avaliacao");
        }, HttpStatusCode.OK);
        return await esperando!;
    }

    [Fact]
    public async Task LimiteDeCadastros_NaoContaAPreAnaliseReaberta()
    {
        await using ConvocadaNaPreAnaliseDeTeste caso = await ConvocadaNaPreAnaliseDeTeste.CriarAsync(
            fixture, nameof(LimiteDeCadastros_NaoContaAPreAnaliseReaberta));
        object pedido = await PrepararAsync(caso);
        DateTimeOffset concluidaEm = await ConcluirAsync(caso, pedido);
        caso.Candidata.IrPara(concluidaEm.AddMinutes(1));
        await ReenviarEReabrirAsync(caso);
        (await ContarNoLimiteAsync(caso)).Should().Be(0);
    }

    private static Task<int> ContarNoLimiteAsync(ConvocadaNaPreAnaliseDeTeste caso) => caso.Candidata.ConsultarAsync(
        contexto => Avaliacoes(contexto).ContarDaDesignacaoAsync(caso.Designacao.Id, CancellationToken.None));

    private static AvaliacoesDaConvocacaoRepository Avaliacoes(UniPlusDbContext contexto) =>
        new(contexto, Options.Create(new TravaDoProcessoOptions()));

    private static async Task ConferirRecusadaAsync(ConvocadaNaPreAnaliseDeTeste caso, object[]? pedidos, string codigo)
    {
        using HttpResponseMessage recusada = await PedirConclusaoAsync(caso, pedidos);
        string corpo = await recusada.Content.ReadAsStringAsync();

        recusada.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        corpo.Should().Contain(codigo);
    }

    private static async Task ConferirSituacaoParaAPessoaAsync(ConvocadaNaPreAnaliseDeTeste caso, string situacao)
    {
        using HttpResponseMessage lidos = await caso.Candidata.PedidosDeReenvioAsync(caso.ConvocacaoId);
        JsonElement corpo = await lidos.Content.ReadFromJsonAsync<JsonElement>();

        lidos.StatusCode.Should().Be(HttpStatusCode.OK, corpo.ToString());
        corpo.GetProperty("pedidos").EnumerateArray().SelectMany(static pedido => pedido.GetProperty("itens").EnumerateArray())
            .Select(static item => item.GetProperty("situacao").GetProperty("codigo").GetString())
            .Should().Equal(situacao);
    }

    // Segura a primeira cifra depois de armada; o host dela atende só o pedido que se quer reter.
    private sealed class CifraRetidaDeTeste
    {
        internal static readonly TimeSpan Prazo = TimeSpan.FromSeconds(30);

        private readonly TaskCompletionSource _retida = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _liberada = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _armada;

        internal void Instalar(IServiceCollection servicos)
        {
            ServiceDescriptor original = servicos.Last(static servico => servico.ServiceType == typeof(IUniPlusEncryptionService));
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Describe(typeof(IUniPlusEncryptionService),
                provedor => new Cifra(this, (IUniPlusEncryptionService)(
                    original.ImplementationInstance ?? original.ImplementationFactory!(provedor))), original.Lifetime));
        }

        internal void Armar() => Volatile.Write(ref _armada, 1);

        internal void Liberar() => _liberada.TrySetResult();

        internal async Task AguardarRetidaAsync(Task<HttpResponseMessage> pedido)
        {
            if (await Task.WhenAny(_retida.Task, pedido).WaitAsync(Prazo) == pedido)
            {
                using HttpResponseMessage resposta = await pedido;
                throw new InvalidOperationException(
                    $"O pedido terminou sem ser retido: {resposta.StatusCode} {await resposta.Content.ReadAsStringAsync()}");
            }
        }

        private async Task SegurarAsync(CancellationToken cancellationToken)
        {
            if (Interlocked.CompareExchange(ref _armada, 0, 1) != 1)
            {
                return;
            }

            _retida.TrySetResult();
            await _liberada.Task.WaitAsync(Prazo, cancellationToken);
        }

        private sealed class Cifra(CifraRetidaDeTeste retencao, IUniPlusEncryptionService interna) : IUniPlusEncryptionService
        {
            public async Task<byte[]> EncryptAsync(string keyName, byte[] plaintext, CancellationToken cancellationToken = default)
            {
                await retencao.SegurarAsync(cancellationToken);
                return await interna.EncryptAsync(keyName, plaintext, cancellationToken);
            }

            public Task<byte[]> DecryptAsync(string keyName, byte[] ciphertext, CancellationToken cancellationToken = default) =>
                interna.DecryptAsync(keyName, ciphertext, cancellationToken);
        }
    }
}
