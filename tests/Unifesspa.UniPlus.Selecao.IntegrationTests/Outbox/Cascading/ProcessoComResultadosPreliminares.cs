namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Cenarios;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Os identificadores dos itens que o edital declara publicar na fase e na etapa do processo de teste.</summary>
internal sealed record ItensDoProcesso(Guid PreliminarDaFase, Guid DefinitivoDaFase, Guid PreliminarDaEtapa, Guid DefinitivoDaEtapa);

/// <summary>
/// Um processo publicado pelo endpoint cujo cronograma declara o resultado preliminar e o definitivo da fase de resultado e os da
/// etapa de classificação final. É o cenário em que a retificação que prorroga o fim da fase atinge o que entra no resultado
/// preliminar, e em que cada item pode ou não já ter sido publicado.
/// </summary>
internal sealed class ProcessoComResultadosPreliminares
{
    internal const string ChaveDaFase = "fase_resultado_final";
    internal const string ChaveDaEtapa = "etapa_classificacao_final";
    internal const string TipoDaFase = DadosDoAtoDeTeste.TipoResultado;
    internal const string NomeDoTipoDaFase = "Resultado da homologação";
    internal const string TipoDaEtapa = DadosDoAtoDeTeste.TipoResultadoDaClassificacao;
    internal const string NomeDoTipoDaEtapa = DadosDoAtoDeTeste.NomeDoResultadoDaClassificacao;

    private const string CodigoDaFase = "RESULTADO_FINAL";
    private const string NomeDaEtapa = "Classificação final";

    private ProcessoComResultadosPreliminares(CascadingFixture fixture, HttpClient client, Guid processoId, ItensDoProcesso itens)
    {
        Fixture = fixture;
        Client = client;
        ProcessoId = processoId;
        Itens = itens;
    }

    internal CascadingFixture Fixture { get; }

    internal HttpClient Client { get; }

    internal Guid ProcessoId { get; }

    internal ItensDoProcesso Itens { get; }

    internal CascadingApiFactory Api => Fixture.Factory;

    /// <summary>
    /// Semeia o processo, publica a versão 1 pelo endpoint e espera o registro e a divulgação da abertura; <paramref name="ajustar"/>
    /// muda as opções do semeador, para o teste que precisa de outra unidade na fase ou de outra fase.
    /// </summary>
    internal static async Task<ProcessoComResultadosPreliminares> PublicadoAsync(
        CascadingFixture fixture, string nome, bool comPreenchimentoAlteravel = false,
        Func<OpcoesDoProcessoSeletivoPublicavel, OpcoesDoProcessoSeletivoPublicavel>? ajustar = null)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        CascadingApiFactory api = fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        HttpClient client = api.CreateClient();
        (Guid processoId, Guid documentoDaAbertura) = await SemearAsync(api, nome, comPreenchimentoAlteravel, ajustar);
        await PublicarAAberturaAsync(api, client, processoId, documentoDaAbertura);

