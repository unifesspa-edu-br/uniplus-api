namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

[Collection(ColecaoInstantesEmResiduo.Name)]
public sealed class RecusaDaPessoaNaoGravadaTests(InstantesEmResiduoFixture fixture) : IDisposable
{
    private const string Grupo = "COMPOSICAO_FAMILIAR";
    private const string PrimeiraPessoa = "pessoa-gravada-1";
    private const string SegundaPessoa = "pessoa-gravada-2";
    private const string Conta = "conta-recusa-pessoa";

    [Fact(DisplayName = "Recusa de pessoa não gravada não expõe nome nem identificadores das pessoas gravadas")]
    public async Task IniciarEnvio_PessoaNaoGravada_RecusaSemDadosDasPessoas()
    {
        (Guid processo, Guid exigencia) = await PrepararInscricaoAsync();
        using HttpResponseMessage resposta = await SolicitarEnvioAsync(processo, exigencia);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        using JsonDocument json = JsonDocument.Parse(corpo);
        json.RootElement.GetProperty("code").GetString().Should().Be("uniplus.selecao.documento_da_inscricao.ocorrencia_invalida");
        json.RootElement.GetProperty("title").GetString().Should().NotBeNullOrWhiteSpace();
        json.RootElement.GetProperty("detail").GetString().Should().NotBeNullOrWhiteSpace();
        json.RootElement.GetProperty("errors").GetArrayLength().Should().BeGreaterThan(0);
        corpo.Should().NotContain(PersonasDeTeste.NomeFernandaDrumond).And.NotContain(PrimeiraPessoa).And.NotContain(SegundaPessoa);
    }

    public void Dispose() => fixture.Factory.Relogio.Liberar();

    private async Task<(Guid, Guid)> PrepararInscricaoAsync()
    {
        fixture.Factory.Relogio.ParaNo(CenarioDeInscricaoPublicada.DentroDoPeriodo.GetUtcNow());
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ProcessoSeletivo processo = ProcessosDeInscricaoDeTeste.NovoProcessoDeInscricao(nameof(RecusaDaPessoaNaoGravadaTests));
        DocumentoExigido exigencia = Exigencia(processo.CronogramaFases.Single().Id);
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(exigencia, 0, grupoDoFormularioParaRepeticao: Grupo).Value!]).IsSuccess.Should().BeTrue();
        await PublicacaoDoProcessoDeTeste.PublicarEDivulgarAsync(db, processo);
        Guid versao = (await ProcessoSeletivoRepositoryDeTeste.Criar(db).ObterVersoesAsync(processo.Id, CancellationToken.None)).Single().Id;
        await GravarInscricaoAsync(escopo.ServiceProvider, db, processo.Id, versao);
        return (processo.Id, exigencia.Id);
    }

    private static async Task GravarInscricaoAsync(IServiceProvider servicos, UniPlusDbContext db, Guid processo, Guid versao)
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, processo, Conta, TestAuthHandler.DefaultIssuer, versao);
        inscricao.Salvar(PreenchimentoDoCandidato.ParaValidacao(OpcoesDeCursoDaInscricao.Reidratar(null, null), Respostas(), Familia(PrimeiraPessoa, SegundaPessoa), []), Admitidas, PrecondicaoDe(inscricao)).IsSuccess.Should().BeTrue();
        await servicos.GetRequiredService<IInscricaoRepository>().AdicionarAsync(inscricao);
        await db.SaveChangesAsync();
    }

    private static DocumentoExigido Exigencia(Guid fase) => DocumentoExigido.Criar(
        ChaveLocal.Criar("exigencia_familiar").Value!,
        new DocumentoExigidoDeclarado(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "DOCUMENTO_FAMILIAR", "Documento familiar", "PESSOAL", ProtecaoDoDocumentoDeTeste.Pessoal),
            new MomentoDaExigencia(fase, null, FormulariosDoProcessoDeTeste.Codigo(FormulariosDoProcessoDeTeste.Inscricao)),
            new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []), new IndeferimentoDoDocumento(false, null, []),
            RequisitosDoDocumentoDeTeste.Com(FormatosPermitidos.Criar(false, [("PDF", null)]).Value!), null)).Value!;

    private async Task<HttpResponseMessage> SolicitarEnvioAsync(Guid processo, Guid exigencia)
    {
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri($"/api/selecao/processos-seletivos/{processo}/inscricao/documentos/envios", UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, Conta);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.CpfHeader, PersonasDeTeste.FernandaDrumond.Valor);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        pedido.Content = new StringContent(JsonSerializer.Serialize(new { exigenciaId = exigencia, ocorrenciaId = PersonasDeTeste.NomeFernandaDrumond, tipoDeMidia = "application/pdf", tamanhoBytes = 1024 }), Encoding.UTF8, "application/json");
        return await client.SendAsync(pedido);
    }
}
