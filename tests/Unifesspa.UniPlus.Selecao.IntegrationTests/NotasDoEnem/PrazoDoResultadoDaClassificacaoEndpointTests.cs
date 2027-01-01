namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaCorrecaoNoCalculo;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PrazoDoResultadoDaClassificacaoEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string CodigoDaFase = "CLASSIFICACAO_ESPECIAL";
    private const string Justificativa = "JUSTIFICATIVA_RECURSO_CLASSIFICACAO";
    private const string Texto = "Peço a revisão da minha classificação.";
    private const string OutroTexto = "Peço a revisão da nota de redação usada no cálculo.";

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task PreliminarDaClassificacao_AbreEMostraPrazoNaFaseDeclarada()
    {
        await PrepararCalendarioAsync();
        ApoioDaImportacaoDeNotasDeTeste.Cenario cenario = await new ApoioDoCalculoPelaRota(fixture).PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true, ajustar: ComRecurso);
        Guid ato = await PublicarPreliminarAsync(fixture, host, cenario);
        PrazoGravado prazo = (await PrazosDeRecursoNoBanco.DoProcessoAsync(host.Services, cenario.Processo.ProcessoId)).Should().ContainSingle().Subject;
        prazo.AtoId.Should().Be(ato);
        await ConferirConsultaAsync(host, cenario.Processo.ProcessoId, prazo);
    }

    [Fact(DisplayName = "A pessoa consulta o prazo aberto pela publicação, apresenta, altera e tira o comprovante do recurso")]
    public async Task PreliminarPublicado_PelaRota_PessoaConsultaApresentaAlteraETiraOComprovante()
    {
        await PrepararCalendarioAsync();
        Cenario cenario = await new ApoioDoCalculoPelaRota(fixture).PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true, comRecurso: true, ajustar: ComJustificativaNoRecurso);
        await PublicarPreliminarAsync(fixture, host, cenario);
        using HttpClient cliente = host.CreateClient();
        string recursos = $"/api/selecao/processos-seletivos/{cenario.Processo.ProcessoId}/inscricao/recursos";
        await PercorrerORecursoAsync(cliente, cenario, recursos);
    }

    private async Task PrepararCalendarioAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await ProcessoSeletivoPublicavelSeeder.GarantirCalendarioVigenteDoRecursoAsync(banco, new() { Nome = "Processo de teste", ComCicloDeRecurso = true });
    }

    private static ConfiguracaoPublicada ComRecurso(ConfiguracaoPublicada configuracao)
    {
        RegraRecursoFase recurso = HomologacaoDasInscricoesDeTeste.RegraDeRecurso(FaseDoResultadoDeTeste.Resultado.Id);
        FaseCronograma fase = FaseDoResultadoDeTeste.ComRecurso(FaseDoResultadoDeTeste.Fase, "classificacao_especial", CodigoDaFase, recurso);
        CronogramaDeclarado anterior = configuracao.Cronograma;
        ReferenciaRegra contagem = ReferenciaRegra.De(ConvencaoDeContagemDoPrazo.ExcluiDiaInicial.Codigo(), "v1", new string('a', 64));
        CronogramaDeclarado cronograma = new(anterior.Localidade, contagem, [.. anterior.CronogramaFases.Where(f => f.Id != fase.Id), fase], anterior.ConferenciasDasBancas);
        return new(cronograma, configuracao.Avaliacao, configuracao.Vagas, configuracao.Exigencias, configuracao.Coleta,
            configuracao.DivulgacaoETaxa, configuracao.IdentificadorLegivel)
        {
            DatasDeReferenciaDosDados = configuracao.DatasDeReferenciaDosDados,
            Nome = configuracao.Nome,
        };
    }

    private static async Task ConferirConsultaAsync(WebApplicationFactory<HostAssemblyMarker> host, Guid processoId, PrazoGravado gravado)
    {
        using HttpClient cliente = host.CreateClient();
        JsonElement fases = (await PublicarProdutoDoEditalEndpointTests.ConsultarItensAsync(cliente, processoId)).GetProperty("fases");
        JsonElement fase = fases.EnumerateArray().Single(f => f.GetProperty("codigo").GetString() == CodigoDaFase);
        JsonElement produto = fase.GetProperty("produtos").EnumerateArray().Single(p => p.GetProperty("id").GetGuid() == FaseDoResultadoDeTeste.Resultado.Id);
        JsonElement prazo = produto.GetProperty("prazoDeRecurso");
        prazo.GetProperty("inicioDaAdmissao").GetDateTimeOffset().Should().Be(gravado.InicioDaAdmissao);
        prazo.GetProperty("inicioDaContagem").GetDateTimeOffset().Should().Be(gravado.InicioDaContagem);
        prazo.GetProperty("encerraEm").GetDateTimeOffset().Should().Be(gravado.FimExclusivo);
    }

    private static async Task PercorrerORecursoAsync(HttpClient cliente, Cenario cenario, string recursos)
    {
        JsonElement prazo = (await PedirRecursoAsync(cliente, cenario, HttpMethod.Get, recursos, "recursos-da-inscricao")).EnumerateArray().Should().ContainSingle().Subject;
        prazo.GetProperty("podeApresentar").GetBoolean().Should().BeTrue();
        Guid prazoId = prazo.GetProperty("prazoDeRecursoId").GetGuid();
        string rota = $"{recursos}/{prazoId}";
        JsonElement recibo = await PedirRecursoAsync(cliente, cenario, HttpMethod.Post, rota, "recibo-do-recurso", PedidoDaPessoa(prazo, Texto));
        JsonElement alterado = await PedirRecursoAsync(cliente, cenario, HttpMethod.Put, rota, "recibo-do-recurso", PedidoDaPessoa(prazo, OutroTexto), "\"1\"");
        (recibo.GetProperty("versao").GetInt32(), alterado.GetProperty("versao").GetInt32()).Should().Be((1, 2));
        await ConferirComprovantesAsync(cliente, cenario, rota, recibo, alterado);
    }

    private static async Task ConferirComprovantesAsync(HttpClient cliente, Cenario cenario, string rota, JsonElement recibo, JsonElement alterado)
    {
        foreach ((int versao, bool vale, string texto, JsonElement envio) in new[] { (1, false, Texto, recibo), (2, true, OutroTexto, alterado) })
        {
            JsonElement comprovante = await PedirRecursoAsync(cliente, cenario, HttpMethod.Get, $"{rota}/versoes/{versao}", "comprovante-do-recurso");
            comprovante.GetProperty("vale").GetBoolean().Should().Be(vale);
            comprovante.GetProperty("codigoDeVerificacao").GetString().Should().Be(envio.GetProperty("codigoDeVerificacao").GetString());
            comprovante.GetProperty("secoes").EnumerateArray().SelectMany(static secao => secao.GetProperty("itens").EnumerateArray())
                .Should().Contain(item => item.GetProperty("valor").GetString() == texto);
        }
    }

    private static RecursoRequest PedidoDaPessoa(JsonElement prazo, string texto) => new(
        [JsonSerializer.Deserialize<DecisaoContestadaDto>(prazo.GetProperty("decisoesContestaveis")[0].GetProperty("decisao").GetRawText(), JsonSerializerOptions.Web)!],
        new Dictionary<string, JsonElement> { [Justificativa] = JsonSerializer.SerializeToElement(texto) }, null, []);

    private static async Task<JsonElement> PedirRecursoAsync(HttpClient cliente, Cenario cenario, HttpMethod metodo, string rota, string recurso,
        RecursoRequest? corpo = null, string? ifMatch = null) =>
        await CorpoAsync(await cliente.SendAsync(RequisicaoDaPessoa(cenario, metodo, rota, recurso, corpo, ifMatch)),
            metodo.Method == "POST" ? HttpStatusCode.Created : HttpStatusCode.OK);

    private static HttpRequestMessage RequisicaoDaPessoa(Cenario cenario, HttpMethod metodo, string rota, string recurso, RecursoRequest? corpo, string? ifMatch)
    {
        HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        InscricaoPelaBordaDeTeste.PrepararRequest(pedido, recurso);
        InscricaoPelaBordaDeTeste.AdicionarCorpoEPrecondicoes(pedido, corpo, ifMatch, metodo, chave: null);
        pedido.Headers.Remove(TestAuthHandler.CpfHeader);
        pedido.Headers.Remove(TestAuthHandler.UserIdHeader);
        pedido.Headers.Add(TestAuthHandler.CpfHeader, Pessoas[1].Cpf);
        pedido.Headers.Add(TestAuthHandler.UserIdHeader, $"conta-{cenario.Inscricoes[1]:N}");
        pedido.Headers.Add(TestAuthHandler.IssuerHeader, "https://issuer");
        return pedido;
    }

    private static ConfiguracaoPublicada ComJustificativaNoRecurso(ConfiguracaoPublicada publicada)
    {
        ColetaDeclarada coleta = publicada.Coleta;
        FormularioProcesso formulario = coleta.Formularios.Single(static item => item.Codigo.Valor == "RECURSO_CLASSIFICACAO");
        DadoColetado justificativa = DadoColetadoDeTeste.Coletando(Justificativa, 0).NaSecao(FormularioDeTeste.Secao).DeTexto("LIVRE").NoFormulario(formulario).Construir();
        return new(publicada.Cronograma, publicada.Avaliacao, publicada.Vagas, publicada.Exigencias,
            new([.. coleta.Campos, justificativa], coleta.GruposColetados, coleta.Formularios, coleta.TermosExigidos, coleta.OpcoesDeclaradas,
                coleta.RegrasDerivacao, coleta.ReferenciaTemporalDados), publicada.DivulgacaoETaxa, publicada.IdentificadorLegivel)
        {
            DatasDeReferenciaDosDados = publicada.DatasDeReferenciaDosDados,
            Nome = publicada.Nome,
        };
    }
}