        return new(fixture, client, processoId, await ItensAsync(client, processoId));
    }

    /// <summary>Um documento do edital confirmado, para a retificação que o cita.</summary>
    internal Task<Guid> NovoDocumentoAsync() => PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(Api, ProcessoId);

    /// <summary>Um documento confirmado para o ato de um item do edital.</summary>
    internal Task<Guid> DocumentoDoItemAsync() =>
        PublicarAtoAvulsoEndpointTests.SemearDocumentoAsync(Api, ProcessoId, TiposDeMidiaDeArquivo.Pdf, "lista.pdf");

    /// <summary>Publica o item pelo endpoint e espera o registro do ato e a cópia dos documentos na página pública.</summary>
    internal async Task<Guid> PublicarOItemAsync(Guid itemId)
    {
        Guid documento = await DocumentoDoItemAsync();
        using HttpResponseMessage resposta = await PublicarProdutoDoEditalEndpointTests.PublicarAsync(Client, ProcessoId, itemId, documento);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        Guid atoId = (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("atoId").GetGuid();
        await AtoNoRegistroCentral.LerAsync(Api, atoId);
        await PublicarAtoAvulsoEndpointTests.AguardarNaPaginaPublicaAsync(Client, ProcessoId, atoId);

        return atoId;
    }

    /// <summary>O mesmo processo, operado pelo cliente de outro host.</summary>
    internal ProcessoComResultadosPreliminares Por(HttpClient client) => new(Fixture, client, ProcessoId, Itens);

    /// <summary>Publica o item por um host cujo relógio já está no fim dos prazos de recurso: o definitivo espera esse fim.</summary>
    internal async Task<Guid> PublicarDepoisDosPrazosDeRecursoAsync(Guid itemId)
    {
        await using HostComRelogioAdiantavel host = new(Api);
        await host.AvancarAteOFimDosPrazosAsync(ProcessoId);

        return await Por(host.Client).PublicarOItemAsync(itemId);
    }

    /// <summary>A identidade que o ato publicado do item grava, lida do cronograma do processo.</summary>
    internal Task<IdentidadeDoItemDoEdital> IdentidadeAsync(Guid itemId) =>
        IdentidadeDoItemNoBanco.DoItemAsync(Api.Services, ProcessoId, itemId);

    private static async Task PublicarAAberturaAsync(CascadingApiFactory api, HttpClient client, Guid processoId, Guid documento)
    {
        using HttpResponseMessage publicacao = await PublicacaoPeloEndpointDeTeste.PublicarAsync(client, processoId, documento);
        publicacao.StatusCode.Should().Be(HttpStatusCode.NoContent, await publicacao.Content.ReadAsStringAsync());
        await AtoNoRegistroCentral.LerAsync(api, await PublicacaoPeloEndpointDeTeste.ObterAtoIdAsync(api, processoId));
        await PublicarAtoAvulsoEndpointTests.ExigirDivulgacaoAsync(api, processoId);
    }

    private static async Task<(Guid ProcessoId, Guid DocumentoId)> SemearAsync(
        CascadingApiFactory api, string nome, bool comPreenchimentoAlteravel,
        Func<OpcoesDoProcessoSeletivoPublicavel, OpcoesDoProcessoSeletivoPublicavel>? ajustar)
    {
        await using AsyncServiceScope escopo = api.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        OpcoesDoProcessoSeletivoPublicavel opcoes = new()
        {
            Nome = $"{nome} {Guid.CreateVersion7()}",
            ProdutosDaFase = PublicarProdutoDoEditalEndpointTests.ProdutosDaHomologacao(),
            EtapasAdicionais = [EtapaDeClassificacao(comPreenchimentoAlteravel)],
            Complementar = comPreenchimentoAlteravel ? agregado => DefinirPreenchimentoAlteravel(agregado, banco) : null,
        };
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(banco, ajustar?.Invoke(opcoes) ?? opcoes);

        return (processo.Id, documento.Id);
    }

    private static void DefinirPreenchimentoAlteravel(ProcessoSeletivo processo, UniPlusDbContext banco)
    {
        processo.DefinirDistribuicaoVagas([ProcessoSeletivoPendenciasSeeder.DistribuicaoAdicional(banco)], DadosDeModalidadeDeTeste.DoCatalogo)
            .IsSuccess.Should().BeTrue();
        foreach (EtapaProcesso etapa in processo.Etapas)
            PublicoDasEtapasDeTeste.Declarar(processo, etapa);
        PublicoDasEtapasDeTeste.DeclararBancas(processo, substituir: true);
        PreenchimentoFederalDeTeste.DeclararParaOfertasInstitucionais(processo);
        DeclararDadosDaReserva(processo);
    }

    private static void DeclararDadosDaReserva(ProcessoSeletivo processo) =>
        processo.DefinirItens([
            DadoColetadoDeTeste.Coletando("PCD", 0).ComRotulo("Pessoa com deficiência").ComObrigatoriedade(Obrigatoriedade.Sempre).Construir(),
            DadoColetadoDeTeste.Coletando("CONCORRER_PCD", 1).ComRotulo("Concorrer às vagas para pessoa com deficiência").ComObrigatoriedade(Obrigatoriedade.Sempre).Construir(),
        ]).IsSuccess.Should().BeTrue();

    private static EtapaProcesso EtapaDeClassificacao(bool declaraClassificacao)
    {
        EtapaProcesso etapa = EtapaProcesso.Criar(
            Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar(ChaveDaEtapa).Value!,
            new IdentificacaoDaEtapa(NomeDaEtapa, CaraterEtapa.Classificatoria, TipoDaEtapaDeTeste(), Ordem: 2, CodigoDaFase),
            new DeclaracaoDaAvaliacaoDaEtapa(
                Peso: 1m, NotaMinima: null, NotaMaxima: 10m, PassoDoLancamento: null,
                FormaDeAvaliacao: FormaDeAvaliacao.Objetiva, RegraConsolidacao: null, EscalaDeAtendimento: null)).Value!;
        DeclararProdutos(etapa);
        if (declaraClassificacao)
            etapa.DefinirTiposDeDecisao(["CLASSIFICACAO"]).IsSuccess.Should().BeTrue();

        return etapa;
    }

    private static void DeclararProdutos(EtapaProcesso etapa) =>
        etapa.DefinirProdutos(
        [
            ProdutoDaEtapa.Criar(TipoDaEtapa, PapelDaPublicacaoPrevista.Preliminar),
            ProdutoDaEtapa.Criar(TipoDaEtapa, PapelDaPublicacaoPrevista.Definitivo),
        ]).IsSuccess.Should().BeTrue();

    private static TipoEtapaSnapshot TipoDaEtapaDeTeste() =>
        TipoEtapaSnapshot.Criar(
            Guid.CreateVersion7(), "PROVA_DISCURSIVA", "Prova Discursiva", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: false, exigeCorrecaoIndependente: false).Value!;

    private static async Task<ItensDoProcesso> ItensAsync(HttpClient client, Guid processoId)
    {
        JsonElement fases = (await PublicarProdutoDoEditalEndpointTests.ConsultarItensAsync(client, processoId)).GetProperty("fases");
        JsonElement[] daFase = [.. fases.EnumerateArray().SelectMany(static fase => fase.GetProperty("produtos").EnumerateArray())];
        JsonElement[] daEtapa =
        [
            .. fases.EnumerateArray().SelectMany(static fase => fase.GetProperty("etapas").EnumerateArray())
                .SelectMany(static etapa => etapa.GetProperty("produtos").EnumerateArray()),
        ];

        return new(
            IdDo(daFase, TipoDaFase, "PRELIMINAR"), IdDo(daFase, TipoDaFase, "DEFINITIVO"),
            IdDo(daEtapa, TipoDaEtapa, "PRELIMINAR"), IdDo(daEtapa, TipoDaEtapa, "DEFINITIVO"));
    }

    private static Guid IdDo(JsonElement[] produtos, string tipo, string papel) =>
        produtos.Single(produto => produto.GetProperty("tipoCodigo").GetString() == tipo
            && produto.GetProperty("papel").GetProperty("codigo").GetString() == papel).GetProperty("id").GetGuid();
}
