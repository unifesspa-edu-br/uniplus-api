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
using Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.RetratoDeAtualizacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDaRetificacaoDeFases;

/// <summary>
/// A retificação de um processo com inscrições abertas inclui o formulário e o documento da habilitação, citando a idade no dia
/// do envio dele, que ainda não tem valor: a inscrição continua sendo feita, corrigida, lida e comprovada como antes.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class IdadeNaHabilitacaoNaRetificacaoEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string Dado = "IDADE_NO_ENVIO_DA_HABILITACAO";
    private const string Termo = "TERMO_DA_INSCRICAO";

    private VersaoTermoEscolhida? _termo;

    public Task InitializeAsync() => DefinirProtecaoAsync("APROVADA");

    // O banco é o mesmo dos outros testes da coleção: o dado volta aprovado mesmo quando o teste falha.
    public Task DisposeAsync() => DefinirProtecaoAsync("APROVADA");

    [Fact(DisplayName = "A citação da idade na habilitação espera a aprovação da proteção e não muda o rascunho, a inscrição enviada nem o comprovante")]
    public async Task Retificar_CitacaoNaHabilitacao_SoDepoisDaAprovacaoESemMudarAsInscricoes()
    {
        await DefinirProtecaoAsync("PENDENTE");
        await using CenarioDaRetificacaoAtomica cenario = await PublicarAsync();
        await InscreverAsync(cenario);
        Leituras antes = await LerAsync(cenario);
        JsonObject configuracao = await ComAHabilitacaoAsync(cenario);

        await ConferirRecusaPelaProtecaoAsync(cenario, configuracao.DeepClone().AsObject());
        (await LerAsync(cenario)).Should().Be(antes);
        await DefinirProtecaoAsync("APROVADA");
        await RetificarComSucessoAsync(cenario, configuracao);

        ConferirInscricoes(antes, await LerAsync(cenario));
        await ConferirDonoDoDadoAsync(cenario);
    }

    [Fact(DisplayName = "O rascunho anterior à retificação é enviado na versão nova, com o comprovante sem o documento da habilitação")]
    public async Task Enviar_RascunhoAnteriorARetificacao_EnviaNaVersaoNova()
    {
        await using CenarioDaRetificacaoAtomica cenario = await PublicarAsync();
        await InscreverAsync(cenario);
        await RetificarComSucessoAsync(cenario, await ComAHabilitacaoAsync(cenario));

        await SalvarEEnviarAsync(cenario, PersonaDoPedido.Kevin);

        await ConferirEnvioAsync(cenario, PersonaDoPedido.Kevin, comprovante: 1, versao: 2);
    }

    [Fact(DisplayName = "Quem enviou antes da retificação corrige a inscrição depois dela, na versão em que a enviou, e recebe outro comprovante")]
    public async Task Corrigir_InscricaoEnviadaAntesDaRetificacao_EmiteOutroComprovante()
    {
        await using CenarioDaRetificacaoAtomica cenario = await PublicarAsync();
        await InscreverAsync(cenario);
        await RetificarComSucessoAsync(cenario, await ComAHabilitacaoAsync(cenario));

        await CorrigirAsync(cenario, PersonaDoPedido.Fernanda);

        await ConferirEnvioAsync(cenario, PersonaDoPedido.Fernanda, comprovante: 2, versao: 1);
    }

    [Fact(DisplayName = "A inscrição iniciada depois da retificação é enviada e corrigida")]
    public async Task Inscrever_DepoisDaRetificacao_EnviaECorrige()
    {
        await using CenarioDaRetificacaoAtomica cenario = await PublicarAsync();
        await RetificarComSucessoAsync(cenario, await ComAHabilitacaoAsync(cenario));
        JsonElement iniciada = await PedirAsync(cenario, HttpMethod.Post, "", "inscricao", PersonaDoPedido.Fernanda);

        await PedirAsync(cenario, HttpMethod.Post, "/envio", "recibo-da-inscricao", PersonaDoPedido.Fernanda, iniciada);
        await ConferirEnvioAsync(cenario, PersonaDoPedido.Fernanda, comprovante: 1, versao: 2);
        await CorrigirAsync(cenario, PersonaDoPedido.Fernanda);

        await ConferirEnvioAsync(cenario, PersonaDoPedido.Fernanda, comprovante: 2, versao: 2);
    }

    [Fact(DisplayName = "A citação da idade num formulário da fase da inscrição é recusada")]
    public async Task Retificar_CitacaoNaInscricao_Recusa()
    {
        await using CenarioDaRetificacaoAtomica cenario = await PublicarAsync();
        JsonObject configuracao = await ConfiguracaoAsync(cenario);
        AcrescentarFormulario(configuracao, configuracao, "INSCRICAO", "COMPLEMENTO_POR_IDADE");

        using HttpResponseMessage resposta = await EnviarAsync(cenario, configuracao);

        RecusaLida recusa = await RecusaLida.DeAsync(resposta);
        recusa.Codigos.Should().Contain("uniplus.grafo_formulario.cita_dado_posterior");
        (await EstadoDaRetificacaoNoBanco.VersoesAsync(cenario.Servicos, cenario.ProcessoId)).Should().HaveCount(1);
    }

    private static async Task ConferirRecusaPelaProtecaoAsync(CenarioDaRetificacaoAtomica cenario, JsonObject configuracao)
    {
        using HttpResponseMessage resposta = await EnviarAsync(cenario, configuracao);

        (await resposta.Content.ReadAsStringAsync()).Should().Contain("Idade no envio da habilitação");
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

    // O dado não é coletado e a habilitação é posterior à inscrição: o dono congelado é o formulário que produz o CPF.
    private static async Task ConferirDonoDoDadoAsync(CenarioDaRetificacaoAtomica cenario)
    {
        VersaoConfiguracao vigente = (await EstadoDaRetificacaoNoBanco.VersoesAsync(cenario.Servicos, cenario.ProcessoId))[^1];

        JsonNode.Parse(vigente.ConfiguracaoCongelada)!["documentosExigidos"]!["donosDosDadosCalculados"]!.AsArray()
            .Single(static d => d!["dado"]!.GetValue<string>() == Dado)!["formulario"]!.GetValue<string>().Should().Be("INSCRICAO");
    }

    // A exigência nova aparece na habilitação como algo que ainda se decide, sem pendência para quem se inscreve.
    private static void ConferirInscricoes(Leituras antes, Leituras depois)
    {
        depois.Comprovante.Should().Be(antes.Comprovante);
        depois.Enviada.Should().Be(antes.Enviada);
        (string[] documentosAntes, string[] pendenciasAntes) = DocumentosEPendencias(antes.Rascunho);
        (string[] documentosDepois, string[] pendenciasDepois) = DocumentosEPendencias(depois.Rascunho);
        pendenciasDepois.Should().Equal(pendenciasAntes);
        documentosAntes.Should().BeEmpty("a versão publicada não tem documento na habilitação");
        documentosDepois.Should().ContainSingle().Which.Should().EndWith(":PODE_SER_EXIGIDO");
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
        (await ComprovanteAsync(cenario, PersonaDoPedido.Fernanda, 1)).GetRawText(),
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

    private async Task SalvarEEnviarAsync(CenarioDaRetificacaoAtomica cenario, PersonaDoPedido pessoa)
    {
        JsonElement aberta = await InscricaoAsync(cenario, pessoa);
        JsonElement salva = await PedirAsync(cenario, HttpMethod.Put, "", "inscricao", pessoa, aberta);
        await PedirAsync(cenario, HttpMethod.Post, "/envio", "recibo-da-inscricao", pessoa, salva);
    }

    // A inscrição já enviada não volta a rascunho: a correção é um novo envio com as respostas.
    private async Task CorrigirAsync(CenarioDaRetificacaoAtomica cenario, PersonaDoPedido pessoa)
    {
        JsonElement enviada = await InscricaoAsync(cenario, pessoa);
        await PedirAsync(cenario, HttpMethod.Post, "/envio", "recibo-da-inscricao", pessoa, enviada);
    }

    private async Task ConferirEnvioAsync(CenarioDaRetificacaoAtomica cenario, PersonaDoPedido pessoa, int comprovante, int versao)
    {
        JsonElement enviada = await InscricaoAsync(cenario, pessoa);
        JsonElement emitido = await ComprovanteAsync(cenario, pessoa, comprovante);
        Guid esperada = (await EstadoDaRetificacaoNoBanco.VersoesAsync(cenario.Servicos, cenario.ProcessoId)).Single(v => v.NumeroVersao == versao).Id;

        enviada.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("ENVIADA");
        enviada.GetProperty("formulario").GetProperty("versaoFormularioId").GetGuid().Should().Be(esperada);
        emitido.GetProperty("inscricao").GetProperty("vale").GetBoolean().Should().BeTrue();
        emitido.GetProperty("formulario").GetProperty("documentos").GetArrayLength().Should().Be(0, "os documentos exigidos são todos da habilitação");
    }

    private Task<JsonElement> InscricaoAsync(CenarioDaRetificacaoAtomica cenario, PersonaDoPedido pessoa) =>
        PedirAsync(cenario, HttpMethod.Get, "", "inscricao", pessoa);

    private async Task<JsonElement> ComprovanteAsync(CenarioDaRetificacaoAtomica cenario, PersonaDoPedido pessoa, int numero)
    {
        Guid inscricao = (await InscricaoAsync(cenario, pessoa)).GetProperty("id").GetGuid();
        using HttpRequestMessage pedido = PedidoDaPersona.Criar(HttpMethod.Get, $"/api/selecao/inscricoes/{inscricao}/comprovantes/{numero}", "comprovante-inscricao", pessoa);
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

    /// <summary>
    /// A versão publicada não tem formulário nem documento na habilitação: a retificação inclui os dois, com o documento, a
    /// página e a pergunta só para quem tem 18 anos ou mais.
    /// </summary>
    private async Task<JsonObject> ComAHabilitacaoAsync(CenarioDaRetificacaoAtomica cenario)
    {
        JsonObject modelo = await ConfiguracaoComHabilitacaoAsync();
        JsonObject configuracao = await ConfiguracaoAsync(cenario);
        JsonObject documentos = modelo["documentosExigidos"]!.DeepClone().AsObject();
        JsonObject exigencia = documentos["exigencias"]!.AsArray().Single()!.AsObject();
        exigencia["aplicabilidade"] = "CONDICIONAL";
        exigencia["condicoes"] = APartirDe18Anos();
        configuracao["documentosExigidos"] = documentos;
        AcrescentarFormulario(configuracao, modelo, "HABILITACAO", "HABILITACAO");
        return configuracao;
    }

    // Outro processo, já com a habilitação, fornece o formulário e o documento no formato em que a configuração é exportada.
    private async Task<JsonObject> ConfiguracaoComHabilitacaoAsync()
    {
        await using CenarioDaRetificacaoAtomica modelo = await PublicarAsync(ExigirDocumentoNaHabilitacao);
        return await ConfiguracaoAsync(modelo);
    }

    private static JsonArray APartirDe18Anos() =>
        new(new JsonArray(new JsonObject { ["codigoDoDado"] = Dado, ["operador"] = "MAIOR_IGUAL", ["valor"] = 18 }));

    // A versão só aceita pergunta nova em formulário novo, que entra depois dos que continuam.
    private static void AcrescentarFormulario(JsonObject configuracao, JsonObject origem, string copiaDe, string codigo)
    {
        JsonObject novo = origem["formularios"]!.AsArray()
            .Single(f => f!["codigo"]!.GetValue<string>() == copiaDe)!.DeepClone().AsObject();
        novo["codigo"] = codigo;
        novo["grupos"] = new JsonArray();
        novo["termos"] = new JsonArray();
        novo["itens"] = new JsonArray(PerguntaPelaIdade());
        novo["paginas"]!.AsArray().Single(static p => p!["codigo"]!.GetValue<string>() == "DADOS")!["exibicao"] = APartirDe18Anos();
        configuracao["formularios"]!.AsArray().Add(novo);
    }

    private static JsonObject PerguntaPelaIdade() => new()
    {
        ["codigoDoDado"] = "BAIXA_RENDA",
        ["ordem"] = 1,
        ["paginaCodigo"] = "DADOS",
        ["rotulo"] = "Pergunta feita pela idade",
        ["obrigatoriedade"] = new JsonObject { ["tipo"] = "SEMPRE" },
        ["exibicao"] = APartirDe18Anos(),
    };

    private async Task<CenarioDaRetificacaoAtomica> PublicarAsync(Action<ProcessoSeletivo>? naHabilitacao = null)
    {
        _termo ??= await SemearTermoAsync();
        return await CenarioDaRetificacaoAtomica.PublicadoComOpcoesAsync(fixture, new OpcoesDoProcessoSeletivoPublicavel
        {
            Nome = $"Idade na habilitação pela retificação {Guid.CreateVersion7()}",
            InicioDaFaseDeResultado = Inicio,
            FimDasInscricoes = Inicio.AddDays(10),
            FasesAdicionais = [FaseDaHabilitacao(comFormulario: naHabilitacao is not null)],
            Complementar = processo =>
            {
                ExigirTermo(processo);
                naHabilitacao?.Invoke(processo);
            },
        }, Inicio.AddDays(4));
    }

    // O formulário de teste da habilitação se liga à fase organizada em chamadas, e uma fase assim não publica sem ele.
    private static FaseCronograma FaseDaHabilitacao(bool comFormulario) => FaseDoCronogramaPublicavelDeTeste.Criar(
        FaseDoCronogramaPublicavelDeTeste.OrigemNoEdital("HABILITACAO") with { OrganizadaEmChamadas = comFormulario },
        2, Inicio.AddDays(20), Inicio.AddDays(30));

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

    private void ExigirTermo(ProcessoSeletivo processo)
    {
        TermoExigidoFormulario termo = TermoExigidoFormulario.Criar(Termo, 0, _termo!, null, Obrigatoriedade.Sempre).Value!;
        processo.DefinirTermosDoFormulario(PapelDoFormularioDeTeste.Inscricao, [termo]).IsSuccess.Should().BeTrue();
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
