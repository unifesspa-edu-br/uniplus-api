namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.CorpoDoCronogramaComMarca;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

/// <summary>
/// O documento que comprova dado de dentro de um grupo do formulário, pela retificação e pela publicação da configuração importada inteira.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class DadoDeGrupoNaRetificacaoEndpointTests(CascadingFixture fixture)
{
    private const string Conta = "conta_ficticia_dado_de_grupo";
    private const string Chave = "comprovante_da_familia";
    private const string ForaDosFormularios = "uniplus.selecao.documento_exigido.dado_comprovado_fora_do_processo";

    [Fact]
    public async Task Retificar_DocumentoComprovaDadoDoGrupoNovo_PublicaSemMudarAVersaoAnterior()
    {
        (string dado, string tipo) = await SemearCadastrosAsync();
        await using CenarioDaPublicacaoDoRascunho cenario = new(fixture);
        Guid processo = await PublicarAsync(cenario, PrazosNoFuturoDeTeste.Aplicar);
        VersaoConfiguracao anterior = (await VersoesEmOrdemAsync(fixture, processo)).Single();
        using HttpClient cliente = fixture.Factory.CreateClient();
        (JsonObject documento, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        IncluirGrupoEDocumento(documento, dado, tipo, dado);

        await ConferirAnaliseSemErrosAsync(cliente, processo, documento, etag);
        await RetificarAsync(cliente, processo, documento, "001/2026-R1");

        await ConferirVersoesAsync(processo, anterior, dado);
        await ConferirCampoUnicoNoBancoAsync(processo, dado);
        await ConferirCampoUnicoDepoisDeRetificarDeNovoAsync(cliente, processo, dado);
    }

    [Fact]
    public async Task Retificar_DadoForaDosFormularios_RecusaSemCriarVersao()
    {
        (string dado, string tipo) = await SemearCadastrosAsync();
        (string ausente, _) = await SemearCadastrosAsync();
        await using CenarioDaPublicacaoDoRascunho cenario = new(fixture);
        Guid processo = await PublicarAsync(cenario, PrazosNoFuturoDeTeste.Aplicar);
        using HttpClient cliente = fixture.Factory.CreateClient();
        (JsonObject documento, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        IncluirGrupoEDocumento(documento, dado, tipo, ausente);

        using HttpResponseMessage resposta = await EnviarAsync(cliente, processo, documento, "001/2026-R1");

        int posicao = documento["documentosExigidos"]!["exigencias"]!.AsArray().Count - 1;
        (await ErrosDaRecusaAsync(resposta)).Should().Contain(e =>
            e.Codigo == ForaDosFormularios && e.Campo == $"/documentosExigidos/exigencias/{posicao}/dadosComprovados/0");
        (await VersoesAsync(fixture, processo)).Should().Be(1);
    }

    [Fact]
    public async Task PublicarConfiguracaoImportada_DocumentoComprovaDadoDoGrupo_Aceita()
    {
        (string dado, string tipo) = await SemearCadastrosAsync();
        await using CenarioDaPublicacaoDoRascunho cenario = new(fixture);

        Guid processo = await PublicarAsync(cenario, documento => IncluirGrupoEDocumento(documento, dado, tipo, dado));

        ConferirDadoNoGrupo((await VersoesEmOrdemAsync(fixture, processo)).Single(), dado);
        await ConferirCampoUnicoNoBancoAsync(processo, dado);
    }

    private static async Task ConferirAnaliseSemErrosAsync(HttpClient cliente, Guid processo, JsonObject documento, string etag)
    {
        using HttpRequestMessage pedido = PedidoDeAnaliseDeTeste.Pedido(processo, documento, etag);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument analise = JsonDocument.Parse(corpo);
        analise.RootElement.GetProperty("errors").GetArrayLength().Should().Be(0, corpo);
    }

    private async Task ConferirVersoesAsync(Guid processo, VersaoConfiguracao anterior, string dado)
    {
        List<VersaoConfiguracao> versoes = await VersoesEmOrdemAsync(fixture, processo);
        versoes.Should().HaveCount(2);
        versoes[0].HashConfiguracao.Should().Be(anterior.HashConfiguracao);
        versoes[0].ConfiguracaoCongeladaCanonica.Should().Equal(anterior.ConfiguracaoCongeladaCanonica);
        ConferirDadoNoGrupo(versoes[1], dado);
    }

    private static void ConferirDadoNoGrupo(VersaoConfiguracao versao, string dado)
    {
        JsonNode publicada = JsonNode.Parse(versao.ConfiguracaoCongelada)!;
        publicada["dadosDosFormularios"]!.ToJsonString().Should().NotContain(dado);
        publicada["gruposDosFormularios"]!.AsArray().Single()!["subitens"]!.AsArray().Should().ContainSingle();
        publicada["documentosExigidos"]!["exigencias"]!.AsArray().Single(e => e!["chave"]!.GetValue<string>() == Chave)!["dadosComprovados"]!
            .AsArray().Select(static d => d!.GetValue<string>()).Should().Equal(dado);
    }

    private async Task ConferirCampoUnicoNoBancoAsync(Guid processo, string dado)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DadoColetado campo = await banco.Set<DadoColetado>().AsNoTracking().SingleAsync(c => c.ProcessoSeletivoId == processo && c.DadoCodigo == dado);
        campo.GrupoColetadoId.Should().NotBeNull();
        campo.FormularioId.Should().NotBeNull();
    }

    private static async Task<Guid> PublicarAsync(CenarioDaPublicacaoDoRascunho cenario, Action<JsonObject> ajustar)
    {
        await cenario.ConcederConfigurarEPublicarAsync(Conta, UnidadesDeTeste.Ceps.OrigemId);
        CenarioDaPublicacaoDoRascunho.RascunhoPronto rascunho = await cenario.CriarRascunhoCompletoAsync(Conta, ajustar);
        using HttpResponseMessage resposta = await cenario.PublicarAsync(Conta, rascunho);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        return rascunho.Id;
    }

    private async Task ConferirCampoUnicoDepoisDeRetificarDeNovoAsync(HttpClient cliente, Guid processo, string dado)
    {
        (JsonObject vigente, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        await RetificarAsync(cliente, processo, vigente, "001/2026-R2");
        await ConferirCampoUnicoNoBancoAsync(processo, dado);
    }

    private async Task RetificarAsync(HttpClient cliente, Guid processo, JsonObject documento, string numero)
    {
        using HttpResponseMessage resposta = await EnviarAsync(cliente, processo, documento, numero);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private async Task<HttpResponseMessage> EnviarAsync(HttpClient cliente, Guid processo, JsonObject documento, string numero)
    {
        JsonObject corpo = CorpoDa(await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo));
        corpo["numero"] = numero;
        corpo["configuracao"] = documento.DeepClone();
        return await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(cliente, processo, corpo);
    }

    private static void IncluirGrupoEDocumento(JsonObject documento, string dadoDoGrupo, string tipoDeDocumento, string dadoComprovado)
    {
        JsonArray formularios = documento["formularios"]!.AsArray();
        string fase = formularios.Single(static f => f!["codigo"]!.GetValue<string>() == "INSCRICAO")!["faseChave"]!.GetValue<string>();
        formularios.Add(JsonNode.Parse($$"""
            {"codigo":"FAMILIA","obrigatorio":false,"titulo":"Família","faseChave":"{{fase}}",
             "paginas":[{"codigo":"DADOS","tipo":"SECAO","titulo":"Dados"},{"codigo":"REVISAO","tipo":"BLOCO","bloco":"REVISAO_E_ACEITE","titulo":"Revisão"}],
             "grupos":[{"codigo":"PESSOAS_DA_FAMILIA","paginaCodigo":"DADOS","ordem":0,"rotulo":"Pessoas da família","minimo":0,"maximo":5,"incluiCandidato":false,
               "obrigatoriedade":{"tipo":"NUNCA"},"subitens":[{"codigoDoDado":"{{dadoDoGrupo}}","ordem":0,"rotulo":"Nome","obrigatoriedade":{"tipo":"SEMPRE"} }]}]}
            """));
        JsonObject exigidos = (documento["documentosExigidos"] ??= new JsonObject()).AsObject();
        (exigidos["exigencias"] ??= new JsonArray()).AsArray().Add(JsonNode.Parse($$"""
            {"chave":"{{Chave}}","tipoDocumentoCodigo":"{{tipoDeDocumento}}","faseChave":"{{fase}}","formularioCodigo":"FAMILIA","aplicabilidade":"GERAL",
             "obrigatorio":false,"formatosPermitidos":{"qualquer":true},"prazoDeEmissao":{"escolha":"SEM_PRAZO"},
             "validade":{"escolha":"NAO_EXIGE_DOCUMENTO_VALIDO"},"dadosComprovados":["{{dadoComprovado}}"]}
            """));
        (exigidos["regrasDeComprovacao"] ??= new JsonArray()).AsArray().Add(new JsonObject { ["forma"] = "DOCUMENTO", ["exigenciaChave"] = Chave });
    }

    private async Task<(string Dado, string Tipo)> SemearCadastrosAsync()
    {
        string sufixo = Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
        DadoCandidato dado = CriacaoDoDado.CriarDoAdministrador(
            new DescritivoDoDado($"NOME_DA_PESSOA_{sufixo}", "Nome da pessoa", "Nome de cada pessoa da família."),
            new DefinicaoDoDado(TipoDoDado.Texto, QuantidadeDeValores.ValorUnico, null, FormatoTexto.Livre, "INSCRICAO", EscopoDado.MembroGrupo,
                ClassificacaoDeProtecao.Pessoal, "Composição familiar", HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;
        TipoDocumento tipo = TipoDocumento.Criar(new DeclaracaoDoTipoDocumento(
            $"COMPROVANTE_{sufixo}", "Comprovante fictício", null, "OUTROS", ["PDF"], 10 * 1024 * 1024,
            ClassificacaoDeProtecao.Pessoal, "Comprovação documental do candidato.", HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        banco.AddRange(dado, tipo);
        await banco.SaveChangesAsync();
        await banco.AprovarCatalogoAsync();
        return ($"NOME_DA_PESSOA_{sufixo}", $"COMPROVANTE_{sufixo}");
    }
}
