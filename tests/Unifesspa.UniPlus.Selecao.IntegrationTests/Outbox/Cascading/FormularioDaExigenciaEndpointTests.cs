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
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Assertions;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O formulário a que o documento exigido pertence, citado pelo código, pelo HTTP: na fase que divide a
/// inscrição e a isenção, o gatilho do documento entregue pela inscrição não cita o dado que só o pedido de
/// isenção, facultativo, coleta; o documento entregue pelo próprio pedido o cita. A condição do gatilho sem dado
/// é recusada com 422 pela conferência do domínio.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class FormularioDaExigenciaEndpointTests
{
    private const string CampoDoDadoDaCondicao = "regrasDeComprovacao[0].documento.aplicabilidade.condicoes[0].dado";

    private readonly CascadingFixture _fixture;

    public FormularioDaExigenciaEndpointTests(CascadingFixture fixture) => _fixture = fixture;

    [Fact(DisplayName = "Na fase que divide inscrição e isenção, o documento entregue pela inscrição que cita dado só do pedido de isenção é recusado com 422")]
    public async Task DefinirDocumentosExigidos_DocumentoDaInscricaoCitaDadoDoPedidoDeIsencao_Recusa()
    {
        (ProcessoSeletivo processo, Guid tipoDocumentoId, string bolsista) = await SemearCenarioAsync();
        using HttpClient client = _fixture.Factory.CreateClient();

        HttpResponseMessage resposta = await PutDocumentosExigidosAsync(
            client, processo.Id, [RegraDoDocumentoCondicionadaA(bolsista, tipoDocumentoId, processo.CronogramaFases.Single().Id, FormulariosDoProcessoDeTeste.Inscricao)]);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "Na fase que divide inscrição e isenção, o documento entregue pelo próprio pedido de isenção pode citar o dado que ele coleta")]
    public async Task DefinirDocumentosExigidos_DocumentoDoPedidoDeIsencaoCitaDadoDoPedido_Aceita()
    {
        (ProcessoSeletivo processo, Guid tipoDocumentoId, string bolsista) = await SemearCenarioAsync();
        using HttpClient client = _fixture.Factory.CreateClient();

        HttpResponseMessage resposta = await PutDocumentosExigidosAsync(
            client, processo.Id, [RegraDoDocumentoCondicionadaA(bolsista, tipoDocumentoId, processo.CronogramaFases.Single().Id, FormulariosDoProcessoDeTeste.PedidoDeIsencao)]);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "O documento exigido sem o código do formulário é recusado com 422 e o código do erro diz que o código é obrigatório")]
    public async Task DefinirDocumentosExigidos_SemCodigoDoFormulario_Recusa()
    {
        (ProcessoSeletivo processo, Guid tipoDocumentoId, string bolsista) = await SemearCenarioAsync();
        using HttpClient client = _fixture.Factory.CreateClient();

        HttpResponseMessage resposta = await PutDocumentosExigidosAsync(
            client, processo.Id, [RegraDoDocumentoCondicionadaA(bolsista, tipoDocumentoId, processo.CronogramaFases.Single().Id, formularioCodigo: null)]);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        problema.RootElement.GetProperty("code").GetString().Should().Be("uniplus.selecao.formulario_processo.codigo_obrigatorio");
    }

    [Fact(DisplayName = "O documento exigido com o código do formulário ausente do corpo é recusado com 422 e o código do erro diz que o código é obrigatório")]
    public async Task DefinirDocumentosExigidos_CodigoDoFormularioAusenteDoCorpo_Recusa()
    {
        (ProcessoSeletivo processo, Guid tipoDocumentoId, string bolsista) = await SemearCenarioAsync();
        using HttpClient client = _fixture.Factory.CreateClient();

        HttpResponseMessage resposta = await PutDocumentosExigidosAsync(
            client, processo.Id, [RegraDoDocumentoComMomento(bolsista, tipoDocumentoId, new { faseId = processo.CronogramaFases.Single().Id })]);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        problema.RootElement.GetProperty("code").GetString().Should().Be("uniplus.selecao.formulario_processo.codigo_obrigatorio");
    }

    [Fact(DisplayName = "O documento exigido que cita um formulário que o processo ainda não tem é aceito com 204 na gravação do rascunho")]
    public async Task DefinirDocumentosExigidos_FormularioInexistente_Aceita()
    {
        (ProcessoSeletivo processo, Guid tipoDocumentoId, string bolsista) = await SemearCenarioAsync();
        using HttpClient client = _fixture.Factory.CreateClient();

        HttpResponseMessage resposta = await PutDocumentosExigidosAsync(
            client, processo.Id, [RegraDoDocumentoCondicionadaA(bolsista, tipoDocumentoId, processo.CronogramaFases.Single().Id, "FORMULARIO_QUE_NAO_EXISTE")]);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "A fase fora do cronograma de uma exigência é recusada com 422, e o formulário inexistente de outra não recusa a gravação")]
    public async Task DefinirDocumentosExigidos_FaseForaEFormularioInexistenteEmExigenciasDiferentes_RecusaSoAFase()
    {
        (ProcessoSeletivo processo, Guid tipoDocumentoId, string bolsista) = await SemearCenarioAsync();
        using HttpClient client = _fixture.Factory.CreateClient();

        HttpResponseMessage resposta = await PutDocumentosExigidosAsync(client, processo.Id,
        [
            RegraDoDocumentoCondicionadaA(bolsista, tipoDocumentoId, Guid.CreateVersion7(), FormulariosDoProcessoDeTeste.PedidoDeIsencao),
            RegraDoDocumentoCondicionadaA(bolsista, tipoDocumentoId, processo.CronogramaFases.Single().Id, "FORMULARIO_QUE_NAO_EXISTE"),
        ]);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        JsonElement[] erros = [.. problema.RootElement.GetProperty("errors").EnumerateArray()];
        erros.Select(static erro => (erro.GetProperty("field").GetString(), erro.GetProperty("code").GetString())).Should().Equal(
            ("regrasDeComprovacao[0].documento.momento.faseId", "uniplus.selecao.documento_exigido.fase_nao_pertence_ao_processo"));
    }

    [Fact(DisplayName = "Dado omitido na condição do gatilho é recusado com 422, no campo do dado da condição, com os índices do pedido")]
    public async Task DefinirDocumentosExigidos_DadoOmitidoNaCondicao_Retorna422NoCampoDoDado()
    {
        (ProcessoSeletivo processo, Guid tipoDocumentoId, string _) = await SemearCenarioAsync();
        using HttpClient client = _fixture.Factory.CreateClient();

        HttpResponseMessage resposta = await PutDocumentosExigidosAsync(
            client, processo.Id, [RegraDoDocumentoComCondicao(new { clausula = 0, operador = "IGUAL", valor = "true" }, tipoDocumentoId, processo)]);

        await RecusaDeObrigatorioDoDominio.ConferirAsync(resposta, CampoDoDadoDaCondicao);
    }

    [Fact(DisplayName = "Dado null na condição do gatilho dá a mesma resposta do omitido")]
    public async Task DefinirDocumentosExigidos_DadoNullNaCondicao_DaAMesmaRespostaDoOmitido()
    {
        (ProcessoSeletivo processo, Guid tipoDocumentoId, string _) = await SemearCenarioAsync();
        using HttpClient client = _fixture.Factory.CreateClient();

        HttpResponseMessage resposta = await PutDocumentosExigidosAsync(
            client, processo.Id, [RegraDoDocumentoComCondicao(new { clausula = 0, dado = (string?)null, operador = "IGUAL", valor = "true" }, tipoDocumentoId, processo)]);

        await RecusaDeObrigatorioDoDominio.ConferirAsync(resposta, CampoDoDadoDaCondicao);
    }

    private static object RegraDoDocumentoComCondicao(object condicao, Guid tipoDocumentoId, ProcessoSeletivo processo) =>
        RegraDoDocumento(new[] { condicao }, tipoDocumentoId, processo.CronogramaFases.Single().Id, FormulariosDoProcessoDeTeste.PedidoDeIsencao);

    private async Task<(ProcessoSeletivo Processo, Guid TipoDocumentoId, string Bolsista)> SemearCenarioAsync()
    {
        string sufixo = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        string bolsista = $"BOLSISTA_{sufixo}";
        Guid tipoDocumentoId = await SemearCatalogoAsync(bolsista, $"COMPROVANTE_BOLSA_{sufixo}");
        return (await SemearProcessoAsync(bolsista), tipoDocumentoId, bolsista);
    }

    private static async Task<HttpResponseMessage> PutDocumentosExigidosAsync(HttpClient client, Guid processoId, object[] corpo)
    {
        using HttpRequestMessage request = new(HttpMethod.Put, new Uri($"/api/selecao/processos-seletivos/{processoId}/documentos-exigidos", UriKind.Relative));
        request.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        request.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        request.Content = JsonContent.Create(corpo);

        return await client.SendAsync(request);
    }

    private static object RegraDoDocumentoCondicionadaA(string dado, Guid tipoDocumentoId, Guid faseId, string? formularioCodigo) =>
        RegraDoDocumentoComMomento(dado, tipoDocumentoId, new { faseId, formularioCodigo });

    private static object RegraDoDocumentoComMomento(string dado, Guid tipoDocumentoId, object momento) =>
        RegraDoDocumento(new[] { new { clausula = 0, dado, operador = "IGUAL", valor = "true" } }, tipoDocumentoId, momento);

    private static object RegraDoDocumento(object[] condicoes, Guid tipoDocumentoId, Guid faseId, string? formularioCodigo) =>
        RegraDoDocumento(condicoes, tipoDocumentoId, new { faseId, formularioCodigo });

    private static object RegraDoDocumento(object[] condicoes, Guid tipoDocumentoId, object momento) => new
    {
        forma = "DOCUMENTO",
        documento = new
        {
            tipoDocumento = new { id = tipoDocumentoId },
            momento,
            aplicabilidade = new { tipo = "CONDICIONAL", condicoes },
            indeferimento = new { obrigatorio = true, basesLegais = Array.Empty<object>() },
            requisitos = new { formatosPermitidos = "QUALQUER" },
        },
    };

    /// <summary>Grava no catálogo o dado da isenção e o tipo de documento; devolve o tipo de documento.</summary>
    private async Task<Guid> SemearCatalogoAsync(string dado, string codigoDoDocumento)
    {
        DadoCandidato bolsista = CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado(dado, "Bolsista", "Descrição do dado."),
            new DefinicaoDoDado(TipoDoDado.SimOuNao, QuantidadeDeValores.ValorUnico, null, null, "RESULTADO_FINAL", EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, "Isenção da taxa", HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;
        TipoDocumento tipoDocumento = TipoDocumento.Criar(new DeclaracaoDoTipoDocumento(
            codigoDoDocumento, "Comprovante de bolsa", Descricao: null, Categoria: "IDENTIFICACAO",
            FormatosAceitos: null, TamanhoMaximoMb: null, TipoEquivalente: null, ClassificacaoProtecao: ClassificacaoDeProtecao.Pessoal, FinalidadeTratamento: "Comprovação documental do candidato.", HipoteseLegal: HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        db.AddRange(bolsista, tipoDocumento);
        await db.SaveChangesAsync();
        await db.AprovarCatalogoAsync();
        return tipoDocumento.Id;
    }

    /// <summary>O processo com a fase única dividida entre inscrição e isenção, e o dado que só o pedido de isenção coleta.</summary>
    private async Task<ProcessoSeletivo> SemearProcessoAsync(string dadoDaIsencao)
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, DocumentoAPublicar _) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(db, new OpcoesDoProcessoSeletivoPublicavel
        {
            Nome = $"Inscrição e isenção na mesma fase {Guid.CreateVersion7()}",
            ColetaSolicitacaoIsencao = true,
            Complementar = p => ColetarDadoNaIsencao(p, dadoDaIsencao),
        });
        return processo;
    }

    private static void ColetarDadoNaIsencao(ProcessoSeletivo processo, string dado)
    {
        processo.DefinirFormularioSemConjuntoBasico(
            FormulariosDoProcessoDeTeste.PedidoDeIsencao, processo.CronogramaFases.Single().Id, obrigatorio: false);
        processo.DefinirDadosColetados(
                FormulariosDoProcessoDeTeste.Codigo(FormulariosDoProcessoDeTeste.PedidoDeIsencao),
                [DadoColetadoDeTeste.Coletando(dado, 0)
                    .ComRotulo("Bolsista")
                    .ComObrigatoriedade(Obrigatoriedade.Sempre)
                    .NaSecao(FormularioDeTeste.Secao)
                    .Construir()], Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio)
            .IsSuccess.Should().BeTrue();
    }
}
