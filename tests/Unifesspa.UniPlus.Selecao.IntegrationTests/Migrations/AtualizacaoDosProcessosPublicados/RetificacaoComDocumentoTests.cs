namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using Xunit.Abstractions;

[Collection("Atualizacao dos processos publicados")]
public sealed class RetificacaoComDocumentoTests(ITestOutputHelper saida)
{
    [RetificacaoComDocumentoTheory]
    [InlineData("psr-2027.configuracao.json", "psr-2027-edital-50")]
    [InlineData("medicina-2027.configuracao.json", "medicina-2027-edital-51")]
    public async Task Retificar_ComDocumentoIntegral_AnalisaSemGravarEPublicaNovaVersao(string nome, string identificador)
    {
        DocumentosDaRetificacao documentos = DocumentosDaRetificacao.Ler();
        documentos.Obter(nome).Should().NotBeEmpty();
        using ApoioDaAtualizacaoDosProcessos apoio = new();
        try
        {
            await apoio.InitializeAsync();
            await RetratoRestaurado.RestaurarAsync(apoio.Banco, await RetratoRestaurado.LerAsync());
            await PrepararEConferirAsync(apoio, documentos, nome, identificador);
        }
        finally { await apoio.DisposeAsync(); }
    }

    private async Task PrepararEConferirAsync(ApoioDaAtualizacaoDosProcessos apoio, DocumentosDaRetificacao documentos, string nome, string identificador)
    {
        await using HostDaAtualizacao host = new();
        await host.IniciarAsync(apoio.Banco.ConnectionString);
        await CalendarioDaAtualizacao.CadastrarComCoberturaAsync(host.Servicos);
        await CadastrarDadosAsync(host.Servicos, documentos, nome);
        await CadastrarTiposDeAtoAsync(host.Servicos, documentos, nome);
        await CadastrarTiposAsync(host.Servicos, documentos, nome);
        await CadastrarMotivosAsync(host.Servicos, documentos, nome);
        Guid processo = await EncontrarProcessoAsync(apoio, identificador);
        using HttpClient cliente = host.CriarCliente();
        JsonObject configuracao = JsonNode.Parse(documentos.Obter(nome))!.AsObject();
        await ConferenciaDaAnaliseDaRetificacao.AnalisarEEnviarAsync(apoio, host.Servicos, cliente, processo, configuracao);
    }

    private async Task CadastrarDadosAsync(IServiceProvider servicos, DocumentosDaRetificacao documentos, string nome)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        using JsonDocument documento = JsonDocument.Parse(documentos.Obter(nome));
        using JsonDocument fonte = JsonDocument.Parse(documentos.Obter("dados.json"));
        IReadOnlyList<string> cadastrados = await DadosDoCandidatoDaRetificacao.CadastrarAsync(banco, documento.RootElement, fonte.RootElement);
        foreach (string codigo in cadastrados)
            saida.WriteLine($"Dado do candidato: {codigo}");
    }

    private async Task CadastrarTiposDeAtoAsync(IServiceProvider servicos, DocumentosDaRetificacao documentos, string nome)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        using JsonDocument documento = JsonDocument.Parse(documentos.Obter(nome));
        using JsonDocument fonte = JsonDocument.Parse(documentos.Obter("tipos-ato.json"));
        IReadOnlyList<string> cadastrados = await TiposDeAtoDaRetificacao.CadastrarAsync(banco, documento.RootElement, fonte.RootElement);
        foreach (string codigo in cadastrados)
            saida.WriteLine($"Tipo de ato: {codigo}");
    }

    private async Task CadastrarTiposAsync(IServiceProvider servicos, DocumentosDaRetificacao documentos, string nome)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        using JsonDocument documento = JsonDocument.Parse(documentos.Obter(nome));
        IReadOnlyList<string> cadastrados = await TiposDaRetificacao.CadastrarAsync(banco, documento.RootElement, documentos);
        foreach (string cadastro in cadastrados)
            saida.WriteLine(cadastro);
    }

    private async Task CadastrarMotivosAsync(IServiceProvider servicos, DocumentosDaRetificacao documentos, string nome)
    {
        await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        using JsonDocument documento = JsonDocument.Parse(documentos.Obter(nome));
        IReadOnlyList<string> cadastrados = await MotivosDaRetificacao.CadastrarAsync(banco, documento.RootElement, nome);
        await banco.SaveChangesAsync();
        foreach (string codigo in cadastrados)
            saida.WriteLine($"Motivo de decisão: {codigo}");
    }

    private static async Task<Guid> EncontrarProcessoAsync(ApoioDaAtualizacaoDosProcessos apoio, string identificador)
    {
        string[] processos = await apoio.Banco.LerStringsAsync(
            $"SELECT v.processo_seletivo_id::text FROM selecao.versoes_configuracao v JOIN publicacoes.atos_normativos a ON a.id = v.ato_criador_id JOIN selecao.processos_seletivos p ON p.id = v.processo_seletivo_id WHERE v.numero_versao = 1 AND a.tipo_codigo = 'EDITAL_ABERTURA' AND p.identificador_legivel = '{identificador}'");
        processos.Should().ContainSingle();
        Guid processo = Guid.Parse(processos[0]);
        processo.Should().NotBeEmpty();
        return processo;
    }
}
