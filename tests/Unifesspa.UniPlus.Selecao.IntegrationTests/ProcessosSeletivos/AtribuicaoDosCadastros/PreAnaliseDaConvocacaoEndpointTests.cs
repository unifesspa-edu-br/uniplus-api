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

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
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

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.DocumentosDaConvocacaoPelaBordaDeTeste;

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

        DateTimeOffset concluidaEm = await ConcluirAsync(caso, pedido);
        await ConferirSituacaoParaAPessoaAsync(caso, "ABERTO");
        caso.Candidata.IrPara(concluidaEm.AddMinutes(1));
        await ReenviarEReabrirAsync(caso);

        await ConferirPedidoRepetidoRecusadoAsync(caso, pedido);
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
        await using AssuncaoPelaRotaDeTeste analista = await HabilitarAnalistaAsync(caso);
        Guid daAnalise = await caso.Avaliadora.Cenario.EncaminharTambemAsync(caso.Convocado.Cadastro, analista.Cenario.Banca.BancaId);
        await using WebApplicationFactory<HostAssemblyMarker> paciente = JaNoAr(EsperaPelaTravaNoHost.Derivar(caso.Candidata.Host));

        await ConcluirEnquantoRetidaAsync(caso, pedido, () => ConferirAssumidaDepoisDoPrazoAsync(caso, analista, daAnalise, paciente));
    }

    private static BancaDaEtapa BancaDeAnalise()
    {
        BancaDaEtapa banca = BancaDaEtapa.Criar(ChaveLocal.Criar("banca_entrevista").Value!,
            TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista, Guid.CreateVersion7()),
            RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
                ModoDeDeliberacao.AtoIndividual.Codigo(), 1, 0, new(null, null, null, null, null))).Value!);
        banca.DeclararDistribuicaoDosCadastros(null, "ESCOLHA_DO_AVALIADOR", "Entrevista").IsSuccess.Should().BeTrue();
        return banca;
    }

    private async Task<AssuncaoPelaRotaDeTeste> HabilitarAnalistaAsync(ConvocadaNaPreAnaliseDeTeste caso)
    {
        CenarioDeDesignacaoParaAutorizacao designacoes = caso.Avaliadora.Cenario.Designacoes;
        AssuncaoPelaRotaDeTeste analista = new(fixture, new CenarioDeCadastrosDaBanca(designacoes, await designacoes.BancaDaEtapaAsync()));
        await analista.HabilitarPessoaAsync();
        return analista;
    }

    // A subida aplica os scripts do banco, e depois da conclusão retida esperaria a transação aberta.
    private static WebApplicationFactory<HostAssemblyMarker> JaNoAr(WebApplicationFactory<HostAssemblyMarker> host)
    {
        _ = host.Services;
        return host;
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

    private static Task<HttpResponseMessage> ReabrirAsync(
        ConvocadaNaPreAnaliseDeTeste caso, string etag, WebApplicationFactory<HostAssemblyMarker> host) =>
        PedirAsync(caso, HttpMethod.Post, "/reaberturas", new { }, etag, (host, Guid.CreateVersion7().ToString("N")));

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

    private static async Task<HttpResponseMessage> EnviarAsync(ConvocadaNaPreAnaliseDeTeste caso, HttpClient cliente) =>
        await caso.Candidata.EnviarFormularioAsync(caso.ConvocacaoId, Habilitacao, new { },
            await ETagAsync(caso.Candidata, caso.ConvocacaoId), cliente: cliente);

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

    // O envio, a assunção e o motivo que o edital oferece; devolve o pedido de reenvio do documento de todos.
    private static async Task<object> PrepararAsync(ConvocadaNaPreAnaliseDeTeste caso)
    {
        Guid motivo = await IncluirMotivoAsync(caso);
        await caso.Avaliadora.ConcederConsultaAsync();
        await EnviarAsync(caso);
        using HttpResponseMessage assumido = await caso.AssumirAsync();
        assumido.StatusCode.Should().Be(HttpStatusCode.Created, await assumido.Content.ReadAsStringAsync());
        Guid exigencia = await ExigenciaAsync(caso.Candidata, caso.ConvocacaoId, ProcessoComHabilitacaoDeTeste.DocumentoDeTodos);
        return new { exigenciaId = exigencia, motivoId = motivo, explicacao = "Envie o documento de novo." };
    }

    private static async Task EnviarAsync(ConvocadaNaPreAnaliseDeTeste caso) =>
        await EnviarAceitoAsync(caso.Candidata, caso.ConvocacaoId, await ETagAsync(caso.Candidata, caso.ConvocacaoId));

    private static async Task ReenviarEReabrirAsync(ConvocadaNaPreAnaliseDeTeste caso)
    {
        (await LerCadastroAsync(caso)).Corpo.GetProperty("preAnalise").GetProperty("podeReabrir").GetBoolean().Should().BeFalse();
        await EnviarAsync(caso);
        (JsonElement aberto, string etag) = await LerCadastroAsync(caso);
        aberto.GetProperty("preAnalise").GetProperty("podeReabrir").GetBoolean().Should().BeTrue();

        using HttpResponseMessage reaberta = await PedirAsync(caso, HttpMethod.Post, "/reaberturas", new { }, etag);

        reaberta.StatusCode.Should().Be(HttpStatusCode.Created, await reaberta.Content.ReadAsStringAsync());
    }

    private static async Task<DateTimeOffset> ConcluirAsync(ConvocadaNaPreAnaliseDeTeste caso, params object[] pedidos)
    {
        using HttpResponseMessage concluida = await PedirConclusaoAsync(caso, pedidos);
        JsonElement corpo = await concluida.Content.ReadFromJsonAsync<JsonElement>();
        concluida.StatusCode.Should().Be(HttpStatusCode.Created, corpo.ToString());
        return corpo.GetProperty("registradoEm").GetDateTimeOffset();
    }

    private static async Task ConferirPedidoRepetidoRecusadoAsync(ConvocadaNaPreAnaliseDeTeste caso, object pedido)
    {
        using HttpResponseMessage recusada = await PedirConclusaoAsync(caso, [pedido]);
        string corpo = await recusada.Content.ReadAsStringAsync();

        recusada.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        corpo.Should().Contain(JaRegistrado);
    }

    private static async Task<HttpResponseMessage> PedirConclusaoAsync(ConvocadaNaPreAnaliseDeTeste caso, object[] pedidos)
    {
        (JsonElement aberto, string etag) = await LerCadastroAsync(caso);
        return await PedirAsync(caso, HttpMethod.Post, "/conclusoes", Conclusao(aberto, pedidos), etag);
    }

    private static object Conclusao(JsonElement aberto, object[] pedidos) => new
    {
        marcacoes = aberto.GetProperty("itensDeConferencia").EnumerateArray()
            .Select(static item => new { chave = item.GetProperty("chave").GetString(), resposta = "ATENDIDO" }).ToArray(),
        pedidos,
        versaoDasMarcacoes = aberto.TryGetProperty("rascunhoDaConferencia", out JsonElement rascunho) && rascunho.ValueKind == JsonValueKind.Object
            ? rascunho.GetProperty("versaoDasMarcacoes").GetString()
            : null,
    };

    private static async Task<(JsonElement Corpo, string ETag)> LerCadastroAsync(ConvocadaNaPreAnaliseDeTeste caso)
    {
        using HttpResponseMessage lido = await PedirAsync(caso, HttpMethod.Get, "", null, null);
        JsonElement corpo = await lido.Content.ReadFromJsonAsync<JsonElement>();
        lido.StatusCode.Should().Be(HttpStatusCode.OK, corpo.ToString());
        return (corpo, lido.Headers.ETag!.ToString());
    }

    // Os pedidos de quem avalia, no host da candidata, cujo relógio está dentro do prazo de envio.
    private static async Task<HttpResponseMessage> PedirAsync(ConvocadaNaPreAnaliseDeTeste caso, HttpMethod metodo, string sufixo,
        object? corpo, string? etag, (WebApplicationFactory<HostAssemblyMarker> Host, string Chave)? outro = null)
    {
        string assuncao = caso.Avaliadora.Rota(caso.Convocado.Cadastro);
        using HttpClient cliente = (outro?.Host ?? caso.Candidata.Host).CreateClient();
        using HttpRequestMessage pedido = new(metodo, new Uri(assuncao[..^"/assuncao".Length] + sufixo, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, caso.Avaliadora.Conta);
        InscricaoPelaBordaDeTeste.AdicionarCorpoEPrecondicoes(pedido, corpo, etag, metodo, outro?.Chave);
        return await cliente.SendAsync(pedido);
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

    // O motivo desfavorável da análise documental que a pré-análise antecede, incluído no edital já publicado.
    private static Task<Guid> IncluirMotivoAsync(ConvocadaNaPreAnaliseDeTeste caso) => caso.Candidata.ConsultarAsync(async banco =>
    {
        MotivoDeDecisao motivo = MotivoDeDecisao.Criar(new CamposDoMotivo(TipoMotivoDeDecisao.AnaliseDocumental.Codigo(),
            $"ILEGIVEL_{Guid.NewGuid():N}".ToUpperInvariant(), "Documento ilegível (fictício).", null, SentidoDoMotivo.Desfavoravel)).Value!;
        banco.Add(motivo);
        await banco.SaveChangesAsync();
        await LigarMotivoAoProcessoAsync(banco, caso.Candidata.Processo, motivo.Id);
        return motivo.Id;
    });

    private static Task<int> LigarMotivoAoProcessoAsync(UniPlusDbContext banco, ProcessoSeletivo processo, Guid motivoId)
    {
        Guid analise = processo.Etapas.Single(static etapa => etapa.EtapaDePreAnaliseChave is not null).Id;
        return banco.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.motivos_de_decisao_do_processo
                (id, processo_seletivo_id, motivo_de_decisao_origem_id, tipo, codigo, descricao, subclassificacao, sentido,
                 etapa_processo_id, versao_do_edital_de_entrada, created_at)
            SELECT {Guid.CreateVersion7()}, {processo.Id}, id, tipo, codigo, descricao, subclassificacao, sentido,
                {analise}, 1, now()
            FROM selecao.motivos_de_decisao WHERE id = {motivoId}
            """);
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
            servicos.AddSingleton<IUniPlusEncryptionService>(provedor => new Cifra(this, (IUniPlusEncryptionService)(
                original.ImplementationInstance ?? original.ImplementationFactory!(provedor))));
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
