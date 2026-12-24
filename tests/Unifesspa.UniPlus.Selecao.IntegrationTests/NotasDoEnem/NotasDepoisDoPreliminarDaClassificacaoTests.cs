namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Testes.Compartilhado.ArquivoDoInepSintetico;

/// <summary>
/// Contra o host real, depois de publicado o resultado preliminar da classificação, o arquivo de notas não é trocado por outro diferente
/// nem a escolha da linha de um conflito muda (UNI-REQ-0281).
/// </summary>
[Trait("Category", "Integration")]
[Collection(CascadingCollection.Name)]
public sealed class NotasDepoisDoPreliminarDaClassificacaoTests(CascadingFixture fixture)
{
    private const string TravaDoProcesso = "selecao.processos_seletivos";
    private const string ArquivoDepois = "uniplus.selecao.notas_do_enem.arquivo_depois_da_publicacao";
    private const string EscolhaDepois = "uniplus.selecao.notas_do_enem.escolha_da_linha_depois_da_publicacao";
    private const string EnvioSuperado = "uniplus.selecao.notas_do_enem.retorno_de_envio_superado";

    [Fact(DisplayName = "Depois do preliminar, o arquivo diferente é recusado sem gravar e o mesmo arquivo é aceito sem efeito")]
    public async Task Importar_DepoisDoPreliminar_RecusaODiferenteEAceitaOMesmo()
    {
        Cenario cenario = await new ApoioDaImportacaoDeNotasDeTeste(fixture).NovoCenarioAsync(0);
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComResultadoDaClassificacaoDeTeste.Criar(fixture);
        using HttpClient cliente = host.CreateClient();
        Guid primeiro = await ImportarCriandoAsync(cliente, cenario, Arquivo(0));
        await ImportarCriandoAsync(cliente, cenario, OutraNota("700"));
        await PublicarPreliminarAsync(cliente, cenario);

        using HttpResponseMessage diferente = await ImportarAsync(cliente, cenario, OutraNota("800"));
        using HttpResponseMessage mesmo = await ImportarAsync(cliente, cenario, Arquivo(0));

        await ExigirRecusasAsync(diferente, ArquivoDepois);
        mesmo.StatusCode.Should().Be(HttpStatusCode.OK, await mesmo.Content.ReadAsStringAsync());
        (await IdDoLoteAsync(mesmo)).Should().Be(primeiro);
        (await QuantidadeDeLotesAsync(cliente, cenario)).Should().Be(2);
    }

    [Fact(DisplayName = "A recusa do arquivo diferente se acumula com a do envio substituído")]
    public async Task Importar_EnvioSubstituidoDepoisDoPreliminar_AcumulaAsRecusas()
    {
        Cenario cenario = await new ApoioDaImportacaoDeNotasDeTeste(fixture).NovoCenarioAsync(0);
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComResultadoDaClassificacaoDeTeste.Criar(fixture);
        using HttpClient cliente = host.CreateClient();
        await ImportarCriandoAsync(cliente, cenario, Arquivo(0));
        await PublicarPreliminarAsync(cliente, cenario);
        await cenario.GerarOutroEnvioAsync();

        using HttpResponseMessage resposta = await ImportarAsync(cliente, cenario, OutraNota("800"));

        await ExigirRecusasAsync(resposta, EnvioSuperado, ArquivoDepois);
        (await QuantidadeDeLotesAsync(cliente, cenario)).Should().Be(1);
    }

    [Fact(DisplayName = "A troca da linha é aceita antes do preliminar e recusada depois dele, mantida a escolha anterior")]
    public async Task Decidir_TrocaDeLinhaDepoisDoPreliminar_RecusaEMantemAEscolha()
    {
        (Cenario cenario, Guid ocorrencia) = await ApoioDoConflito.PrepararConflitoAsync(fixture);
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComResultadoDaClassificacaoDeTeste.Criar(fixture);
        using HttpClient cliente = host.CreateClient();
        await DecidirAceitandoAsync(cliente, cenario, ocorrencia, 1, "Primeira escolha.");
        await DecidirAceitandoAsync(cliente, cenario, ocorrencia, 2, "Troca antes da publicação.");
        await PublicarPreliminarAsync(cliente, cenario);
        List<Guid> antes = await DecisoesAsync(ocorrencia);

        using HttpResponseMessage troca = await DecidirAsync(cliente, cenario, ocorrencia, 1, "Troca depois da publicação.");

        await ExigirRecusasAsync(troca, EscolhaDepois);
        (await DecisoesAsync(ocorrencia)).Should().HaveCount(2).And.Equal(antes);
        await DecidirAceitandoAsync(cliente, cenario, ocorrencia, 2, "Mesma linha, justificativa completada.");
    }

