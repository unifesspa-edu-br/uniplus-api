namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.DocumentosDoResultado;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

/// <summary>A abertura de um arquivo do documento do resultado pela rota, com o Postgres, a autorização e a assinatura do endereço reais.</summary>
[Trait("Category", "Integration")]
[Collection(CascadingCollection.Name)]
public sealed class AcessoAoArquivoDoResultadoEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string SoIdentificadores = "betina.arquivo.so.identificadores";
    private const string SoSensiveis = "nestor.arquivo.so.sensiveis";

    private static readonly string Identificadores = PermissaoSelecao.DadosIdentificadoresConsultar.Codigo;
    private static readonly string Sensiveis = PermissaoSelecao.DadosSensiveisConsultar.Codigo;

    private readonly WebApplicationFactory<HostAssemblyMarker> _host = DocumentoPelaRotaDeTeste.CriarHost(fixture);

    public async Task InitializeAsync()
    {
        foreach (string conta in new[] { Marlene, SoIdentificadores, SoSensiveis })
            await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, conta);
    }

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [Fact(DisplayName = "Quem pode publicar e consultar os dados recebe o endereço, e a leitura fica registrada uma vez para cada inscrição do arquivo")]
    public async Task Abrir_ComAsPermissoes_RegistraCadaInscricao()
    {
        DocumentoPelaRotaDeTeste rotas = await CriarComTodasAsPermissoesAsync();
        Guid documentoId = await rotas.PedirETerminarAsync(SituacaoDoDocumentoDoResultado.Pronto);
        Guid arquivoId = await PrimeiroArquivoAsync(rotas, documentoId);

        using HttpResponseMessage resposta = await rotas.AbrirAsync(documentoId, arquivoId);

        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        JsonElement acesso = await CorpoAsync(resposta, HttpStatusCode.OK);
        acesso.GetProperty("url").GetString().Should().Contain($"selecao/anexos-do-resultado/{rotas.ProcessoId:D}/");
        acesso.GetProperty("expiraEm").GetDateTimeOffset().Should().BeAfter(DateTimeOffset.UtcNow);
        RegistroDecisaoAcesso[] leituras = LeiturasDasInscricoes(rotas);
        leituras.Select(static leitura => leitura.InscricaoId!.Value).Should().BeEquivalentTo(rotas.Inscricoes);
        leituras.Should().AllSatisfy(static leitura => (leitura.AtorContaId, leitura.Permissao, leitura.Permitido).Should()
            .Be((Marlene, Sensiveis, true)));
    }

    [Fact(DisplayName = "Sem a consulta dos dados identificadores ou sem a dos sensíveis, o arquivo responde 404, e só a negativa fica registrada")]
    public async Task Abrir_SemUmaDasPermissoes_NaoEncontrado()
    {
        await ConcederNaFaseAsync(SoIdentificadores, PermissaoSelecao.DocumentosDaFasePublicar, PermissaoSelecao.DadosIdentificadoresConsultar);
        await ConcederNaFaseAsync(SoSensiveis, PermissaoSelecao.DocumentosDaFasePublicar, PermissaoSelecao.DadosSensiveisConsultar);
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, _host);
        Guid documentoId = await rotas.PedirETerminarAsync(SituacaoDoDocumentoDoResultado.Pronto);
        Guid arquivoId = await PrimeiroArquivoAsync(rotas, documentoId);

        foreach (string conta in new[] { Marlene, SoIdentificadores, SoSensiveis })
        {
            using HttpResponseMessage resposta = await rotas.AbrirAsync(documentoId, arquivoId, conta);
            resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, conta);
        }

        LeiturasDasInscricoes(rotas).Should().BeEmpty();
        Negativas(rotas).Should().BeEquivalentTo([$"{Marlene}:{Identificadores}", $"{SoIdentificadores}:{Sensiveis}", $"{SoSensiveis}:{Identificadores}"]);
    }

    [Fact(DisplayName = "O documento em geração não tem arquivo para abrir, e a recusa não registra leitura")]
    public async Task Abrir_EmGeracao_Recusa()
    {
        DocumentoPelaRotaDeTeste rotas = await CriarComTodasAsPermissoesAsync();
        Guid documentoId = await rotas.PedirSemGerarAsync();

        JsonElement recusa = await CorpoAsync(await rotas.AbrirAsync(documentoId, Guid.CreateVersion7()), HttpStatusCode.UnprocessableEntity);

        recusa.GetRawText().Should().Contain("uniplus.selecao.documento_do_resultado.documento_nao_gerado");
        LeiturasDasInscricoes(rotas).Should().BeEmpty();
    }

    [Fact(DisplayName = "O arquivo do documento pedido por outro item do edital não é aberto por este item")]
    public async Task Abrir_DeOutroItem_NaoEncontrado()
    {
        DocumentoPelaRotaDeTeste rotas = await CriarComTodasAsPermissoesAsync();
        Guid documentoId = await rotas.PedirETerminarAsync(SituacaoDoDocumentoDoResultado.Pronto);
        Guid arquivoId = await PrimeiroArquivoAsync(rotas, documentoId);
        string outroItem = DocumentoPelaRotaDeTeste.RotaDoItem(rotas.ProcessoId, HostComCalculoDeTeste.Definitivo.Id);

        using HttpResponseMessage resposta = await ConsultarAsync(_host, $"{outroItem}/{documentoId}/arquivos/{arquivoId}/acesso");

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        LeiturasDasInscricoes(rotas).Should().BeEmpty();
    }

    [Fact(DisplayName = "Quando a leitura não pode ser registrada, a resposta é 503, sem o endereço")]
    public async Task Abrir_RegistroNaoGravado_NaoEntregaOEndereco()
    {
        DocumentoPelaRotaDeTeste rotas = await CriarComTodasAsPermissoesAsync();
        Guid documentoId = await rotas.PedirETerminarAsync(SituacaoDoDocumentoDoResultado.Pronto);
        Guid arquivoId = await PrimeiroArquivoAsync(rotas, documentoId);
        await using WebApplicationFactory<HostAssemblyMarker> semRegistro = _host.WithWebHostBuilder(static builder =>
            builder.ConfigureTestServices(static servicos =>
                servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IRegistroOperacionalRestrito, RegistroQueFalha>())));

        JsonElement recusa = await CorpoAsync(
            await rotas.AbrirAsync(documentoId, arquivoId, host: semRegistro), HttpStatusCode.ServiceUnavailable);

        recusa.GetProperty("code").GetString().Should().Be("uniplus.autorizacao.registro_de_acesso.falha_ao_gravar");
        recusa.GetRawText().Should().NotContain("anexos-do-resultado");
    }

    [Fact(DisplayName = "A consulta do documento, que mostra quem assina, fica registrada como acesso a dado pessoal")]
    public async Task Obter_ComAPermissao_RegistraOAcesso()
    {
        DocumentoPelaRotaDeTeste rotas = await CriarComTodasAsPermissoesAsync();
        Guid documentoId = await rotas.PedirETerminarAsync(SituacaoDoDocumentoDoResultado.Pronto);
        RegistroDecisaoAcesso[] anteriores = Registrados(rotas);

        await rotas.ObterAsync(documentoId);

        RegistroDecisaoAcesso registro = Registrados(rotas).Except(anteriores).Should().ContainSingle().Subject;
        (registro.AtorContaId, registro.Permissao, registro.Sensibilidade, registro.Permitido).Should()
            .Be((Marlene, PermissaoDePublicarDocumentosDaFase.Codigo, "PESSOAL", true));
    }

    private async Task<DocumentoPelaRotaDeTeste> CriarComTodasAsPermissoesAsync()
    {
        await ConcederNaFaseAsync(Marlene, PermissaoSelecao.DadosIdentificadoresConsultar, PermissaoSelecao.DadosSensiveisConsultar);
        return await DocumentoPelaRotaDeTeste.CriarAsync(fixture, _host);
    }

    private Task<Guid> ConcederNaFaseAsync(string conta, params PermissaoSelecao[] permissoes) =>
        DocumentoPelaRotaDeTeste.ConcederAsync(fixture, conta, UnidadesDeTeste.Cga.OrigemId, permissoes);

    private static async Task<Guid> PrimeiroArquivoAsync(DocumentoPelaRotaDeTeste rotas, Guid documentoId) =>
        (await rotas.ObterAsync(documentoId)).GetProperty("arquivos")[0].GetProperty("id").GetGuid();

    private RegistroDecisaoAcesso[] LeiturasDasInscricoes(DocumentoPelaRotaDeTeste rotas) =>
        [.. Registrados(rotas).Where(static registro => registro.InscricaoId is not null)];

    private string[] Negativas(DocumentoPelaRotaDeTeste rotas) =>
        [.. Registrados(rotas).Where(static registro => !registro.Permitido).Select(static registro => $"{registro.AtorContaId}:{registro.Permissao}")];

    private RegistroDecisaoAcesso[] Registrados(DocumentoPelaRotaDeTeste rotas) =>
        [.. new[] { fixture.Factory.Services, _host.Services }
            .Select(static servicos => servicos.GetRequiredService<RegistroDeDecisoesDeTeste>()).Distinct()
            .SelectMany(static registro => registro.Registrados)
            .Where(registro => registro.ProcessoId == rotas.ProcessoId && registro.AtorContaId is Marlene or SoIdentificadores or SoSensiveis)];

    // Falha só ao registrar a leitura de inscrições: o acesso à rota também é registrado, e passa.
    private sealed class RegistroQueFalha : IRegistroOperacionalRestrito
    {
        public Task RegistrarAsync(IReadOnlyList<RegistroDecisaoAcesso> registros, CancellationToken cancellationToken) =>
            registros.Any(static registro => registro.InscricaoId is not null)
                ? throw new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("o registro não pôde ser gravado"))
                : Task.CompletedTask;
    }
}
