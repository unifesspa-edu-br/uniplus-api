namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ResultadoDaHabilitacaoDaInscricaoEndpointTests(CascadingFixture fixture, ApiNoInstanteDaPublicacao api)
    : IClassFixture<ApiNoInstanteDaPublicacao>, IAsyncLifetime
{
    private const string NomeDaAvaliadora = "Avaliadora de teste";
    private const string ItemDoEdital = "9.1";
    private const string DescricaoDaFalta = "A pessoa não compareceu à sessão.";
    private ResultadoDaChamadaNoHostDeTeste _host = null!;
    private PublicacaoDoResultadoNoHostDeTeste _publicacao = null!;

    public async Task InitializeAsync()
    {
        _host = await ResultadoDaChamadaNoHostDeTeste.CriarAsync(fixture);
        _publicacao = new(fixture, _host, api.Sobre(fixture));
        await TiposDeAtoSeeder.SemearTiposAsync(
            fixture.Factory.Services, [(ProcessoComResultadoConsolidadoDeTeste.Ato, "Resultado da habilitação", true)]);
    }

    public Task DisposeAsync() => _host.RemoverConcessoesAsync();

    [Theory(DisplayName = "A habilitação ainda não publicada não aparece")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Listar_AntesDaPublicacao_NaoMostraHabilitacao(bool comParecer)
    {
        await PrepararConvocacaoAsync(comParecer);
        using HttpResponseMessage resposta = await ListarAsync();
        string texto = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, texto);
        JsonElement.Parse(texto).EnumerateArray().Should().NotContain(item =>
            item.GetProperty("habilitacao").ValueKind != JsonValueKind.Null);
    }

    [Fact(DisplayName = "A dona vê o documento recusado sem a autoria do parecer")]
    public async Task Listar_DocumentoRecusado_MostraMotivoSemAutoria()
    {
        (Guid ChamadaId, string CodigoDoMotivo, string NomeDoDocumento) cenario = await PrepararConvocacaoAsync(comParecer: true);
        Result<AtoPublicadoDto> publicacao = await _publicacao.PublicarAsync(cenario.ChamadaId);
        publicacao.IsSuccess.Should().BeTrue(publicacao.Error?.Message);
        using HttpResponseMessage resposta = await ListarAsync();
        string texto = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, texto);
        ConferirAnalise(texto, cenario.CodigoDoMotivo, cenario.NomeDoDocumento);
        texto.Should().NotContainAny(PareceresDaChamadaDeTeste.ContaDaAvaliadora, NomeDaAvaliadora, "voto", "numeroDoParecer");
    }

    [Fact]
    public async Task Listar_FaltaPublicada_MostraMotivoSomenteDepoisDaPublicacao()
    {
        (Guid chamada, string codigo) = await PrepararFaltaAsync();
        using HttpResponseMessage antes = await ListarAsync();
        string textoAntes = await antes.Content.ReadAsStringAsync();
        antes.StatusCode.Should().Be(HttpStatusCode.OK, textoAntes);
        JsonElement.Parse(textoAntes).EnumerateArray().Should().NotContain(item => item.GetProperty("habilitacao").ValueKind != JsonValueKind.Null);
        Result<AtoPublicadoDto> publicacao = await _publicacao.PublicarAsync(chamada);
        publicacao.IsSuccess.Should().BeTrue(publicacao.Error?.Message);
        using HttpResponseMessage depois = await ListarAsync();
        string texto = await depois.Content.ReadAsStringAsync();
        depois.StatusCode.Should().Be(HttpStatusCode.OK, texto);
        ConferirFalta(texto, codigo);
    }

    private async Task<(Guid Chamada, string Codigo)> PrepararFaltaAsync()
    {
        Guid inscricao = await _host.InscreverAsync(InscricaoPelaBordaDeTeste.Dono, PersonasDeTeste.FernandaDrumond);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        BancaRequerida banca = _host.Fase.BancasRequeridas.Single(b => b.Tipo.Codigo == TipoDeBanca.AnaliseDocumental);
        ConvocadosDaChamadaDeTeste convocados = await ConvocadosDaChamadaDeTeste.ConvocarAsync(db, _host.Processo, 1, 0, jaInscrita: inscricao);
        string codigo = await EncaminharERegistrarFaltaAsync(escopo.ServiceProvider, db, convocados, banca);
        return (convocados.Chamada.Id, codigo);
    }

    private async Task<string> EncaminharERegistrarFaltaAsync(IServiceProvider servicos, UniPlusDbContext db,
        ConvocadosDaChamadaDeTeste convocados, BancaRequerida banca)
    {
        PareceresDaChamadaDeTeste pareceres = await PareceresDaChamadaDeTeste.CriarAsync(db,
            servicos.GetRequiredService<ICifradorDoParecer>(), convocados, banca, _host.Fase.TipoFaseOrigemId, descricaoDoMotivo: DescricaoDaFalta);
        ConvocadoDeTeste pessoa = convocados.Pessoas.Single();
        await convocados.EnviarAsync(pessoa);
        await convocados.EncaminharAsync(pessoa, banca.Id);
        await PresencaNaChamadaDeTeste.RegistrarFaltaAsync(servicos, convocados, pessoa, pareceres.MotivoId);
        MotivoDeDecisao motivo = await db.Set<MotivoDeDecisao>().SingleAsync(m => m.Id == pareceres.MotivoId);
        return motivo.Codigo.Valor;
    }

    private static void ConferirFalta(string texto, string codigo)
    {
        JsonElement analise = JsonElement.Parse(texto).EnumerateArray().Single().GetProperty("habilitacao")
            .GetProperty("analises").EnumerateArray().Single();
        analise.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("INDEFERIDA");
        JsonElement motivo = analise.GetProperty("motivos").EnumerateArray().Single();
        motivo.GetProperty("codigo").GetString().Should().Be(codigo);
        motivo.GetProperty("descricao").GetString().Should().Be(DescricaoDaFalta);
        motivo.GetProperty("texto").ValueKind.Should().Be(JsonValueKind.Null);
        texto.Should().NotContainAny("conta-de-teste", "registradaPor", "justificativa");
    }

    [Fact(DisplayName = "A pessoa recebe o texto do parecer final da votação, sem votos nem integrantes")]
    public async Task Listar_ParecerDeVotacao_MostraTextoFinalSemVotosNemIntegrantes()
    {
        (Guid ChamadaId, string CodigoDoMotivo, string[] Designacoes) cenario = await PrepararVotacaoAsync();
        Result<AtoPublicadoDto> publicacao = await _publicacao.PublicarAsync(cenario.ChamadaId);
        publicacao.IsSuccess.Should().BeTrue(publicacao.Error?.Message);
        using HttpResponseMessage resposta = await ListarAsync();
        string texto = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, texto);
        ConferirParecerDaVotacao(texto, cenario.CodigoDoMotivo);
        texto.Should().NotContainAny(cenario.Designacoes);
        ConferirSigiloDaVotacao(texto);
    }

    private static void ConferirSigiloDaVotacao(string texto)
    {
        texto.Should().NotContainAny(PareceresDaChamadaDeTeste.MarcacaoDoPrimeiroVoto, PareceresDaChamadaDeTeste.MarcacaoDoSegundoVoto,
            "favoraveis", "desfavoraveis", "formaDoResultado", "UNANIMIDADE", "MAIORIA");
        texto.Should().NotContainAny(PareceresDaChamadaDeTeste.TextoDoPrimeiroVoto, PareceresDaChamadaDeTeste.TextoDoSegundoVoto,
            PareceresDaChamadaDeTeste.ContaDaAvaliadora, NomeDaAvaliadora, PareceresDaChamadaDeTeste.ContaDaPresidencia,
            PareceresDaChamadaDeTeste.NomeDaPresidencia, "voto", "placar", "numeroDoParecer");
        texto.Should().NotContainAny(JsonEncodedText.Encode(PareceresDaChamadaDeTeste.TextoDoPrimeiroVoto).ToString(),
            JsonEncodedText.Encode(PareceresDaChamadaDeTeste.TextoDoSegundoVoto).ToString(),
            JsonEncodedText.Encode(PareceresDaChamadaDeTeste.NomeDaPresidencia).ToString());
    }

    [Fact(DisplayName = "Quem não enviou vê a análise documental indeferida pela falta de envio")]
    public async Task Listar_SemEnvio_MostraAnaliseIndeferida()
    {
        await PublicarComQuemNaoEnviouAsync();
        using HttpResponseMessage resposta = await ListarAsync();
        string texto = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, texto);
        JsonElement habilitacao = JsonElement.Parse(texto).EnumerateArray().Single().GetProperty("habilitacao");
        habilitacao.GetProperty("chamadaNumero").GetInt32().Should().Be(1);
        JsonElement analise = habilitacao.GetProperty("analises").EnumerateArray().Single();
        analise.GetProperty("assunto").GetProperty("codigo").GetString().Should().Be("BANCA_ANALISE_DOCUMENTAL");
        analise.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("INDEFERIDA");
        analise.GetProperty("banca").ValueKind.Should().Be(JsonValueKind.Null);
        analise.GetProperty("motivos").EnumerateArray().Single().GetProperty("codigo").GetString().Should().Be("SEM_ENVIO");
        texto.Should().NotContainAny(PareceresDaChamadaDeTeste.ContaDaAvaliadora, "voto", "numeroDoParecer");
    }

    [Fact(DisplayName = "Outra pessoa não recebe o resultado da inscrição")]
    public async Task Listar_OutraPessoa_NaoEncontraInscricao()
    {
        await PublicarComQuemNaoEnviouAsync();
        using HttpClient cliente = _publicacao.CriarCliente();
        using HttpRequestMessage pedido = new(HttpMethod.Get, new Uri(Rota, UriKind.Relative));
        InscricaoPelaBordaDeTeste.PrepararRequest(pedido, "resultados-da-inscricao");
        pedido.Headers.Remove(TestAuthHandler.CpfHeader);
        pedido.Headers.Remove(TestAuthHandler.UserIdHeader);
        pedido.Headers.Add(TestAuthHandler.CpfHeader, PersonasDeTeste.KevinCarvalho.Valor);
        pedido.Headers.Add(TestAuthHandler.UserIdHeader, "outra-conta");
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await resposta.Content.ReadAsStringAsync()).Should().NotContain("SEM_ENVIO");
    }

    private async Task PublicarComQuemNaoEnviouAsync()
    {
        Guid inscricao = await _host.InscreverAsync(InscricaoPelaBordaDeTeste.Dono, PersonasDeTeste.FernandaDrumond);
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarComQuemNaoEnviouAsync(1, inscricao);
        Result<AtoPublicadoDto> resultado = await _publicacao.PublicarAsync(convocados.Chamada.Id);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
    }

    private async Task<(Guid ChamadaId, string CodigoDoMotivo, string[] Designacoes)> PrepararVotacaoAsync()
    {
        Guid inscricao = await _host.InscreverAsync(InscricaoPelaBordaDeTeste.Dono, PersonasDeTeste.FernandaDrumond);
        return await _host.NoBancoComCifraAsync(async (db, cifrador) =>
        {
            BancaRequerida banca = _host.Fase.BancasRequeridas.Single(b => b.Tipo.Codigo == TipoDeBanca.AnaliseDocumental);
            ConvocadosDaChamadaDeTeste convocados = await ConvocadosDaChamadaDeTeste.ConvocarAsync(db, _host.Processo, 1, 0, jaInscrita: inscricao);
            PareceresDaChamadaDeTeste pareceres = await PareceresDaChamadaDeTeste.CriarAsync(db, cifrador, convocados, banca, _host.Fase.TipoFaseOrigemId, NomeDaAvaliadora);
            ConvocadoDeTeste pessoa = convocados.Pessoas.Single();
            await convocados.EnviarAsync(pessoa);
            string[] designacoes = await pareceres.IndeferirPorVotacaoAsync(pessoa, ItemDoEdital);
            MotivoDeDecisao motivo = await db.Set<MotivoDeDecisao>().SingleAsync(m => m.Id == pareceres.MotivoId);
            return (convocados.Chamada.Id, motivo.Codigo.Valor, designacoes);
        });
    }

    private static void ConferirParecerDaVotacao(string texto, string codigoDoMotivo)
    {
        JsonElement analise = JsonElement.Parse(texto).EnumerateArray().Single().GetProperty("habilitacao")
            .GetProperty("analises").EnumerateArray().Single();
        analise.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("INDEFERIDA");
        JsonElement motivo = analise.GetProperty("motivos").EnumerateArray().Single();
        motivo.GetProperty("codigo").GetString().Should().Be(codigoDoMotivo);
        motivo.GetProperty("descricao").GetString().Should().Be(PareceresDaChamadaDeTeste.DescricaoDoMotivo);
        motivo.GetProperty("texto").GetString().Should().Be(PareceresDaChamadaDeTeste.TextoFinalDaVotacao);
        motivo.GetProperty("documento").ValueKind.Should().Be(JsonValueKind.Null);
    }

    private async Task<(Guid ChamadaId, string CodigoDoMotivo, string NomeDoDocumento)> PrepararConvocacaoAsync(bool comParecer)
    {
        Guid inscricao = await _host.InscreverAsync(InscricaoPelaBordaDeTeste.Dono, PersonasDeTeste.FernandaDrumond);
        return await _host.NoBancoComCifraAsync(async (db, cifrador) =>
        {
            DocumentoExigido exigencia = _host.Processo.DocumentosExigidos.Single();
            BancaRequerida banca = _host.Fase.BancasRequeridas.Single(b => b.Tipo.Codigo == TipoDeBanca.AnaliseDocumental);
            ConvocadosDaChamadaDeTeste convocados = await ConvocadosDaChamadaDeTeste.ConvocarAsync(db, _host.Processo, 1, 0, jaInscrita: inscricao);
            PareceresDaChamadaDeTeste pareceres = await PareceresDaChamadaDeTeste.CriarAsync(db, cifrador, convocados, banca, _host.Fase.TipoFaseOrigemId, NomeDaAvaliadora);
            ConvocadoDeTeste pessoa = convocados.Pessoas.Single();
            await convocados.EnviarAsync(pessoa);
            if (comParecer) await pareceres.IndeferirAsync(pessoa, ItemDoEdital, exigencia);
            else await convocados.EncaminharAsync(pessoa, banca.Id);
            MotivoDeDecisao motivo = await db.Set<MotivoDeDecisao>().SingleAsync(m => m.Id == pareceres.MotivoId);
            return (convocados.Chamada.Id, motivo.Codigo.Valor, exigencia.TipoDocumentoNome);
        });
    }

    private static void ConferirAnalise(string texto, string codigoDoMotivo, string nomeDoDocumento)
    {
        JsonElement habilitacao = JsonElement.Parse(texto).EnumerateArray().Single().GetProperty("habilitacao");
        habilitacao.GetProperty("chamadaNumero").GetInt32().Should().Be(1);
        JsonElement analise = habilitacao.GetProperty("analises").EnumerateArray().Single();
        analise.GetProperty("assunto").GetProperty("codigo").GetString().Should().Be("BANCA_ANALISE_DOCUMENTAL");
        analise.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("INDEFERIDA");
        JsonElement motivo = analise.GetProperty("motivos").EnumerateArray().Single();
        motivo.GetProperty("codigo").GetString().Should().Be(codigoDoMotivo);
        motivo.GetProperty("descricao").GetString().Should().Be(PareceresDaChamadaDeTeste.DescricaoDoMotivo);
        motivo.GetProperty("itensDoEdital").EnumerateArray().Select(static item => item.GetString()).Should().Equal(ItemDoEdital);
        motivo.GetProperty("texto").GetString().Should().Be(PareceresDaChamadaDeTeste.TextoDoParecer);
        motivo.GetProperty("documento").GetProperty("exigencia").GetString().Should().Be(nomeDoDocumento);
    }

    private async Task<HttpResponseMessage> ListarAsync()
    {
        using HttpClient cliente = _publicacao.CriarCliente();
        return await InscricaoPelaBordaDeTeste.EnviarAsync(cliente, HttpMethod.Get, Rota, "resultados-da-inscricao", null, null, null);
    }

    private string Rota => $"/api/selecao/processos-seletivos/{_host.Processo.Id}/inscricao/resultados";
}