    [Fact(DisplayName = "O ciclo novo aberto por retificação libera o arquivo diferente e a troca da linha")]
    public async Task CicloNovoPorRetificacao_LiberaAsDuasOperacoes()
    {
        (Cenario cenario, Guid ocorrencia) = await ApoioDoConflito.PrepararConflitoAsync(fixture);
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComResultadoDaClassificacaoDeTeste.Criar(fixture);
        using HttpClient cliente = host.CreateClient();
        await DecidirAceitandoAsync(cliente, cenario, ocorrencia, 1, "Primeira escolha.");
        await PublicarPreliminarAsync(cliente, cenario);
        await RetificarAsync(cenario);

        await DecidirAceitandoAsync(cliente, cenario, ocorrencia, 2, "Troca no ciclo novo.");
        await ImportarCriandoAsync(cliente, cenario, OutraNota("800"));
    }

    [Theory(DisplayName = "A importação e a troca de linha pedidas durante a publicação esperam por ela e são recusadas")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DuranteAPublicacao_EsperaERecusa(bool importacao)
    {
        (Cenario cenario, Guid ocorrencia) = await ApoioDoConflito.PrepararConflitoAsync(fixture);
        RetencaoDaConfirmacao retencao = RetencaoDaConfirmacao.DaPublicacaoDoItem();
        await using WebApplicationFactory<HostAssemblyMarker> host = ComInterceptor(retencao);
        using HttpClient cliente = host.CreateClient();
        await DecidirAceitandoAsync(cliente, cenario, ocorrencia, 1, "Primeira escolha.");
        retencao.Armar(cenario.Processo.ProcessoId, HostComResultadoDaClassificacaoDeTeste.Item.Chave);

        Task<HttpResponseMessage> publicacao = PublicarAsync(cliente, cenario, await DocumentoAsync(cenario));
        using HttpResponseMessage recusada = await PedirComOProcessoTravadoAsync(retencao.AguardarRetidaAsync(), retencao.Liberar, () => importacao
            ? ImportarAsync(cliente, cenario, OutraNota("800")) : DecidirAsync(cliente, cenario, ocorrencia, 2, "Troca durante a publicação."));
        using HttpResponseMessage publicada = await publicacao;

        await ExigirCriadasAsync(publicada);
        await ExigirRecusasAsync(recusada, importacao ? ArquivoDepois : EscolhaDepois);
    }

    [Fact(DisplayName = "A publicação pedida durante a importação espera por ela, e as duas são aceitas")]
    public async Task Publicar_DuranteAImportacao_EsperaPorEla()
    {
        Cenario cenario = await new ApoioDaImportacaoDeNotasDeTeste(fixture).NovoCenarioAsync(0);
        await cenario.EnvioAsync();
        RetencaoDaConfirmacao retencao = RetencaoDaConfirmacao.DaImportacaoDeNotas();
        await using WebApplicationFactory<HostAssemblyMarker> host = ComInterceptor(retencao);
        using HttpClient cliente = host.CreateClient();
        Guid documento = await DocumentoAsync(cenario);
        retencao.Armar(cenario.Processo.ProcessoId);

        Task<HttpResponseMessage> importacao = ImportarAsync(cliente, cenario, Arquivo(0));
        using HttpResponseMessage publicada = await PedirComOProcessoTravadoAsync(
            retencao.AguardarRetidaAsync(), retencao.Liberar, () => PublicarAsync(cliente, cenario, documento));
        using HttpResponseMessage importada = await importacao;

        await ExigirCriadasAsync(importada, publicada);
    }

    private WebApplicationFactory<HostAssemblyMarker> ComInterceptor(IInterceptor interceptor) =>
        EsperaPelaTravaNoHost.Derivar(HostComResultadoDaClassificacaoDeTeste.Criar(fixture))
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
                servicos.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(interceptor))));

    /// <summary>Faz o pedido enquanto outra operação segura o processo, e só a libera depois de ver o pedido esperando por ela.</summary>
    /// <param name="retida">Termina quando a outra operação está segurando o processo, com a conexão dela.</param>
    /// <param name="liberar">Deixa a outra operação terminar.</param>
    /// <param name="pedir">O pedido que espera.</param>
    private async Task<HttpResponseMessage> PedirComOProcessoTravadoAsync(Task<int> retida, Action liberar, Func<Task<HttpResponseMessage>> pedir)
    {
        int quemSegura = await retida;
        Task<HttpResponseMessage> pedido = pedir();
        await SessaoEsperandoBloqueio.AguardarBloqueadaPorAsync(fixture.Factory.Services, quemSegura, TravaDoProcesso);
        liberar();
        return await pedido;
    }

    private static byte[] OutraNota(string nota) => Bytes([Linha(Pessoas[0], 1, [nota, nota, nota, nota, nota])]);

    private static async Task<Guid> ImportarCriandoAsync(HttpClient cliente, Cenario cenario, byte[] arquivo)
    {
        using HttpResponseMessage resposta = await ImportarAsync(cliente, cenario, arquivo);
        await ExigirCriadasAsync(resposta);
        return await IdDoLoteAsync(resposta);
    }

    private Task<Guid> DocumentoAsync(Cenario cenario) => PublicarAtoAvulsoEndpointTests.SemearDocumentoAsync(
        fixture.Factory, cenario.Processo.ProcessoId, TiposDeMidiaDeArquivo.Pdf, "lista-ficticia.pdf");

    private static Task<HttpResponseMessage> PublicarAsync(HttpClient cliente, Cenario cenario, Guid documento) =>
        PublicarProdutoDoEditalEndpointTests.PublicarAsync(cliente, cenario.Processo.ProcessoId, HostComResultadoDaClassificacaoDeTeste.Resultado.Id, documento);

    private async Task PublicarPreliminarAsync(HttpClient cliente, Cenario cenario)
    {
        using HttpResponseMessage resposta = await PublicarAsync(cliente, cenario, await DocumentoAsync(cenario));
        await ExigirCriadasAsync(resposta);
    }

    private static Task<HttpResponseMessage> DecidirAsync(HttpClient cliente, Cenario cenario, Guid ocorrencia, int linha, string justificativa) =>
        ApoioDoConflito.DecidirAsync(cliente, cenario, ocorrencia, cenario.Processo.OfertaTecnologicaId, justificativa, linha);

    private static async Task DecidirAceitandoAsync(HttpClient cliente, Cenario cenario, Guid ocorrencia, int linha, string justificativa)
    {
        using HttpResponseMessage resposta = await DecidirAsync(cliente, cenario, ocorrencia, linha, justificativa);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task ExigirCriadasAsync(params HttpResponseMessage[] respostas)
    {
        foreach (HttpResponseMessage resposta in respostas)
            resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task ExigirRecusasAsync(HttpResponseMessage resposta, params string[] codigos)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
        using JsonDocument documento = await LerAsync(resposta);
        JsonElement raiz = documento.RootElement;
        string?[] lidos = raiz.TryGetProperty("errors", out JsonElement erros)
            ? [.. erros.EnumerateArray().Select(static erro => erro.GetProperty("code").GetString())]
            : [raiz.GetProperty("code").GetString()];
        lidos.Should().Equal(codigos);
    }

    /// <returns>As decisões gravadas do conflito, da mais antiga para a que vale.</returns>
    private async Task<List<Guid>> DecisoesAsync(Guid ocorrencia)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await banco.Set<DecisaoDoConflitoDoInep>().AsNoTracking().Where(decisao => decisao.OcorrenciaId == ocorrencia)
            .OrderBy(static decisao => decisao.DecididoEm).Select(static decisao => decisao.Id).ToListAsync();
    }

    private async Task RetificarAsync(Cenario cenario)
    {
        Guid processoId = cenario.Processo.ProcessoId;
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await PublicarRetificacaoComOProcessoTravadoAsync(banco, processoId);
        VersaoConfiguracao retificada = await banco.VersoesConfiguracao.AsNoTracking().Where(v => v.ProcessoSeletivoId == processoId)
            .OrderByDescending(v => v.NumeroVersao).FirstAsync();
        await RegistrarAtoDaRetificacaoAsync(banco, retificada, await DocumentoAsync(cenario));
        await AguardarVigenciaAsync(retificada.VigenteAPartirDe);
    }

    // A mesma trava do comando de retificação, que ordena a gravação com a cópia dos documentos do preliminar ao acervo.
    private static async Task PublicarRetificacaoComOProcessoTravadoAsync(UniPlusDbContext banco, Guid processoId)
    {
        await using IDbContextTransaction transacao = await banco.Database.BeginTransactionAsync();
        ProcessoSeletivo processo = (await ProcessoSeletivoRepositoryDeTeste.Criar(banco).ObterParaRetificacaoAsync(processoId))!;
        CertameDivulgado certame = (await new CertameDivulgadoRepository(banco).ObterParaMutacaoAsync(processoId, CancellationToken.None))!;
        DadosEdital dados = DadosEdital.Criar(certame.Numero!, certame.InscricoesDe, certame.InscricoesAte, Guid.CreateVersion7()).Value!;
        await PublicacaoDoProcessoDeTeste.PublicarRetificacaoAsync(banco, processoId, processo, dados);
        await transacao.CommitAsync();
    }

    // A retificação de teste cria a versão sem o ato que a registra: ele é gravado aqui, para a leitura dos ciclos saber quando ela foi feita.
    private static async Task RegistrarAtoDaRetificacaoAsync(UniPlusDbContext banco, VersaoConfiguracao retificada, Guid documento)
    {
        banco.AtosDoProcesso.Add(AtoDoProcesso.Registrar(new NovoAtoDoProcesso(
            retificada.AtoCriadorId, retificada.ProcessoSeletivoId, DadosDoAtoDeTeste.TipoRetificacao, "Retificação de teste", "1/2027",
            new DateOnly(2027, 1, 20), "Diretor do CEPS", "ceps", "ps-ficticio", documento, []), DateTimeOffset.UtcNow).Value!);
        await banco.SaveChangesAsync();
    }
}
