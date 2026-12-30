namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.DocumentosDoResultado;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.PareceresDaClassificacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;

/// <summary>
/// As rotas do documento do resultado de um processo fictício já calculado, com um parecer para cada inscrição. A conta que calcula a
/// classificação é a que pode publicar os documentos da fase.
/// </summary>
internal sealed class DocumentoPelaRotaDeTeste
{
    internal const string Marlene = ApoioDoCalculoPelaRota.Marlene;

    private readonly CascadingFixture _fixture;
    private readonly WebApplicationFactory<HostAssemblyMarker> _host;
    private readonly Cenario _processo;
    private readonly Guid _calculoId;
    private readonly Guid _versaoId;
    private readonly Guid _itemId;

    private DocumentoPelaRotaDeTeste(
        CascadingFixture fixture, WebApplicationFactory<HostAssemblyMarker> host, Cenario processo, CalculoDaClassificacao calculo, Guid itemId) =>
        (_fixture, _host, _processo, _calculoId, _versaoId, _itemId) = (fixture, host, processo, calculo.Id, calculo.VersaoConfiguracaoId, itemId);

    internal Guid ProcessoId => _processo.Processo.ProcessoId;

    internal Guid[] Inscricoes => [.. _processo.Inscricoes.Values];

    internal Guid ItemId => _itemId;

    internal string Rota => RotaDoItem(ProcessoId, _itemId);

    internal static string RotaDoItem(Guid processoId, Guid itemId) =>
        $"/api/selecao/processos-seletivos/{processoId}/produtos-previstos/{itemId}/documentos-do-resultado";

