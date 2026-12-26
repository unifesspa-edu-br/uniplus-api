namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Enums;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.EnvioPelaUnidadeDaFaseDeTeste;

/// <summary>
/// As rotas dos arquivos da fase e as do processo contra o host e o armazenamento reais: decide a permissão na unidade, cada
/// rota alcança só o que é dela, e o que fica fora do alcance responde como inexistente.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class DocumentosDaFaseEndpointTests : IClassFixture<MinioContainerFixture>, IAsyncLifetime
{
    private const string NaDona = "leandro.viana";
    private const string NaFase = "betina.neves";
    private const string Inscrita = "caroline.lima";
    private const string ProcessoNaoEncontrado = "uniplus.selecao.processo_seletivo.nao_encontrado";
    private const string DocumentoNaoEncontrado = "uniplus.selecao.documento_a_publicar.nao_encontrado";

    private readonly CascadingFixture _fixture;
    private readonly EnvioPelaUnidadeDaFaseDeTeste _envio;

    public DocumentosDaFaseEndpointTests(CascadingFixture fixture, MinioContainerFixture minio)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        _fixture = fixture;
        _envio = new EnvioPelaUnidadeDaFaseDeTeste(fixture, minio, "uniplus-arquivos-da-fase");
    }

    private IServiceProvider Servicos => _fixture.Factory.Services;

    public async Task InitializeAsync()
    {
        await _envio.PrepararAsync();
        foreach (string contaId in new[] { NaDona, NaFase, Inscrita })
        {
            await ConcessoesDeTeste.RemoverDaPessoaAsync(Servicos, contaId);
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact(DisplayName = "Quem só tem a permissão na unidade da fase envia, lista, abre e remove o arquivo dela")]
    public async Task UnidadeDaFase_CicloCompletoDoArquivo()
    {
        (ProcessoComResultadosPreliminares processo, string rota) = await DaCgaAsync(nameof(UnidadeDaFase_CicloCompletoDoArquivo));
        await processo.DocumentoDoItemAsync();

        Guid documento = await _envio.EnviarAsync(NaFase, rota);

        (await ListarAsync(rota)).Should().Equal(documento);
        ExigirLeituraRegistrada(await AbrirERegistrarAsync(NaFase, $"{rota}/{documento}"), documento,
            PermissaoSelecao.DocumentosDaFasePublicar, ClassificacaoDeProtecao.Pessoal);
        using HttpResponseMessage removido = await EnviarAsync(Pedido(HttpMethod.Delete, NaFase, $"{rota}/{documento}"));
        removido.StatusCode.Should().Be(HttpStatusCode.NoContent, await removido.Content.ReadAsStringAsync());
        (await ListarAsync(rota)).Should().BeEmpty();
    }

    [Theory(DisplayName = "Quem perde a permissão enquanto o pedido espera o processo não confirma nem remove o arquivo da fase")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PermissaoRetiradaDuranteAEspera_404SemAlterar(bool confirmando)
    {
        (ProcessoComResultadosPreliminares processo, string rota) = await DaCgaAsync($"{nameof(PermissaoRetiradaDuranteAEspera_404SemAlterar)}_{confirmando}");
        (Guid documento, string etag) = await _envio.IniciarEGravarAsync(NaFase, rota);
        HttpRequestMessage pedido = confirmando
            ? Pedido(HttpMethod.Post, NaFase, $"{rota}/{documento}/confirmacao", new { etag })
            : Pedido(HttpMethod.Delete, NaFase, $"{rota}/{documento}");

        using HttpResponseMessage resposta = await RetirarAPermissaoEnquantoEsperaAsync(processo.ProcessoId, pedido);

        await PublicarAtoAvulsoEndpointTests.ExigirProblemaAsync(resposta, ProcessoNaoEncontrado, HttpStatusCode.NotFound);
        (await SituacaoAsync(documento)).Should().Be(StatusArquivoEnviado.Pendente);
    }

    private async Task<HttpResponseMessage> RetirarAPermissaoEnquantoEsperaAsync(Guid processoId, HttpRequestMessage pedido)
    {
        await using SessaoQueRetemProcessoOuRascunho retida =
            await SessaoQueRetemProcessoOuRascunho.AbrirAsync(_fixture.ConnectionString, processoId);
        Task<HttpResponseMessage> resposta = EnviarAsync(pedido);
        await retida.AguardarOperacaoEsperandoAsync();
        await ConcessoesDeTeste.RemoverDaPessoaAsync(Servicos, NaFase);
        await retida.LiberarAsync();

        return await resposta;
    }

    private async Task<StatusArquivoEnviado> SituacaoAsync(Guid documentoId)
    {
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().DocumentosAPublicar.AsNoTracking()
            .Where(d => d.Id == documentoId).Select(d => d.Situacao).SingleAsync();
    }

    [Fact(DisplayName = "O arquivo da unidade dona e o de outra fase respondem como inexistentes ao confirmar, abrir e remover")]
    public async Task ArquivoAlheio_404EmCadaRota()
    {
        (ProcessoComResultadosPreliminares processo, string rota) = await DaCgaAsync(nameof(ArquivoAlheio_404EmCadaRota));
        Guid[] alheios = [await processo.DocumentoDoItemAsync(), await SemearDeOutraFaseAsync(processo.ProcessoId)];

        foreach (Guid alheio in alheios)
        {
            await ExigirForaDoAlcanceAsync(NaFase, $"{rota}/{alheio}");
        }

        (await ListarAsync(rota)).Should().BeEmpty();
    }

    [Fact(DisplayName = "O item da fase não sai com o arquivo da unidade dona nem com o de outra fase, e a recusa é a do inexistente")]
    public async Task Publicacao_ArquivoAlheio_Recusa()
    {
        (ProcessoComResultadosPreliminares processo, _) = await DaCgaAsync(nameof(Publicacao_ArquivoAlheio_Recusa));
        using HttpResponseMessage inexistente = await PublicarAsync(processo, NaFase, Guid.CreateVersion7());
        await PublicarAtoAvulsoEndpointTests.ExigirProblemaAsync(inexistente, "uniplus.selecao.ato_do_processo.documento_nao_encontrado");
        string recusa = await PublicacaoDoItemNaUnidadeDaFaseEndpointTests.CorpoSemOQueVariaPorPedidoAsync(inexistente);

        foreach (Guid alheio in new[] { await processo.DocumentoDoItemAsync(), await SemearDeOutraFaseAsync(processo.ProcessoId) })
        {
            using HttpResponseMessage resposta = await PublicarAsync(processo, NaFase, alheio);
            (await PublicacaoDoItemNaUnidadeDaFaseEndpointTests.CorpoSemOQueVariaPorPedidoAsync(resposta)).Should().Be(recusa);
        }
    }

    [Fact(DisplayName = "Quem publica na unidade da fase e também na dona usa, no item da fase, o arquivo da unidade dona")]
    public async Task Publicacao_ArquivoDaDonaComAsDuasPermissoes_201()
    {
        (ProcessoComResultadosPreliminares processo, _) = await DaCgaAsync(nameof(Publicacao_ArquivoDaDonaComAsDuasPermissoes_201));
        await ConcederAsync(NaFase, await UnidadeDonaAsync(processo.ProcessoId), PermissaoSelecao.ProcessosPublicar);

        using HttpResponseMessage resposta = await PublicarAsync(processo, NaFase, await processo.DocumentoDoItemAsync());

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "A unidade dona não lista, não confirma, não abre nem remove o arquivo da fase de outra unidade, por rota alguma")]
    public async Task UnidadeDona_ArquivoDeFaseDeOutraUnidade_404()
    {
        (ProcessoComResultadosPreliminares processo, string rota) = await DaCgaAsync(nameof(UnidadeDona_ArquivoDeFaseDeOutraUnidade_404));
        Guid daFase = await _envio.EnviarAsync(NaFase, rota);
        Guid daDona = await processo.DocumentoDoItemAsync();
        await ConcederAsync(NaDona, await UnidadeDonaAsync(processo.ProcessoId), PermissaoSelecao.ProcessosPublicar);

        await ExigirProcessoInexistenteAsync(Pedido(HttpMethod.Get, NaDona, rota));
        (await ListarAsync(RotaDaDona(processo.ProcessoId), NaDona)).Should().Contain(daDona).And.NotContain(daFase);
        await ExigirForaDoAlcanceAsync(NaDona, $"{RotaDaDona(processo.ProcessoId)}/{daFase}");
        (await ListarAsync(rota)).Should().Equal(daFase);
    }

    [Fact(DisplayName = "A unidade dona lista, abre e remove, pela rota do processo, o arquivo de fase que ela mesma conduz")]
    public async Task UnidadeDona_ArquivoDeFaseQueElaConduz_Alcanca()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(
            _fixture, nameof(UnidadeDona_ArquivoDeFaseQueElaConduz_Alcanca),
            ajustar: static o => o with { UnidadeAdministradoraOrigemId = UnidadesDeTeste.Ceps.OrigemId });
        await ConcederAsync(NaFase, UnidadesDeTeste.Ceps.OrigemId, PermissaoSelecao.DocumentosDaFasePublicar);
        await ConcederAsync(NaDona, UnidadesDeTeste.Ceps.OrigemId, PermissaoSelecao.ProcessosPublicar);
        Guid documento = await _envio.EnviarParaOItemAsync(NaFase, processo.ProcessoId, processo.Itens.PreliminarDaFase);
        string caminho = $"{RotaDaDona(processo.ProcessoId)}/{documento}";
        (await ListarAsync(RotaDaDona(processo.ProcessoId), NaDona)).Should().Contain(documento);
        ExigirLeituraRegistrada(await AbrirERegistrarAsync(NaDona, caminho), documento,
            PermissaoSelecao.ProcessosPublicar, ClassificacaoDeProtecao.Interno);
        using HttpResponseMessage removido = await EnviarAsync(Pedido(HttpMethod.Delete, NaDona, caminho));
        removido.StatusCode.Should().Be(HttpStatusCode.NoContent, await removido.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "Retirada a fase antes da confirmação, ela não confirma, o ato não aceita o arquivo e a unidade dona não o alcança")]
    public async Task FaseRetirada_ArquivoPendente_NinguemOAlcanca()
    {
        await using CenarioDaRetificacaoAtomica cenario = await ComFaseAindaNaoIniciadaAsync();
        (string rota, Guid documento, string etag) = await IniciarNoEnsalamentoAsync(cenario.ProcessoId);
        await RetirarOEnsalamentoAsync(cenario);

        await ExigirProcessoInexistenteAsync(Pedido(HttpMethod.Post, NaFase, $"{rota}/{documento}/confirmacao", new { etag }));
        await ExigirAtoAvulsoSemOArquivoAsync(cenario.ProcessoId, documento);
        await ExigirGuardadoForaDoAlcanceDaDonaAsync(cenario.ProcessoId, documento);
    }

    [Fact(DisplayName = "A retificação retira a fase que tem arquivo enviado, e o arquivo fica guardado, fora do alcance da unidade dona")]
    public async Task FaseRetirada_ArquivoEnviado_RetificacaoPublicaEOArquivoFicaGuardado()
    {
        await using CenarioDaRetificacaoAtomica cenario = await ComFaseAindaNaoIniciadaAsync();
        Guid documento = await _envio.EnviarAsync(NaFase, await RotaDoEnsalamentoAsync(cenario.ProcessoId));

        await RetirarOEnsalamentoAsync(cenario);

        await ExigirGuardadoForaDoAlcanceDaDonaAsync(cenario.ProcessoId, documento);
    }

    [Fact(DisplayName = "Sem a permissão, com a fase inexistente e com o processo inexistente, o corpo do 404 é o mesmo")]
    public async Task SemAcesso_MesmoCorpoDo404()
    {
        (ProcessoComResultadosPreliminares processo, string rota) = await DaCgaAsync(nameof(SemAcesso_MesmoCorpoDo404));

        string semPermissao = await ExigirProcessoInexistenteAsync(Pedido(HttpMethod.Get, NaDona, rota));
        string semFase = await ExigirProcessoInexistenteAsync(Pedido(HttpMethod.Get, NaFase, Rota(processo.ProcessoId, Guid.CreateVersion7())));
        string semProcesso = await ExigirProcessoInexistenteAsync(Pedido(HttpMethod.Get, NaFase, Rota(Guid.CreateVersion7(), Guid.CreateVersion7())));

        semFase.Should().Be(semPermissao);
        semProcesso.Should().Be(semPermissao);
    }

    [Fact(DisplayName = "Quem tem a permissão na unidade da fase e está inscrito no processo recebe 403")]
    public async Task InscritaNoProcesso_403()
    {
        (ProcessoComResultadosPreliminares processo, string rota) = await DaCgaAsync(nameof(InscritaNoProcesso_403));
        await ConcederAsync(Inscrita, UnidadesDeTeste.Cga.OrigemId, PermissaoSelecao.DocumentosDaFasePublicar);
        await AcessoAFaseDoProcessoEndpointTests.InscreverAsync(Servicos, processo.ProcessoId, await VersaoAsync(processo.ProcessoId), Inscrita);

        using HttpResponseMessage resposta = await EnviarAsync(Pedido(HttpMethod.Get, Inscrita, rota));

        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden, await resposta.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "Com o registro de acesso indisponível, a recusa na rota da fase responde 503")]
    public async Task RegistroIndisponivel_503()
    {
        (_, string rota) = await DaCgaAsync(nameof(RegistroIndisponivel_503));
        await using WebApplicationFactory<HostAssemblyMarker> comFalha = _fixture.Factory.WithWebHostBuilder(static construtor =>
            construtor.ConfigureTestServices(static servicos => servicos.TrocarServicoDeTeste(
                ServiceDescriptor.Singleton<IRegistroOperacionalRestrito, AcessoAFaseDoProcessoEndpointTests.RegistroQueFalha>())));
        using HttpClient cliente = comFalha.CreateClient();
        using HttpRequestMessage pedido = Pedido(HttpMethod.Get, NaDona, rota);

        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);

        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable, await resposta.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "Com o registro de acesso indisponível, o arquivo do ato responde 503 sem endereço nas duas rotas, e o do edital abre")]
    public async Task RegistroIndisponivel_ArquivoDoAtoSemEndereco_EditalAbre()
    {
        (ProcessoComResultadosPreliminares processo, string rota) = await DaCgaAsync(nameof(RegistroIndisponivel_ArquivoDoAtoSemEndereco_EditalAbre));
        await ConcederAsync(NaDona, await UnidadeDonaAsync(processo.ProcessoId), PermissaoSelecao.ProcessosPublicar);
        string daDona = RotaDaDona(processo.ProcessoId);

        await ExigirSemEnderecoAsync(NaFase, $"{rota}/{await _envio.EnviarAsync(NaFase, rota)}");
        await ExigirSemEnderecoAsync(NaDona, $"{daDona}/{await processo.DocumentoDoItemAsync()}");
        using HttpResponseMessage doEdital = await AbrirSemRegistroDisponivelAsync(NaDona, $"{daDona}/{await DocumentoDoEditalAsync(processo.ProcessoId)}");

        doEdital.StatusCode.Should().Be(HttpStatusCode.OK, await doEdital.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "A repetição do início do envio com a mesma chave, depois de revogada a concessão, recebe 404, e não o endereço guardado")]
    public async Task RepeticaoDoInicioDepoisDaRevogacao_404()
    {
        (_, string rota) = await DaCgaAsync(nameof(RepeticaoDoInicioDepoisDaRevogacao_404));
        string chave = Guid.CreateVersion7().ToString("N");
        object corpo = new { nomeArquivo = "ato.pdf", tipoDeMidia = TiposDeMidiaDeArquivo.Pdf };
        using HttpResponseMessage primeira = await _envio.ComArmazenamentoAsync(Pedido(HttpMethod.Post, NaFase, rota, corpo, chave));
        primeira.StatusCode.Should().Be(HttpStatusCode.Created, await primeira.Content.ReadAsStringAsync());
        await ConcessoesDeTeste.RemoverDaPessoaAsync(Servicos, NaFase);

        await ExigirProcessoInexistenteAsync(Pedido(HttpMethod.Post, NaFase, rota, corpo, chave));
    }

    [Fact(DisplayName = "O início do envio sem nome e com tipo de mídia não aceito recusa os dois campos juntos")]
    public async Task InicioComDoisCamposInvalidos_422()
    {
        (_, string rota) = await DaCgaAsync(nameof(InicioComDoisCamposInvalidos_422));

        using HttpResponseMessage resposta = await EnviarAsync(Pedido(HttpMethod.Post, NaFase, rota, new { nomeArquivo = " ", tipoDeMidia = "image/png" }));

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
        (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").EnumerateArray()
            .Select(static e => e.GetProperty("field").GetString()).Should().BeEquivalentTo("nomeArquivo", "tipoDeMidia");
    }

    private static HttpRequestMessage PedidoDePublicacao(Guid processoId, Guid itemId, string contaId, Guid documento)
    {
        HttpRequestMessage pedido = Pedido(
            HttpMethod.Post, contaId, $"/api/selecao/processos-seletivos/{processoId}/produtos-previstos/{itemId}/publicacoes");
        pedido.Content = new PublicarProdutoDoEditalEndpointTests.OpcoesDaPublicacao().Corpo(documento);

        return pedido;
    }

    private Task<HttpResponseMessage> PublicarAsync(ProcessoComResultadosPreliminares processo, string contaId, Guid documento) =>
        EnviarAsync(PedidoDePublicacao(processo.ProcessoId, processo.Itens.PreliminarDaFase, contaId, documento));

    /// <summary>O processo cuja unidade dona é outra e cuja fase é da CGA, a rota dos arquivos da fase e a permissão dada nela.</summary>
    private async Task<(ProcessoComResultadosPreliminares Processo, string Rota)> DaCgaAsync(string nome)
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(
            _fixture, nome, ajustar: static o => o with { UnidadeResponsavel = UnidadesDeTeste.Cga });
        await ConcederAsync(NaFase, UnidadesDeTeste.Cga.OrigemId, PermissaoSelecao.DocumentosDaFasePublicar);

        return (processo, Rota(processo.ProcessoId, await _envio.FaseDoItemAsync(processo.ProcessoId, processo.Itens.PreliminarDaFase)));
    }

    private Task<Guid> ConcederAsync(string contaId, Guid unidade, PermissaoSelecao permissao) =>
        ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(Servicos, contaId, unidade, permissao.Codigo);

    // O host que assina o endereço é outro, com registro próprio: o teste entrega a ele o registro que vai consultar.
    private async Task<RegistroDecisaoAcesso> AbrirERegistrarAsync(string contaId, string caminho)
    {
        RegistroDeDecisoesDeTeste registro = new();
        using HttpResponseMessage aberto = await _envio.ComArmazenamentoAsync(Pedido(HttpMethod.Get, contaId, $"{caminho}/acesso"), registro);
        aberto.StatusCode.Should().Be(HttpStatusCode.OK, await aberto.Content.ReadAsStringAsync());
        aberto.Headers.CacheControl!.NoStore.Should().BeTrue();

        return registro.Registrados.Should().ContainSingle(static r => r.ResourceTipo == ResourceTiposSelecao.DocumentoAPublicar).Which;
    }

    private static void ExigirLeituraRegistrada(
        RegistroDecisaoAcesso registro, Guid documento, PermissaoSelecao permissao, ClassificacaoDeProtecao classe) =>
        (registro.ResourceId, registro.InscricaoId, registro.Permitido, registro.Permissao, registro.Sensibilidade)
            .Should().Be(((Guid?)documento, (Guid?)null, true, permissao.Codigo, ValoresCanonicos.De(classe)));

    private Task<HttpResponseMessage> AbrirSemRegistroDisponivelAsync(string contaId, string caminho) =>
        _envio.ComArmazenamentoAsync(
            Pedido(HttpMethod.Get, contaId, $"{caminho}/acesso"), new AcessoAFaseDoProcessoEndpointTests.RegistroQueFalha());

    private async Task ExigirSemEnderecoAsync(string contaId, string caminho)
    {
        using HttpResponseMessage resposta = await AbrirSemRegistroDisponivelAsync(contaId, caminho);
        await PublicarAtoAvulsoEndpointTests.ExigirProblemaAsync(
            resposta, "uniplus.autorizacao.registro_de_acesso.falha_ao_gravar", HttpStatusCode.ServiceUnavailable);
    }

    private async Task<Guid> DocumentoDoEditalAsync(Guid processoId)
    {
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().DocumentosAPublicar.AsNoTracking()
            .Where(d => d.ProcessoSeletivoId == processoId && d.Finalidade == FinalidadeDoDocumento.DocumentoDoEdital)
            .Select(d => d.Id).FirstAsync();
    }

    private async Task<HttpResponseMessage> EnviarAsync(HttpRequestMessage pedido)
    {
        using (pedido)
        {
            using HttpClient cliente = _fixture.Factory.CreateClient();
            return await cliente.SendAsync(pedido);
        }
    }

    private async Task<Guid[]> ListarAsync(string rota, string contaId = NaFase)
    {
        using HttpResponseMessage resposta = await EnviarAsync(Pedido(HttpMethod.Get, contaId, rota));
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());

        return [.. (await resposta.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().Select(static d => d.GetProperty("id").GetGuid())];
    }

    private async Task ExigirInexistenteAsync(HttpRequestMessage pedido)
    {
        using HttpResponseMessage resposta = await EnviarAsync(pedido);
        await PublicarAtoAvulsoEndpointTests.ExigirProblemaAsync(resposta, DocumentoNaoEncontrado, HttpStatusCode.NotFound);
    }

    private async Task<string> ExigirProcessoInexistenteAsync(HttpRequestMessage pedido)
    {
        using HttpResponseMessage resposta = await EnviarAsync(pedido);
        await PublicarAtoAvulsoEndpointTests.ExigirProblemaAsync(resposta, ProcessoNaoEncontrado, HttpStatusCode.NotFound);

        return await PublicacaoDoItemNaUnidadeDaFaseEndpointTests.CorpoSemOQueVariaPorPedidoAsync(resposta);
    }

    private Task<Guid> SemearDeOutraFaseAsync(Guid processoId) => DocumentoDaFaseNoBanco.GravarConfirmadoAsync(Servicos, processoId, Guid.CreateVersion7());

    private async Task<Guid> UnidadeDonaAsync(Guid processoId)
    {
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().ProcessosSeletivos.AsNoTracking()
            .Where(p => p.Id == processoId).Select(p => p.UnidadeAdministradoraOrigemId).SingleAsync();
    }

    private Task<CenarioDaRetificacaoAtomica> ComFaseAindaNaoIniciadaAsync()
    {
        DateTimeOffset inicio = ApoioDaRetificacaoDeFases.Inicio;
        OpcoesDoProcessoSeletivoPublicavel opcoes = new()
        {
            Nome = $"Arquivo de fase retirada {Guid.CreateVersion7()}",
            UnidadeAdministradoraOrigemId = UnidadesDeTeste.Ceps.OrigemId,
            InicioDaFaseDeResultado = inicio,
            FimDasInscricoes = inicio.AddDays(10),
            FasesAdicionais = [FaseDoCronogramaPublicavelDeTeste.Criar(
                FaseDoCronogramaPublicavelDeTeste.OrigemNoEdital("ENSALAMENTO"), 2, inicio.AddDays(20), inicio.AddDays(30))],
        };

        return CenarioDaRetificacaoAtomica.PublicadoComOpcoesAsync(_fixture, opcoes, inicio.AddDays(4));
    }

    private async Task<(string Rota, Guid Documento, string ETag)> IniciarNoEnsalamentoAsync(Guid processoId)
    {
        string rota = await RotaDoEnsalamentoAsync(processoId);
        (Guid documento, string etag) = await _envio.IniciarEGravarAsync(NaFase, rota);

        return (rota, documento, etag);
    }

    private async Task<string> RotaDoEnsalamentoAsync(Guid processoId)
    {
        await ConcederAsync(NaFase, UnidadesDeTeste.Ceps.OrigemId, PermissaoSelecao.DocumentosDaFasePublicar);
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
        Guid fase = await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Set<FaseCronograma>().AsNoTracking()
            .Where(f => f.ProcessoSeletivoId == processoId && f.Codigo == "ENSALAMENTO").Select(f => f.Id).SingleAsync();

        return Rota(processoId, fase);
    }

    private static async Task RetirarOEnsalamentoAsync(CenarioDaRetificacaoAtomica cenario)
    {
        JsonObject configuracao = await ApoioDaRetificacaoDeFases.ConfiguracaoAsync(cenario);
        JsonArray fases = configuracao["cronograma"]!["fases"]!.AsArray();
        fases.Remove(fases.Single(f => f!["chave"]!.GetValue<string>() == "fase_ensalamento"));
        using HttpResponseMessage retificado = await ApoioDaRetificacaoDeFases.EnviarAsync(cenario, configuracao);
        retificado.StatusCode.Should().Be(HttpStatusCode.NoContent, await retificado.Content.ReadAsStringAsync());
    }

    private async Task ExigirAtoAvulsoSemOArquivoAsync(Guid processoId, Guid documento)
    {
        using HttpClient cliente = _fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await PublicarAtoAvulsoEndpointTests.PublicarAvisoAsync(cliente, processoId, documento);

        await PublicarAtoAvulsoEndpointTests.ExigirProblemaAsync(resposta, "uniplus.selecao.ato_do_processo.documento_nao_encontrado");
    }

    private async Task ExigirGuardadoForaDoAlcanceDaDonaAsync(Guid processoId, Guid documento)
    {
        await ConcederAsync(NaDona, await UnidadeDonaAsync(processoId), PermissaoSelecao.ProcessosPublicar);

        (await ListarAsync(RotaDaDona(processoId), NaDona)).Should().NotContain(documento);
        await ExigirForaDoAlcanceAsync(NaDona, $"{RotaDaDona(processoId)}/{documento}");
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
        (await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().DocumentosAPublicar.AsNoTracking()
            .AnyAsync(d => d.Id == documento)).Should().BeTrue();
    }

    private async Task ExigirForaDoAlcanceAsync(string contaId, string caminho)
    {
        await ExigirInexistenteAsync(Pedido(HttpMethod.Post, contaId, $"{caminho}/confirmacao", new { etag = "\"etag\"" }));
        await ExigirInexistenteAsync(Pedido(HttpMethod.Get, contaId, $"{caminho}/acesso"));
        await ExigirInexistenteAsync(Pedido(HttpMethod.Delete, contaId, caminho));
    }

    private static string RotaDaDona(Guid processoId) => $"/api/selecao/processos-seletivos/{processoId}/documentos-a-publicar";

    private async Task<Guid> VersaoAsync(Guid processoId)
    {
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().VersoesConfiguracao.AsNoTracking()
            .Where(v => v.ProcessoSeletivoId == processoId).Select(v => v.Id).SingleAsync();
    }
}
