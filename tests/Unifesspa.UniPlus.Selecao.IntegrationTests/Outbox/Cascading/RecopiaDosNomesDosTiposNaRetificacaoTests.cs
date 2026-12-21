namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class RecopiaDosNomesDosTiposNaRetificacaoTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string NomeNovoDaFase = "Resultado final com nome atualizado";
    private const string NomeNovoDaBanca = "Banca de recursos com nome atualizado";
    private const string CodigoDaBanca = "BANCA_ANALISE_RECURSOS";
    private static readonly Guid IdDaBanca = new("019fee20-7000-7000-8000-000000000004");
    private string? _nomeOriginal;
    private string? _nomeOriginalDaBanca;

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        try
        {
            if (_nomeOriginal is not null)
            {
                await AlterarNomeAsync(_nomeOriginal);
            }
        }
        finally
        {
            if (_nomeOriginalDaBanca is not null)
            {
                await AlterarNomeDaBancaAsync(_nomeOriginalDaBanca);
            }
        }
    }

    [Fact]
    public async Task Retificacao_ComNomeDaFaseAtualizado_CopiaONomeParaANovaVersao()
    {
        (_, JsonObject atual, _) = await RetificarComNomeAtualizadoAsync(AlterarNomeAsync, NomeNovoDaFase);
        NomeDaFase(atual).Should().Be(NomeNovoDaFase);
    }

    [Fact]
    public async Task Retificacao_ComNomeDaFaseAtualizado_PreservaONomeNaVersaoAnterior()
    {
        (JsonObject anterior, _, JsonObject versaoUm) = await RetificarComNomeAtualizadoAsync(AlterarNomeAsync, NomeNovoDaFase);
        NomeDaFase(versaoUm).Should().Be(NomeDaFase(anterior)).And.NotBe(NomeNovoDaFase);
    }

    [Fact]
    public async Task Retificacao_ComNomeDaBancaAtualizado_CopiaONomeParaANovaVersao()
    {
        (_, JsonObject atual, _) = await RetificarComNomeAtualizadoAsync(AlterarNomeDaBancaAsync, NomeNovoDaBanca);
        NomeDaBanca(atual).Should().Be(NomeNovoDaBanca);
    }

    [Fact]
    public async Task Retificacao_ComNomeDaBancaAtualizado_PreservaOPapelEOsTiposDeDecisao()
    {
        (HttpClient cliente, Guid processo, Guid documento) = await PublicarAsync();
        using (cliente)
        {
            await RetificarAsync(cliente, processo, documento, AlterarNomeDaBancaAsync, NomeNovoDaBanca);
            await ConferirAtuacaoAsync(processo);
        }
    }

    [Fact]
    public async Task Analise_ComNomeDaFaseAtualizado_NaoRecusaARecopia()
    {
        string corpo = await AnalisarComNomeAtualizadoAsync(AlterarNomeAsync, NomeNovoDaFase);
        corpo.Should().NotContain("uniplus.selecao.retificacao.alteracao_ainda_nao_aceita");
    }

    [Fact]
    public async Task Analise_ComNomeDaBancaAtualizado_NaoRecusaARecopia()
    {
        string corpo = await AnalisarComNomeAtualizadoAsync(AlterarNomeDaBancaAsync, NomeNovoDaBanca);
        corpo.Should().NotContain("uniplus.selecao.retificacao.alteracao_ainda_nao_aceita");
    }

    private async Task<(JsonObject Anterior, JsonObject Atual, JsonObject VersaoUm)> RetificarComNomeAtualizadoAsync(
        Func<string, Task> alterarNome, string nome)
    {
        (HttpClient cliente, Guid processo, Guid documento) = await PublicarAsync();
        using (cliente)
        {
            (JsonObject anterior, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
            await RetificarAsync(cliente, processo, documento, alterarNome, nome);
            (JsonObject atual, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
            using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.ExportarAsync(cliente, processo, 1);
            resposta.StatusCode.Should().Be(HttpStatusCode.OK);
            return (anterior, atual, JsonNode.Parse(await resposta.Content.ReadAsStringAsync())!.AsObject());
        }
    }

    private static async Task RetificarAsync(HttpClient cliente, Guid processo, Guid documento, Func<string, Task> alterarNome, string nome)
    {
        await alterarNome(nome);
        using HttpResponseMessage resposta = await PublicacaoPeloEndpointDeTeste.RetificarAsync(cliente, processo, documento);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private async Task<string> AnalisarComNomeAtualizadoAsync(Func<string, Task> alterarNome, string nome)
    {
        (HttpClient cliente, Guid processo, _) = await PublicarAsync();
        using (cliente)
        {
            (JsonObject anterior, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
            await alterarNome(nome);
            using HttpRequestMessage pedido = PedidoDeAnaliseDeTeste.Pedido(processo, anterior, etag);
            using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
            string corpo = await resposta.Content.ReadAsStringAsync();
            resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
            return corpo;
        }
    }

    private Task AlterarNomeDaBancaAsync(string nome) => EstadoDaRetificacaoNoBanco.ConsultarAsync(fixture.Factory.Services, async db =>
    {
        TipoBanca banca = await db.Set<TipoBanca>().SingleAsync(b => b.Id == IdDaBanca);
        AtuacaoDoTipoDeBanca atuacao = banca.Atuacao;
        banca.Atualizar(new DeclaracaoDoTipoDeBanca(nome, banca.FaseTipica, banca.Descricao, atuacao.Papel.Codigo(),
            atuacao.ExigeDuasOuMaisBancas, atuacao.EncerraRecursoNaPrimeiraInstancia,
            [.. atuacao.TiposDeDecisaoJulgados.Select(t => t.Codigo())])).IsSuccess.Should().BeTrue();
        await db.SaveChangesAsync();
    });

    private static string NomeDaBanca(JsonObject documento) => documento["cronograma"]!["fases"]!.AsArray()
        .SelectMany(f => f!["bancasRequeridas"]!.AsArray())
        .Single(b => b!["tipoBancaCodigo"]!.GetValue<string>() == CodigoDaBanca)!["tipoBancaNome"]!.GetValue<string>();

    private async Task ConferirAtuacaoAsync(Guid processo)
    {
        List<VersaoConfiguracao> versoes = await RetificacaoDeProcessoPublicadoDeTeste.VersoesEmOrdemAsync(fixture, processo);
        versoes.Should().HaveCount(2);
        JsonNode anterior = BancaCongelada(versoes[0].ConfiguracaoCongeladaCanonica);
        JsonNode atual = BancaCongelada(versoes[1].ConfiguracaoCongeladaCanonica);
        JsonNode.DeepEquals(anterior["papel"], atual["papel"]).Should().BeTrue();
        JsonNode.DeepEquals(anterior["tiposDeDecisaoJulgados"], atual["tiposDeDecisaoJulgados"]).Should().BeTrue();
    }

    private static JsonNode BancaCongelada(byte[] json) => JsonNode.Parse(Encoding.UTF8.GetString(json))!["cronogramaFases"]!["fases"]!.AsArray()
        .SelectMany(f => f!["bancasRequeridas"]!.AsArray())
        .Single(b => b!["codigo"]!.GetValue<string>() == CodigoDaBanca)!;

    private async Task<(HttpClient Cliente, Guid Processo, Guid Documento)> PublicarAsync()
    {
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        (Guid processo, Guid abertura) = await SemearAsync();
        HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await PublicacaoPeloEndpointDeTeste.PublicarAsync(cliente, processo, abertura);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        return (cliente, processo, await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo));
    }

    private Task<(Guid, Guid)> SemearAsync() => EstadoDaRetificacaoNoBanco.ConsultarAsync(fixture.Factory.Services, async db =>
    {
        TipoFase fase = (await db.Set<TipoFase>().ToListAsync()).Single(f => f.Codigo.Valor == "RESULTADO_FINAL");
        _nomeOriginal = fase.Nome;
        TipoBanca banca = await db.Set<TipoBanca>().SingleAsync(b => b.Id == IdDaBanca);
        _nomeOriginalDaBanca = banca.Nome;
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(db, new OpcoesDoProcessoSeletivoPublicavel
        {
            Nome = $"Recópia do nome {Guid.CreateVersion7()}",
            OrigemDaFaseDeResultado = fase.Id,
            OrigemDaBancaDeRecursos = banca.Id,
        });
        return (processo.Id, documento.Id);
    });

    private Task AlterarNomeAsync(string nome) => EstadoDaRetificacaoNoBanco.ConsultarAsync(fixture.Factory.Services, async db =>
    {
        TipoFase fase = (await db.Set<TipoFase>().ToListAsync()).Single(f => f.Codigo.Valor == "RESULTADO_FINAL");
        SinalizadoresDaFase marcas = fase.Sinalizadores;
        fase.Atualizar(nome, fase.Descricao, fase.BaseLegal, fase.OrigemData.Codigo(),
            new SinalizadoresInformados(marcas.AgrupaEtapas, marcas.PermitePedidoDeReenvio, marcas.ColetaInscricao,
                marcas.ColetaSolicitacaoIsencao, marcas.OrganizadaEmChamadas)).IsSuccess.Should().BeTrue();
        await db.SaveChangesAsync();
    });

    private static string NomeDaFase(JsonObject documento) => documento["cronograma"]!["fases"]!.AsArray()
        .Single(f => f!["chave"]!.GetValue<string>() == "fase_resultado_final")!["tipoFaseNome"]!.GetValue<string>();

}
