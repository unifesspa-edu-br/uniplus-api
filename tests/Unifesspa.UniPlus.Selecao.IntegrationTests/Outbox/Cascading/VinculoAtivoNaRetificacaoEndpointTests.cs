namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.RetratoDeAtualizacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDaRetificacaoDeFases;

/// <summary>
/// A retificação de um processo com inscrições abertas inclui, na habilitação, o documento exigido só de quem tem vínculo
/// ativo de graduação: é recusada enquanto a proteção do dado aguarda aprovação e aceita depois dela. O rascunho e a
/// inscrição enviada que já existiam continuam legíveis, sem pendência nova, e o comprovante não muda. O rascunho já
/// preenchido é enviado na versão nova sem novo aceite do termo, depois de a pessoa recarregar a inscrição.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class VinculoAtivoNaRetificacaoEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string Dado = "VINCULO_ATIVO_GRADUACAO_UNIFESSPA";
    private const string Chave = "cancelamento_do_vinculo";
    private const string Termo = "TERMO_DA_INSCRICAO";

    private readonly SistemaAcademicoDeTeste _academico = new();

    private VersaoTermoEscolhida? _termo;

    public Task InitializeAsync() => DefinirProtecaoAsync("PENDENTE");

    // O banco é o mesmo dos outros testes da coleção: o dado volta aprovado mesmo quando o teste falha.
    public Task DisposeAsync() => DefinirProtecaoAsync("APROVADA");

    [Fact(DisplayName = "A exigência pelo vínculo ativo espera a aprovação da proteção e não muda as inscrições nem consulta o sistema acadêmico")]
    public async Task Retificar_ExigenciaPeloVinculo_SoDepoisDaAprovacaoESemMudarAsInscricoes()
    {
        await using CenarioDaRetificacaoAtomica cenario = await PublicarAsync();
        await InscreverAsync(cenario);
        Leituras antes = await LerAsync(cenario);
        JsonObject configuracao = ComExigenciaPeloVinculo(await ConfiguracaoAsync(cenario));

        await ConferirRecusaAsync(cenario, configuracao.DeepClone().AsObject());
        (await LerAsync(cenario)).Should().Be(antes);
        await DefinirProtecaoAsync("APROVADA");
        await RetificarComSucessoAsync(cenario, configuracao);

        ConferirInscricoes(antes, await LerAsync(cenario));
        _academico.Consultas.Should().Be(0, "publicar e retificar não dependem do sistema acadêmico");
    }

    [Fact(DisplayName = "O rascunho preenchido antes da retificação é enviado na versão nova, sem novo aceite e sem cobrar o documento da habilitação")]
    public async Task Enviar_RascunhoAnteriorARetificacao_UsaAVersaoNovaDepoisDeRecarregar()
    {
        await DefinirProtecaoAsync("APROVADA");
        await using CenarioDaRetificacaoAtomica cenario = await PublicarAsync();
        await InscreverAsync(cenario);
        JsonElement aberto = await InscricaoAsync(cenario, PersonaDoPedido.Kevin);
        await RetificarComSucessoAsync(cenario, ComExigenciaPeloVinculo(await ConfiguracaoAsync(cenario)));

        await ConferirPaginaAbertaAntesAsync(cenario, aberto);
        JsonElement recarregado = await InscricaoAsync(cenario, PersonaDoPedido.Kevin);
        ConferirPreenchimentoMantido(aberto, recarregado);
        await PedirAsync(cenario, HttpMethod.Post, "/envio", "recibo-da-inscricao", PersonaDoPedido.Kevin, recarregado);

        await ConferirEnvioNaVersaoNovaAsync(cenario);
    }

    private async Task ConferirPaginaAbertaAntesAsync(CenarioDaRetificacaoAtomica cenario, JsonElement aberto)
    {
        using HttpRequestMessage pedido = Pedido(cenario, HttpMethod.Post, "/envio", "recibo-da-inscricao", PersonaDoPedido.Kevin, aberto);
        using HttpResponseMessage resposta = await cenario.Cliente.SendAsync(pedido);

        resposta.StatusCode.Should().Be(HttpStatusCode.PreconditionFailed);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("uniplus.selecao.inscricao.precondicao_falhou");
    }

    private void ConferirPreenchimentoMantido(JsonElement antes, JsonElement depois)
    {
        JsonElement formulario = depois.GetProperty("formulario");
        JsonElement mantidas = formulario.GetProperty("respostas");
        JsonElement anteriores = antes.GetProperty("formulario").GetProperty("respostas");
        JsonElement.DeepEquals(mantidas, anteriores).Should().BeTrue(
            "a retificação não muda as respostas do rascunho; antes: {0}; depois: {1}", anteriores.GetRawText(), mantidas.GetRawText());
        formulario.GetProperty("aceites").EnumerateArray().Should().ContainSingle()
            .Which.GetProperty("versaoId").GetGuid().Should().Be(_termo!.VersaoId);
    }

    private async Task ConferirEnvioNaVersaoNovaAsync(CenarioDaRetificacaoAtomica cenario)
    {
        JsonElement enviada = await InscricaoAsync(cenario, PersonaDoPedido.Kevin);
        JsonElement comprovante = await ComprovanteAsync(cenario, PersonaDoPedido.Kevin);
        Guid versaoNova = (await EstadoDaRetificacaoNoBanco.VersoesAsync(cenario.Servicos, cenario.ProcessoId)).Single(static v => v.NumeroVersao == 2).Id;

        enviada.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("ENVIADA");
        enviada.GetProperty("formulario").GetProperty("versaoFormularioId").GetGuid().Should().Be(versaoNova);
        comprovante.GetProperty("inscricao").GetProperty("vale").GetBoolean().Should().BeTrue();
        comprovante.GetProperty("inscricao").GetProperty("inscricaoId").GetGuid().Should().Be(enviada.GetProperty("id").GetGuid());
        JsonElement formulario = comprovante.GetProperty("formulario");
        formulario.GetProperty("termosAceitos").EnumerateArray().Should().ContainSingle().Which.GetProperty("versaoId").GetGuid().Should().Be(_termo!.VersaoId);
        formulario.GetProperty("documentos").GetArrayLength().Should().Be(0, "os documentos exigidos são todos da habilitação");
    }

    private static async Task ConferirRecusaAsync(CenarioDaRetificacaoAtomica cenario, JsonObject configuracao)
    {
        using HttpResponseMessage resposta = await EnviarAsync(cenario, configuracao);

        RecusaLida recusa = await RecusaLida.DeAsync(resposta);
        recusa.Codigos.Should().Equal("uniplus.selecao.processo_seletivo.dado_com_protecao_pendente");
        (await EstadoDaRetificacaoNoBanco.VersoesAsync(cenario.Servicos, cenario.ProcessoId)).Should().HaveCount(1);
    }

    private static async Task RetificarComSucessoAsync(CenarioDaRetificacaoAtomica cenario, JsonObject configuracao)
    {
        using HttpResponseMessage resposta = await EnviarAsync(cenario, configuracao);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        (await EstadoDaRetificacaoNoBanco.VersoesAsync(cenario.Servicos, cenario.ProcessoId)).Should().HaveCount(2);
    }

    private static void ConferirInscricoes(Leituras antes, Leituras depois)
    {
        depois.Comprovante.Should().Be(antes.Comprovante);
        depois.Enviada.Should().Be(antes.Enviada);
        (string[] documentosAntes, string[] pendenciasAntes) = DocumentosEPendencias(antes.Rascunho);
        (string[] documentosDepois, string[] pendenciasDepois) = DocumentosEPendencias(depois.Rascunho);
        pendenciasDepois.Should().Equal(pendenciasAntes);
        documentosDepois.Should().Contain(documentosAntes);
        documentosDepois.Except(documentosAntes, StringComparer.Ordinal).Should().ContainSingle().Which.Should().EndWith(":DEPENDE_DE_FASE_POSTERIOR");
    }

    private static (string[] Documentos, string[] Pendencias) DocumentosEPendencias(string avaliacao)
    {
        JsonNode[] fases = [.. JsonNode.Parse(avaliacao)!["documentos"]!["fases"]!.AsArray().Select(static f => f!)];
        return (
            [.. fases.SelectMany(static f => f["documentos"]!.AsArray()).Select(static d => $"{d!["exigenciaId"]}:{d["situacao"]!["codigo"]}")],
            [.. fases.SelectMany(static f => f["pendencias"]!.AsArray()).Select(static p => p!.ToJsonString())]);
    }

    private async Task<Leituras> LerAsync(CenarioDaRetificacaoAtomica cenario) => new(
        Avaliacao(await InscricaoAsync(cenario, PersonaDoPedido.Fernanda)),
        (await ComprovanteAsync(cenario, PersonaDoPedido.Fernanda)).GetRawText(),
        Avaliacao(await InscricaoAsync(cenario, PersonaDoPedido.Kevin)));

    private static string Avaliacao(JsonElement inscricao) => inscricao.GetProperty("avaliacao").GetRawText();

    /// <summary>Fernanda envia a inscrição; Kevin preenche tudo, aceita o termo e só salva o rascunho.</summary>
    private async Task InscreverAsync(CenarioDaRetificacaoAtomica cenario)
    {
        JsonElement daFernanda = await PedirAsync(cenario, HttpMethod.Post, "", "inscricao", PersonaDoPedido.Fernanda);
        await PedirAsync(cenario, HttpMethod.Post, "/envio", "recibo-da-inscricao", PersonaDoPedido.Fernanda, daFernanda);
        JsonElement doKevin = await PedirAsync(cenario, HttpMethod.Post, "", "inscricao", PersonaDoPedido.Kevin);
        await PedirAsync(cenario, HttpMethod.Put, "", "inscricao", PersonaDoPedido.Kevin, doKevin);
    }

    private Task<JsonElement> InscricaoAsync(CenarioDaRetificacaoAtomica cenario, PersonaDoPedido pessoa) =>
        PedirAsync(cenario, HttpMethod.Get, "", "inscricao", pessoa);

    private async Task<JsonElement> ComprovanteAsync(CenarioDaRetificacaoAtomica cenario, PersonaDoPedido pessoa)
    {
        Guid inscricao = (await InscricaoAsync(cenario, pessoa)).GetProperty("id").GetGuid();
        using HttpRequestMessage pedido = PedidoDaPersona.Criar(HttpMethod.Get, $"/api/selecao/inscricoes/{inscricao}/comprovantes/1", "comprovante-inscricao", pessoa);
        return await RespostaAsync(cenario, pedido);
    }

    private async Task<JsonElement> PedirAsync(
        CenarioDaRetificacaoAtomica cenario, HttpMethod metodo, string caminho, string recurso, PersonaDoPedido pessoa, JsonElement? preencher = null)
    {
        using HttpRequestMessage pedido = Pedido(cenario, metodo, caminho, recurso, pessoa, preencher);
        return await RespostaAsync(cenario, pedido);
    }

    private HttpRequestMessage Pedido(
        CenarioDaRetificacaoAtomica cenario, HttpMethod metodo, string caminho, string recurso, PersonaDoPedido pessoa, JsonElement? preencher)
    {
        string rota = $"/api/selecao/processos-seletivos/{cenario.ProcessoId}/inscricao{caminho}";
        HttpRequestMessage pedido = metodo == HttpMethod.Get
            ? PedidoDaPersona.Criar(metodo, rota, recurso, pessoa)
            : PedidoDaPersona.CriarComChaveDeIdempotencia(metodo, rota, recurso, pessoa);
        if (preencher is { } inscricao)
        {
            pedido.Headers.TryAddWithoutValidation("If-Match", inscricao.GetProperty("eTag").GetString());
            pedido.Content = JsonContent.Create(Preenchimento(inscricao, pessoa));
        }

        return pedido;
    }

    private object Preenchimento(JsonElement inscricao, PersonaDoPedido pessoa)
    {
        Dictionary<string, object?> respostas = InscricaoPelaBordaDeTeste.RespostasDoEnvio();
        respostas["NOME"] = pessoa.Nome;
        respostas["CPF"] = pessoa.Cpf;
        return new
        {
            ofertaCursoId = inscricao.GetProperty("escolhasDeCurso").GetProperty("ofertas")[0].GetProperty("ofertaCursoOrigemId").GetGuid(),
            respostas,
            grupos = new { },
            aceites = new[] { new { formularioCodigo = "INSCRICAO", codigo = Termo, versaoId = _termo!.VersaoId, hashVersao = _termo.Conteudo.HashVersao } },
        };
    }

    private static async Task<JsonElement> RespostaAsync(CenarioDaRetificacaoAtomica cenario, HttpRequestMessage pedido)
    {
        using HttpResponseMessage resposta = await cenario.Cliente.SendAsync(pedido);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        return JsonSerializer.Deserialize<JsonElement>(corpo);
    }

    private static JsonObject ComExigenciaPeloVinculo(JsonObject configuracao)
    {
        JsonArray exigencias = configuracao["documentosExigidos"]!["exigencias"]!.AsArray();
        JsonArray regras = configuracao["documentosExigidos"]!["regrasDeComprovacao"]!.AsArray();
        JsonObject exigencia = (JsonObject)exigencias.Single()!.DeepClone();
        JsonObject regra = (JsonObject)regras.Single()!.DeepClone();
        exigencia["chave"] = Chave;
        exigencia["aplicabilidade"] = "CONDICIONAL";
        exigencia["condicoes"] = new JsonArray(new JsonArray(new JsonObject { ["codigoDoDado"] = Dado, ["operador"] = "IGUAL", ["valor"] = true }));
        regra["exigenciaChave"] = Chave;
        exigencias.Add(exigencia);
        regras.Add(regra);
        return configuracao;
    }

    private async Task<CenarioDaRetificacaoAtomica> PublicarAsync()
    {
        _termo = await SemearTermoAsync();
        return await CenarioDaRetificacaoAtomica.PublicadoComOpcoesAsync(fixture, new OpcoesDoProcessoSeletivoPublicavel
        {
            Nome = $"Vínculo ativo na retificação {Guid.CreateVersion7()}",
            InicioDaFaseDeResultado = Inicio,
            FimDasInscricoes = Inicio.AddDays(10),
            FasesAdicionais = [FaseDoCronogramaPublicavelDeTeste.Criar(
                FaseDoCronogramaPublicavelDeTeste.OrigemNoEdital("HABILITACAO") with { OrganizadaEmChamadas = true },
                2, Inicio.AddDays(20), Inicio.AddDays(30))],
            Complementar = ExigirTermoEDocumento,
        }, Inicio.AddDays(4), _academico);
    }

    /// <summary>A retificação lê do catálogo a versão do termo que a configuração cita, e por isso ela precisa existir lá.</summary>
    private async Task<VersaoTermoEscolhida> SemearTermoAsync()
    {
        TermoConsentimento termo = TermoConsentimento.Criar($"Termo da inscrição {Guid.CreateVersion7():N}", "Texto fictício do termo.", "Norma institucional").Value!;
        termo.MarcarRevisado("conta-que-revisou", Inicio).IsSuccess.Should().BeTrue();
        TermoConsentimentoVersao versao = termo.Promover("conta-que-revisou", Inicio).Value!;
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        banco.TermosConsentimento.Add(termo);
        await banco.SaveChangesAsync();
        return new(termo.Id, versao.Id, termo.Codigo.Valor, versao.Numero, new(termo.Nome, versao.Texto, versao.BaseLegal, versao.Hash));
    }

    private void ExigirTermoEDocumento(ProcessoSeletivo processo)
    {
        TermoExigidoFormulario termo = TermoExigidoFormulario.Criar(Termo, 0, _termo!, null, Obrigatoriedade.Sempre).Value!;
        processo.DefinirTermosDoFormulario(PapelDoFormularioDeTeste.Inscricao, [termo]).IsSuccess.Should().BeTrue();
        ExigirDocumentoNaHabilitacao(processo);
    }

    private static void ExigirDocumentoNaHabilitacao(ProcessoSeletivo processo)
    {
        FormularioDeTeste.GarantirFormulario(processo, PapelDoFormularioDeTeste.Habilitacao);
        TipoDocumentoSeedItem tipo = TipoDocumentoSeed.Itens[0];
        DocumentoExigido exigencia = new DocumentoExigidoBuilder().ComChave(ChaveLocal.Criar("documento_da_habilitacao").Value!)
            .NaFase(processo.CronogramaFases.Single(static f => f.Codigo == "HABILITACAO").Id, PapelDoFormularioDeTeste.Habilitacao)
            .ComTipo(new(tipo.Id, tipo.Codigo, tipo.Nome, tipo.Categoria, ProtecaoDoDocumentoDeTeste.De(tipo.ClassificacaoProtecao)))
            .ComPrazoDeEmissao(PrazoDeEmissao.Criar(EscolhaDoPrazoDeEmissao.SemPrazo, null, null, null, null).Value!)
            .ComValidade(ValidadeDoDocumento.Criar(EscolhaDaValidade.NaoExigeDocumentoValido, null, null).Value!)
            .ComIndeferimento(new(true, null, [DocumentoExigidoBaseLegal.Criar("Norma institucional", TipoAbrangencia.InternaNorma, StatusBaseLegal.Resolvido, null).Value!]))
            .Construir();
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(exigencia, 0).Value!]).IsSuccess.Should().BeTrue();
    }

    private async Task DefinirProtecaoAsync(string situacao)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        int alterados = await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE configuracao.dados_do_candidato SET protecao_situacao = {situacao} WHERE codigo = {Dado}");
        alterados.Should().Be(1);
    }

    private sealed record Leituras(string Enviada, string Comprovante, string Rascunho);
}