    /// <summary>A API com o cálculo da classificação e o cadastro de assinantes fictício.</summary>
    internal static WebApplicationFactory<HostAssemblyMarker> CriarHost(CascadingFixture fixture) =>
        HostComCalculoDeTeste.Criar(fixture, umaOpcao: true, comBancaDaClassificacao: true).WithWebHostBuilder(static builder => builder.ConfigureTestServices(static servicos =>
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IAssinanteReader>(new AssinantesDoResultadoDeTeste()))));

    internal static async Task<DocumentoPelaRotaDeTeste> CriarAsync(CascadingFixture fixture, WebApplicationFactory<HostAssemblyMarker> host)
    {
        Cenario processo = await new ApoioDoCalculoPelaRota(fixture).PrepararComNotasAsync();
        Guid calculoId = (await ApoioDoCalculoPelaRota.CorpoAsync(
            await ApoioDoCalculoPelaRota.PedirAsync(host, processo), HttpStatusCode.Created)).GetProperty("id").GetGuid();
        await ConcederAsync(fixture, Marlene, UnidadesDeTeste.Cga.OrigemId, PermissaoSelecao.DocumentosDaFasePublicar);
        return new(fixture, host, processo, await DarPareceresAsync(fixture, calculoId), HostComCalculoDeTeste.Resultado.Id);
    }

    internal static async Task<DocumentoPelaRotaDeTeste> CriarAsync(CascadingFixture fixture, WebApplicationFactory<HostAssemblyMarker> host,
        Cenario processo, Guid calculoId, Guid itemId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        CalculoDaClassificacao calculo = await CenarioDoCalculoDaClassificacao.LerAsync(escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>(), calculoId);
        return new(fixture, host, processo, calculo, itemId);
    }

    internal static Task<Guid> ConcederAsync(CascadingFixture fixture, string conta, Guid unidade, params PermissaoSelecao[] permissoes) =>
        ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(
            fixture.Factory.Services, conta, unidade, [.. permissoes.Select(static permissao => permissao.Codigo)]);

    /// <summary>Muda o número de uma inscrição, calcula de novo e dá os pareceres do cálculo novo.</summary>
    internal async Task RecalcularAsync()
    {
        await new ApoioDoCalculoPelaRota(_fixture).RenumerarAsync(Inscricoes[0], "UNI-99999999");
        Guid calculoId = (await ApoioDoCalculoPelaRota.CorpoAsync(
            await ApoioDoCalculoPelaRota.PedirAsync(_host, _processo), HttpStatusCode.Created)).GetProperty("id").GetGuid();
        await DarPareceresAsync(_fixture, calculoId);
    }

    /// <summary>
    /// Um parecer favorável para cada inscrição do cálculo, em que ninguém foi eliminado em todos os cursos; a que já tem parecer de um
    /// cálculo anterior recebe o que o substitui.
    /// </summary>
    internal static async Task<CalculoDaClassificacao> DarPareceresAsync(CascadingFixture fixture, Guid calculoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        CalculoDaClassificacao calculo = await CenarioDoCalculoDaClassificacao.LerAsync(contexto, calculoId);
        Guid bancaId = (await ProcessoDoEnemPublicadoDeTeste.AtoDaBancaAsync(escopo.ServiceProvider, calculo.ProcessoSeletivoId)).Vinculos.BancaId;
        Guid motivoId = await MotivoDoParecerDeTeste.GravarAsync(contexto, SentidoDoMotivo.Favoravel);
        Dictionary<Guid, Guid> anteriores = await AnterioresAsync(contexto, calculo);
        contexto.PareceresDaClassificacao.AddRange(PareceresFavoraveis(calculo, bancaId, motivoId, anteriores));
        await contexto.SaveChangesAsync();
        return calculo;
    }

    /// <summary>Os pareceres que nenhum outro substituiu no item do cálculo, um por inscrição.</summary>
    private static Task<Dictionary<Guid, Guid>> AnterioresAsync(UniPlusDbContext contexto, CalculoDaClassificacao calculo)
    {
        (Guid processoId, string item, int ciclo) = (calculo.ProcessoSeletivoId, calculo.ItemDoEdital, calculo.CicloDoItem);
        DbSet<ParecerDaClassificacao> pareceres = contexto.PareceresDaClassificacao;
        return pareceres.AsNoTracking()
            .Where(parecer => parecer.ProcessoSeletivoId == processoId && parecer.ItemDoEdital == item && parecer.CicloDoItem == ciclo
                && !pareceres.Any(outro => outro.SubstituiId == parecer.Id))
            .ToDictionaryAsync(static parecer => parecer.InscricaoId, static parecer => parecer.Id);
    }

    private static IEnumerable<ParecerDaClassificacao> PareceresFavoraveis(
        CalculoDaClassificacao calculo, Guid bancaId, Guid motivoId, Dictionary<Guid, Guid> anteriores)
    {
        ConteudoDoParecerDaClassificacao conteudo = new(motivoId, ItensDoEditalDescumpridos.Criar(null, "itensDescumpridos").Value!, null);
        IReadOnlyList<SituacaoDaPessoaNoCalculo> pessoas = SituacaoDaPessoaNoCalculo.DasPessoas(
            calculo, [.. calculo.Inscricoes.Select(static inscricao => inscricao.InscricaoId)]);
        pessoas.Should().NotBeEmpty().And.OnlyContain(static pessoa => pessoa.Sentido == SentidoDoMotivo.Favoravel);
        return pessoas.Select(pessoa => ParecerDaClassificacao.Registrar(
            calculo, pessoa, bancaId, conteudo, new("conta-ficticia", "Avaliadora de Teste", DateTimeOffset.UtcNow),
            anteriores.TryGetValue(pessoa.InscricaoId, out Guid anterior) ? anterior : null));
    }

    internal Task<HttpResponseMessage> PedirAsync(string conta = Marlene, string? chave = null) =>
        EnviarAsync(_host, HttpMethod.Post, Rota, conta, chave ?? Guid.NewGuid().ToString());

    internal Task<HttpResponseMessage> ConsultarAsync(Guid documentoId, string conta = Marlene) =>
        ApoioDoCalculoPelaRota.ConsultarAsync(_host, $"{Rota}/{documentoId}", conta);

    internal Task<HttpResponseMessage> AbrirAsync(
        Guid documentoId, Guid arquivoId, string conta = Marlene, WebApplicationFactory<HostAssemblyMarker>? host = null) =>
        ApoioDoCalculoPelaRota.ConsultarAsync(host ?? _host, $"{Rota}/{documentoId}/arquivos/{arquivoId}/acesso", conta);

    internal async Task<JsonElement> ObterAsync(Guid documentoId) =>
        await ApoioDoCalculoPelaRota.CorpoAsync(await ConsultarAsync(documentoId), HttpStatusCode.OK);

    private static async Task<HttpResponseMessage> EnviarAsync(
        WebApplicationFactory<HostAssemblyMarker> host, HttpMethod metodo, string rota, string conta, string chave)
    {
        using HttpClient cliente = host.CreateClient();
        using HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", chave);
        return await cliente.SendAsync(pedido);
    }

    /// <summary>Grava o pedido sem enviar a mensagem que inicia a geração: o documento continua em geração até o teste terminá-lo.</summary>
    internal async Task<Guid> PedirSemGerarAsync(Guid? itemId = null)
    {
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.UserId.Returns(Marlene);
        usuario.NomeCompleto.Returns("Servidora Fictícia do Pedido");
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        await using IDbContextTransaction transacao = await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Database.BeginTransactionAsync();
        (Result<Guid> resposta, _) = await PedirDocumentoDoResultadoCommandHandler.Handle(Comando(itemId),
            escopo.ServiceProvider.GetRequiredService<ConferenciaDoPedidoDoDocumento>(),
            escopo.ServiceProvider.GetRequiredService<RegistroDoPedidoDoDocumento>(), usuario, TimeProvider.System, CancellationToken.None);
        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        await transacao.CommitAsync();
        return resposta.Value;
    }

    private PedirDocumentoDoResultadoCommand Comando(Guid? itemId) => new(ProcessoId, new(itemId ?? _itemId, _versaoId,
        new(FaseDoResultadoDeTeste.Fase.Id, UnidadesDeTeste.Cga.OrigemId)));

    /// <summary>Termina o documento em geração na situação dada; o pronto tem todas as inscrições no arquivo da classificação.</summary>
    internal async Task TerminarAsync(Guid documentoId, SituacaoDoDocumentoDoResultado situacao, DateTimeOffset? geradoEm = null)
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await using IDbContextTransaction transacao = await contexto.Database.BeginTransactionAsync();
        DocumentoDoResultado documento = (await escopo.ServiceProvider.GetRequiredService<IDocumentosDoResultadoRepository>()
            .ObterParaAlteracaoAsync(documentoId))!;
        Terminar(contexto, documento, situacao, geradoEm).Should().BeTrue();
        await contexto.SaveChangesAsync();
        await transacao.CommitAsync();
    }

    private bool Terminar(UniPlusDbContext contexto, DocumentoDoResultado documento, SituacaoDoDocumentoDoResultado situacao, DateTimeOffset? geradoEm) => situacao switch
    {
        SituacaoDoDocumentoDoResultado.Pronto => DocumentosDoResultadoDeTeste.Concluir(contexto, documento, Inscricoes, geradoEm),
        SituacaoDoDocumentoDoResultado.Falhou => documento.Falhar(FalhaNaGeracaoDoDocumento.ServicoIndisponivel),
        SituacaoDoDocumentoDoResultado.Descartado => documento.Descartar(),
        _ => false,
    };

    internal async Task<Guid> PedirETerminarAsync(SituacaoDoDocumentoDoResultado situacao, DateTimeOffset? geradoEm = null, Guid? itemId = null)
    {
        Guid documentoId = await PedirSemGerarAsync(itemId);
        await TerminarAsync(documentoId, situacao, geradoEm);
        return documentoId;
    }

    internal async Task<Guid> CalcularDefinitivoAsync() => (await ApoioDoCalculoPelaRota.CorpoAsync(
        await ApoioDoCalculoPelaRota.PedirAsync(_host, _processo, item: HostComCalculoDeTeste.Definitivo.Id),
        HttpStatusCode.Created)).GetProperty("id").GetGuid();

    /// <summary>Grava um documento em geração; por padrão, o prazo já passou sem ninguém ter registrado a falha.</summary>
    internal Task<Guid> GravarEmGeracaoAsync(int? versaoDoModelo = null, TimeSpan depois = default) => NoBancoAsync(async contexto =>
    {
        CalculoDaClassificacao calculo = await contexto.CalculosDaClassificacao.AsNoTracking().SingleAsync(item => item.Id == _calculoId);
        return (await DocumentosDoResultadoDeTeste.GravarAsync(contexto, calculo, 'c', SituacaoDoDocumentoDoResultado.EmGeracao,
            versaoDoModelo: versaoDoModelo, depois: depois)).Id;
    });

    /// <summary>Passa uma das inscrições do processo para a conta.</summary>
    internal Task<int> InscreverAsync(string conta) => NoBancoAsync(contexto =>
    {
        Guid inscricaoId = Inscricoes[0];
        return contexto.Inscricoes.Where(inscricao => inscricao.Id == inscricaoId).ExecuteUpdateAsync(alteracao => alteracao
            .SetProperty(static inscricao => inscricao.ContaId, conta)
            .SetProperty(static inscricao => inscricao.EmissorToken, TestAuthHandler.DefaultIssuer));
    });

    /// <summary>Os documentos do processo, do pedido mais antigo ao mais novo.</summary>
    internal Task<List<Guid>> GravadosAsync() => NoBancoAsync(contexto =>
    {
        Guid processoId = ProcessoId;
        return contexto.DocumentosDoResultado.AsNoTracking().Where(documento => documento.ProcessoSeletivoId == processoId)
            .OrderBy(static documento => documento.PedidoEm).Select(static documento => documento.Id).ToListAsync();
    });

    private async Task<T> NoBancoAsync<T>(Func<UniPlusDbContext, Task<T>> ler) => await new ApoioDoCalculoPelaRota(_fixture).NoBancoAsync(ler);
}
