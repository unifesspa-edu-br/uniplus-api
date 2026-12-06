namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Domain.Entities;
using Domain.ValueObjects;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.FaseDoCronogramaPublicavelDeTeste;

/// <summary>
/// O documento exigido na fase de isenção cujo gatilho cita um dado que só fica conhecido na fase seguinte, pelo HTTP e com a ordem
/// derivada do cronograma: recusado com 422 quando a fase seguinte vem depois, aceito quando ela está marcada para acontecer no mesmo
/// momento da anterior. O dado se situa no catálogo na fase de ensalamento e é coletado pelo formulário de isenção da fase de resultado.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class ExigenciaComDadoDeFasePosteriorEndpointTests(CascadingFixture fixture)
{
    private const string FaseDoDado = "ENSALAMENTO";

    [Fact(DisplayName = "O dado que só fica conhecido na fase seguinte, que vem depois, é recusado no gatilho do documento da fase de isenção")]
    public async Task DadoDaFaseSeguinte_RecusadoNoGatilhoDaFaseAnterior()
    {
        using HttpResponseMessage resposta = await DefinirExigenciaAsync(faseDoDadoNoMesmoMomento: false);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        problema.RootElement.GetProperty("code").GetString().Should().Be("uniplus.selecao.documento_exigido.dado_resolvido_em_fase_posterior");
    }

    [Fact(DisplayName = "O mesmo dado é aceito quando a fase seguinte está marcada para acontecer no mesmo momento da fase de isenção")]
    public async Task DadoDaFaseNoMesmoMomento_AceitoNoGatilhoDaFaseAnterior()
    {
        using HttpResponseMessage resposta = await DefinirExigenciaAsync(faseDoDadoNoMesmoMomento: true);

        resposta.IsSuccessStatusCode.Should().BeTrue(await resposta.Content.ReadAsStringAsync());
    }

    private async Task<HttpResponseMessage> DefinirExigenciaAsync(bool faseDoDadoNoMesmoMomento)
    {
        string sufixo = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        string dado = $"ELEGIVEL_{sufixo}";
        Guid tipoDocumentoId = await SemearCatalogoAsync(dado, $"COMPROVANTE_{sufixo}");
        ProcessoSeletivo processo = await SemearProcessoAsync(dado, faseDoDadoNoMesmoMomento);
        using HttpClient cliente = fixture.Factory.CreateClient();

        return await cliente.SendAsync(Requisicao(processo, dado, tipoDocumentoId));
    }

    private static HttpRequestMessage Requisicao(ProcessoSeletivo processo, string dado, Guid tipoDocumentoId)
    {
        HttpRequestMessage request = new(HttpMethod.Put, new Uri($"/api/selecao/processos-seletivos/{processo.Id}/documentos-exigidos", UriKind.Relative));
        request.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        request.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        request.Content = JsonContent.Create(new[] { new { forma = "DOCUMENTO", documento = DocumentoExigido(processo.CronogramaFases.Single(f => f.Ordem == 1).Id, tipoDocumentoId, dado) } });

        return request;
    }

    private static object DocumentoExigido(Guid faseId, Guid tipoDocumentoId, string dado) => new
    {
        tipoDocumento = new { id = tipoDocumentoId },
        momento = new { faseId, formularioCodigo = FormulariosDoProcessoDeTeste.PedidoDeIsencao },
        aplicabilidade = new
        {
            tipo = "CONDICIONAL",
            condicoes = new[] { new { clausula = 0, dado, operador = "IGUAL", valor = "true" } },
        },
        indeferimento = new { obrigatorio = true, basesLegais = Array.Empty<object>() },
        requisitos = new { formatosPermitidos = "QUALQUER" },
    };

    private async Task<Guid> SemearCatalogoAsync(string dado, string codigoDoDocumento)
    {
        DadoCandidato elegivel = CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado(dado, "Elegível", "Descrição do dado."),
            new DefinicaoDoDado(TipoDoDado.SimOuNao, QuantidadeDeValores.ValorUnico, null, null, FaseDoDado, EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, "Isenção da taxa", HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;
        TipoDocumento tipoDocumento = TipoDocumento.Criar(new DeclaracaoDoTipoDocumento(
            codigoDoDocumento, "Comprovante de elegibilidade", Descricao: null, Categoria: "IDENTIFICACAO",
            FormatosAceitos: null, TamanhoMaximoMb: null, TipoEquivalente: null, ClassificacaoProtecao: ClassificacaoDeProtecao.Pessoal, FinalidadeTratamento: "Comprovação documental do candidato.", HipoteseLegal: HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        db.AddRange(elegivel, tipoDocumento);
        await db.SaveChangesAsync();
        await db.AprovarCatalogoAsync();

        return tipoDocumento.Id;
    }

    private async Task<ProcessoSeletivo> SemearProcessoAsync(string dado, bool faseDoDadoNoMesmoMomento)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, DocumentoAPublicar _) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(db, new OpcoesDoProcessoSeletivoPublicavel
        {
            Nome = $"Dado da fase seguinte {Guid.CreateVersion7()}",
            ColetaSolicitacaoIsencao = true,
            FasesAdicionais = [Criar(FaseDoDado, 2, 3, noMesmoMomentoDaAnterior: faseDoDadoNoMesmoMomento)],
            Complementar = p => ColetarODadoNaIsencao(p, dado),
        });

        return processo;
    }

    private static void ColetarODadoNaIsencao(ProcessoSeletivo processo, string dado)
    {
        Guid fase = processo.CronogramaFases.Single(f => f.Ordem == 1).Id;
        processo.DefinirFormularioSemConjuntoBasico(FormulariosDoProcessoDeTeste.PedidoDeIsencao, fase, obrigatorio: false);
        processo.DefinirDadosColetados(
                FormulariosDoProcessoDeTeste.Codigo(FormulariosDoProcessoDeTeste.PedidoDeIsencao),
                [DadoColetadoDeTeste.Coletando(dado, 0)
                    .ComRotulo("Elegível")
                    .ComObrigatoriedade(Obrigatoriedade.Sempre)
                    .NaSecao(FormularioDeTeste.Secao)
                    .Construir()], Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio)
            .IsSuccess.Should().BeTrue();
    }
}
