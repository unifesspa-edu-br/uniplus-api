namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A abertura de um arquivo da lista do resultado da chamada, com o registro por inscrição e as permissões reais.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class AcessoAListaDaChamadaEndpointTests(CascadingFixture fixture, ApiNoInstanteDaPublicacao api)
    : IClassFixture<ApiNoInstanteDaPublicacao>, IAsyncLifetime
{
    private const string SemPublicar = "conta-que-consulta-dados-sem-publicar";
    private const string SemIdentificadores = "conta-que-publica-e-consulta-sensiveis";
    private const string SemSensiveis = "conta-que-publica-e-consulta-identificadores";

    private static readonly string Publicar = PermissaoSelecao.DocumentosDaFasePublicar.Codigo;
    private static readonly string Identificadores = PermissaoSelecao.DadosIdentificadoresConsultar.Codigo;
    private static readonly string Sensiveis = PermissaoSelecao.DadosSensiveisConsultar.Codigo;

    private ResultadoDaChamadaNoHostDeTeste _dados = null!;
    private WebApplicationFactory<HostAssemblyMarker> _api = null!;
    private WebApplicationFactory<HostAssemblyMarker> _host = null!;
    private PublicacaoDoResultadoNoHostDeTeste _publicacao = null!;

    public async Task InitializeAsync()
    {
        await RemoverConcessoesAsync();
        _dados = await ResultadoDaChamadaNoHostDeTeste.CriarComAssinantesAsync(fixture, AssinantesDoResultadoDeTeste.Lista,
            PermissaoSelecao.DadosIdentificadoresConsultar, PermissaoSelecao.DadosSensiveisConsultar);
        await ConcederExtrasAsync();
        _api = api.Sobre(fixture);
        _host = _api.WithWebHostBuilder(static builder => builder.ConfigureServices(static services =>
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IAssinanteReader>(new AssinantesDoResultadoDeTeste()))));
        _publicacao = new(fixture, _dados, _host);
        await TiposDeAtoSeeder.SemearTiposAsync(fixture.Factory.Services,
            [(ProcessoComResultadoConsolidadoDeTeste.Ato, "Resultado da habilitação", true)]);
    }

    public async Task DisposeAsync()
    {
        await _dados.RemoverConcessoesAsync();
        await RemoverConcessoesAsync();
        await _host.DisposeAsync();
    }

    [Fact(DisplayName = "Quem pode publicar e consultar os dados recebe o endereço, e a leitura fica registrada uma vez para cada pessoa da lista")]
    public async Task Abrir_ComAsPermissoes_RegistraCadaInscricao()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(1, 3, 3);
        Guid documento = await PedirSemGerarAsync(convocados.Chamada.Id);
        await ConcluirAsync(documento, [.. convocados.Pessoas.Select(static pessoa => pessoa.InscricaoId)]);
        Guid arquivo = await ArquivoPdfAsync(documento);

        using HttpResponseMessage resposta = await AbrirAsync(Endereco(convocados.Chamada.Id, documento, arquivo));

        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        JsonElement acesso = await CorpoAsync(resposta, HttpStatusCode.OK);
        acesso.GetProperty("url").GetString().Should().Contain($"selecao/anexos-do-resultado/{_dados.Processo.Id:D}/");
        acesso.GetProperty("expiraEm").GetDateTimeOffset()
            .Should().Be(PublicacaoDoResultadoNoHostDeTeste.Agora.Add(ObterAcessoDocumentoAPublicarQueryHandler.TtlLeitura));
        ConferirLeituras(convocados);
    }

    [Theory(DisplayName = "Sem uma das três permissões o arquivo responde 404 com a recusa própria, e só a negativa fica registrada")]
    [InlineData(SemPublicar, "uniplus.selecao.resultado_da_chamada.nao_encontrado")]
    [InlineData(SemIdentificadores, "uniplus.selecao.processo_seletivo.nao_encontrado")]
    [InlineData(SemSensiveis, "uniplus.selecao.processo_seletivo.nao_encontrado")]
    public async Task Abrir_SemUmaPermissao_NaoEncontrado(string conta, string codigo)
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(1, 1, 1);
        Guid documento = await PedirSemGerarAsync(convocados.Chamada.Id);
        await ConcluirAsync(documento, [.. convocados.Pessoas.Select(static pessoa => pessoa.InscricaoId)]);
        Guid arquivo = await ArquivoPdfAsync(documento);

        using HttpResponseMessage resposta = await AbrirAsync(Endereco(convocados.Chamada.Id, documento, arquivo), conta);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ResultadoDaChamadaNoHostDeTeste.RecusaAsync(resposta)).Codigo.Should().Be(codigo);
        LeiturasDasInscricoes().Should().BeEmpty();
        Negativas().Should().Equal(NegativaEsperada(conta));
    }

    [Fact(DisplayName = "Quem está inscrito no processo é recusado com 403, sem registro de leitura nem endereço")]
    public async Task Abrir_InscritaNoProcesso_Impedido()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(1, 1, 1);
        Guid documento = await PedirSemGerarAsync(convocados.Chamada.Id);
        await ConcluirAsync(documento, [.. convocados.Pessoas.Select(static pessoa => pessoa.InscricaoId)]);
        Guid arquivo = await ArquivoPdfAsync(documento);
        // A inscrição vem depois do pedido: quem está inscrito no processo também não pede a lista.
        await _dados.InscreverAsync(ResultadoDaChamadaNoHostDeTeste.PublicaNoCga);

        using HttpResponseMessage resposta = await AbrirAsync(Endereco(convocados.Chamada.Id, documento, arquivo));

        JsonElement recusa = await CorpoAsync(resposta, HttpStatusCode.Forbidden);
        recusa.GetProperty("code").GetString().Should().Be("uniplus.auth.impedido_por_inscricao_no_processo");
        recusa.GetRawText().Should().NotContain("anexos-do-resultado");
        LeiturasDasInscricoes().Should().BeEmpty();
    }

    [Fact(DisplayName = "O documento de outra chamada responde 404, sem registro de leitura")]
    public async Task Abrir_DocumentoDeOutraChamada_NaoEncontrado()
    {
        ConvocadosDaChamadaDeTeste primeira = await _publicacao.ConvocarAsync(1, 1, 1);
        ConvocadosDaChamadaDeTeste outra = await _publicacao.ConvocarAsync(2, 1, 1);
        Guid documento = await PedirSemGerarAsync(primeira.Chamada.Id);
        await ConcluirAsync(documento, [.. primeira.Pessoas.Select(static pessoa => pessoa.InscricaoId)]);
        Guid arquivo = await ArquivoPdfAsync(documento);

        using HttpResponseMessage resposta = await AbrirAsync(Endereco(outra.Chamada.Id, documento, arquivo));

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ResultadoDaChamadaNoHostDeTeste.RecusaAsync(resposta)).Codigo.Should().Be(ResultadoDaChamadaNoHostDeTeste.NaoEncontrado);
        LeiturasDasInscricoes().Should().BeEmpty();
    }

    [Fact(DisplayName = "O arquivo que não é do documento responde 404 como processo não encontrado, sem registro de leitura")]
    public async Task Abrir_ArquivoDeOutroDocumento_NaoEncontrado()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(1, 1, 1);
        Guid documento = await PedirSemGerarAsync(convocados.Chamada.Id);
        await ConcluirAsync(documento, [.. convocados.Pessoas.Select(static pessoa => pessoa.InscricaoId)]);

        using HttpResponseMessage resposta = await AbrirAsync(Endereco(convocados.Chamada.Id, documento, Guid.CreateVersion7()));

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ResultadoDaChamadaNoHostDeTeste.RecusaAsync(resposta)).Codigo
            .Should().Be("uniplus.selecao.processo_seletivo.nao_encontrado");
        LeiturasDasInscricoes().Should().BeEmpty();
    }

    [Fact(DisplayName = "O documento em geração responde 422 documento_nao_gerado, sem registro de leitura")]
    public async Task Abrir_EmGeracao_DocumentoNaoGerado()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(1, 1, 1);
        Guid documento = await PedirSemGerarAsync(convocados.Chamada.Id);

        using HttpResponseMessage resposta = await AbrirAsync(Endereco(convocados.Chamada.Id, documento, Guid.CreateVersion7()));

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await ResultadoDaChamadaNoHostDeTeste.RecusaAsync(resposta)).Codigo
            .Should().Be("uniplus.selecao.documento_do_resultado.documento_nao_gerado");
        LeiturasDasInscricoes().Should().BeEmpty();
    }

    [Fact(DisplayName = "Quando a leitura não pode ser registrada, a resposta é 503, sem o endereço")]
    public async Task Abrir_RegistroNaoGravado_NaoEntregaOEndereco()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(1, 1, 1);
        Guid documento = await PedirSemGerarAsync(convocados.Chamada.Id);
        await ConcluirAsync(documento, [.. convocados.Pessoas.Select(static pessoa => pessoa.InscricaoId)]);
        Guid arquivo = await ArquivoPdfAsync(documento);
        await using WebApplicationFactory<HostAssemblyMarker> semRegistro = _host.WithWebHostBuilder(static builder =>
            builder.ConfigureTestServices(static servicos =>
                servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IRegistroOperacionalRestrito, RegistroQueFalha>())));

        using HttpResponseMessage resposta = await AbrirAsync(Endereco(convocados.Chamada.Id, documento, arquivo), host: semRegistro);

        JsonElement recusa = await CorpoAsync(resposta, HttpStatusCode.ServiceUnavailable);
        recusa.GetProperty("code").GetString().Should().Be("uniplus.autorizacao.registro_de_acesso.falha_ao_gravar");
        recusa.GetRawText().Should().NotContain("anexos-do-resultado");
    }

    private void ConferirLeituras(ConvocadosDaChamadaDeTeste convocados)
    {
        RegistroDecisaoAcesso[] leituras = LeiturasDasInscricoes();
        leituras.Should().HaveCount(convocados.Pessoas.Count);
        leituras.Select(static leitura => leitura.InscricaoId!.Value)
            .Should().BeEquivalentTo(convocados.Pessoas.Select(static pessoa => pessoa.InscricaoId));
        leituras.Should().AllSatisfy(static leitura => (leitura.AtorContaId, leitura.Permissao, leitura.Permitido).Should()
            .Be((ResultadoDaChamadaNoHostDeTeste.PublicaNoCga, Sensiveis, true)));
    }

    private static string NegativaEsperada(string conta) => conta switch
    {
        SemPublicar => $"{SemPublicar}:{Publicar}",
        SemIdentificadores => $"{SemIdentificadores}:{Identificadores}",
        _ => $"{SemSensiveis}:{Sensiveis}",
    };

    private async Task RemoverConcessoesAsync()
    {
        foreach (string conta in new[] { SemPublicar, SemIdentificadores, SemSensiveis })
            await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, conta);
    }

    private async Task ConcederExtrasAsync()
    {
        await _dados.ConcederAsync(SemPublicar, UnidadesDeTeste.Cga.OrigemId,
            PermissaoSelecao.DadosIdentificadoresConsultar, PermissaoSelecao.DadosSensiveisConsultar);
        await _dados.ConcederAsync(SemIdentificadores, UnidadesDeTeste.Cga.OrigemId,
            PermissaoSelecao.DocumentosDaFasePublicar, PermissaoSelecao.DadosSensiveisConsultar);
        await _dados.ConcederAsync(SemSensiveis, UnidadesDeTeste.Cga.OrigemId,
            PermissaoSelecao.DocumentosDaFasePublicar, PermissaoSelecao.DadosIdentificadoresConsultar);
    }

    private string Endereco(Guid chamadaId, Guid documentoId, Guid arquivoId) =>
        $"{_dados.Rota(chamadaId)}/documentos-do-resultado/{documentoId}/arquivos/{arquivoId}/acesso";

    private async Task<HttpResponseMessage> AbrirAsync(string rota, string conta = ResultadoDaChamadaNoHostDeTeste.PublicaNoCga,
        WebApplicationFactory<HostAssemblyMarker>? host = null)
    {
        using HttpClient cliente = (host ?? _host).CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Get, rota);
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        return await cliente.SendAsync(pedido);
    }

    private static async Task<JsonElement> CorpoAsync(HttpResponseMessage resposta, HttpStatusCode esperado)
    {
        using (resposta)
        {
            string corpo = await resposta.Content.ReadAsStringAsync();
            resposta.StatusCode.Should().Be(esperado, corpo);
            using JsonDocument json = JsonDocument.Parse(corpo);
            return json.RootElement.Clone();
        }
    }

    private RegistroDecisaoAcesso[] Registrados() =>
        [.. new[] { fixture.Factory.Services, _api.Services, _host.Services }
            .Select(static servicos => servicos.GetRequiredService<RegistroDeDecisoesDeTeste>()).Distinct()
            .SelectMany(static registro => registro.Registrados)
            .Where(registro => registro.ProcessoId == _dados.Processo.Id)];

    private RegistroDecisaoAcesso[] LeiturasDasInscricoes() =>
        [.. Registrados().Where(static registro => registro.InscricaoId is not null)];

    private string[] Negativas() =>
        [.. Registrados().Where(static registro => !registro.Permitido)
            .Select(static registro => $"{registro.AtorContaId}:{registro.Permissao}")];

    private Task<Guid> ArquivoPdfAsync(Guid documentoId) => _dados.NoBancoAsync(async db =>
    {
        DocumentoDoResultado documento = await db.DocumentosDoResultado.Include(item => item.Arquivos).SingleAsync(item => item.Id == documentoId);
        return documento.Arquivos.Single(static arquivo => arquivo.Formato == FormatoDeDocumento.Pdf).Id;
    });

    private Task<bool> ConcluirAsync(Guid id, Guid[] inscricoes) => _dados.NoBancoAsync(async db =>
    {
        DocumentoDoResultado documento = await db.DocumentosDoResultado.SingleAsync(d => d.Id == id);
        DocumentoAPublicar pdf = DocumentosDoResultadoDeTeste.Gravado(documento.ProcessoSeletivoId, FormatoDeDocumento.Pdf);
        DocumentoAPublicar ods = DocumentosDoResultadoDeTeste.Gravado(documento.ProcessoSeletivoId, FormatoDeDocumento.Ods);
        db.AddRange(pdf, ods);
        bool concluido = documento.Concluir([new(AnexoDoResultado.ResultadoDaHabilitacao, 1, 1, pdf, inscricoes),
            new(AnexoDoResultado.ResultadoDaHabilitacao, 1, 1, ods, inscricoes)], documento.PedidoEm.AddSeconds(1));
        concluido.Should().BeTrue();
        await db.SaveChangesAsync();
        return concluido;
    });

    private async Task<Guid> PedirSemGerarAsync(Guid chamadaId)
    {
        await using AsyncServiceScope escopo = _host.Services.CreateAsyncScope();
        IServiceProvider servicos = escopo.ServiceProvider;
        DefinirIdentidade(servicos, ResultadoDaChamadaNoHostDeTeste.PublicaNoCga);
        await using IDbContextTransaction transacao = await servicos.GetRequiredService<UniPlusDbContext>().Database.BeginTransactionAsync();
        PedirListaDaChamadaCommand pedido = new(_dados.Processo.Id, _dados.Fase.Id, chamadaId, _dados.Preliminar.Id);
        (Result<Guid> resposta, _) = await PedirListaDaChamadaCommandHandler.Handle(pedido,
            servicos.GetRequiredService<ConferenciaDoPedidoDaLista>(), servicos.GetRequiredService<RegistroDoPedidoDoDocumento>(),
            servicos.GetRequiredService<IUserContext>(), servicos.GetRequiredService<TimeProvider>(),
            servicos.GetRequiredService<IUnitOfWork>(), CancellationToken.None);
        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        await transacao.CommitAsync();
        return resposta.Value;
    }

    private static void DefinirIdentidade(IServiceProvider servicos, string conta)
    {
        DefaultHttpContext requisicao = new() { RequestServices = servicos };
        requisicao.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("sub", conta), new Claim("iss", TestAuthHandler.DefaultIssuer), new Claim("jti", Guid.NewGuid().ToString())], "Test"));
        servicos.GetRequiredService<IHttpContextAccessor>().HttpContext = requisicao;
    }

    // Falha só ao registrar a leitura das inscrições: o acesso à rota também é registrado, e passa.
    private sealed class RegistroQueFalha : IRegistroOperacionalRestrito
    {
        public Task RegistrarAsync(IReadOnlyList<RegistroDecisaoAcesso> registros, CancellationToken cancellationToken) =>
            registros.Any(static registro => registro.InscricaoId is not null)
                ? throw new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("o registro não pôde ser gravado"))
                : Task.CompletedTask;
    }
}
