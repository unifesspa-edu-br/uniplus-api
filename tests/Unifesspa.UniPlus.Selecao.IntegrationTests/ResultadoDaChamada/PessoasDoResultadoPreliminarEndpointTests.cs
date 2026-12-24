namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static ResultadoDaChamadaNoHostDeTeste;

/// <summary>
/// As pessoas de um resultado preliminar no host real: o que cada permissão mostra, o registro de cada pessoa exibida, a página por cursor
/// e a mesma recusa para tudo o que não se encontra ou não se pode ver.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PessoasDoResultadoPreliminarEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private ResultadoDaChamadaNoHostDeTeste _host = null!;

    public async Task InitializeAsync() =>
        _host = await CriarAsync(fixture, PermissaoSelecao.DadosInternosConsultar, PermissaoSelecao.DadosSensiveisConsultar);

    public Task DisposeAsync() => _host.RemoverConcessoesAsync();

    [Fact(DisplayName = "Com as duas permissões, cada pessoa sai com o número, a participação e as análises, e nada além disso")]
    public async Task Get_ComAsDuasPermissoes_TrazAsPessoas()
    {
        ConvocadosDaChamadaDeTeste convocados = await ConvocarAsync(numero: 1, pessoas: 3, comParecer: 1, comEnvio: 2);

        using HttpResponseMessage resposta = await _host.ObterAsync(PublicaNoCga, Rota(convocados.Chamada));

        string texto = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, texto);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        resposta.Content.Headers.ContentType!.MediaType.Should().Be("application/vnd.uniplus.pessoas-do-resultado-preliminar.v1+json");
        JsonElement[] pessoas = [.. JsonSerializer.Deserialize<JsonElement>(texto).EnumerateArray()];
        pessoas.Should().AllSatisfy(static pessoa => Campos(pessoa).Should().BeEquivalentTo("numeroInscricao", "participacao", "analises"));
        Numeros(pessoas).Should().Equal(convocados.Pessoas.Select(static pessoa => pessoa.NumeroInscricao));
        pessoas.Select(Participacao).Should().Equal("AVALIADA", "PENDENTE", "SEM_ENVIO");
        texto.Should().NotContainAny([PareceresDaChamadaDeTeste.TextoDoParecer, PareceresDaChamadaDeTeste.ContaDaAvaliadora,
            .. convocados.Pessoas.Select(static pessoa => pessoa.InscricaoId.ToString())]);
    }

    [Fact(DisplayName = "Cada parecer cifrado sai decifrado na pessoa dele, com o motivo e os itens do edital")]
    public async Task Get_ParecerCifrado_TrazOMotivo()
    {
        ConvocadosDaChamadaDeTeste convocados = await ConvocarAsync(numero: 1, pessoas: 2, comParecer: 2, comEnvio: 2);

        using HttpResponseMessage resposta = await _host.ObterAsync(PublicaNoCga, Rota(convocados.Chamada));

        JsonElement[] analises = [.. (await PessoasAsync(resposta)).Select(static pessoa => pessoa.GetProperty("analises").EnumerateArray().Single())];
        ConferirAnalise(analises[0], itemDoEdital: "9.1");
        ConferirAnalise(analises[1], itemDoEdital: "9.2");
    }

    private static void ConferirAnalise(JsonElement analise, string itemDoEdital)
    {
        Campos(analise).Should().BeEquivalentTo("assunto", "situacao", "motivos");
        analise.GetProperty("assunto").GetProperty("codigo").GetString().Should().Be("BANCA_ANALISE_DOCUMENTAL");
        analise.GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("INDEFERIDA");
        JsonElement motivo = analise.GetProperty("motivos").EnumerateArray().Should().ContainSingle().Subject;
        Campos(motivo).Should().BeEquivalentTo("codigo", "descricao", "itensDoEdital");
        motivo.GetProperty("descricao").GetString().Should().Be(PareceresDaChamadaDeTeste.DescricaoDoMotivo);
        motivo.GetProperty("itensDoEdital").EnumerateArray().Select(static item => item.GetString())
            .Should().Equal(itemDoEdital);
    }

    [Fact(DisplayName = "Sem a permissão de dado interno, a pessoa sai sem o número, e o acesso fica registrado")]
    public async Task Get_SemPermissaoDeDadoInterno_OmiteONumero()
    {
        ConvocadosDaChamadaDeTeste convocados = await ConvocarAsync(numero: 1, pessoas: 2, comParecer: 1, comEnvio: 1);
        await ConcederSoAsync(PermissaoSelecao.DocumentosDaFasePublicar, PermissaoSelecao.DadosSensiveisConsultar);

        using HttpResponseMessage resposta = await _host.ObterAsync(PublicaNoCga, Rota(convocados.Chamada));

        JsonElement[] pessoas = await PessoasAsync(resposta);
        pessoas.Should().HaveCount(2).And.AllSatisfy(static pessoa => Campos(pessoa).Should().BeEquivalentTo("participacao", "analises"));
        InscricoesRegistradas().Should().BeEquivalentTo(convocados.Pessoas.Select(static pessoa => (Guid?)pessoa.InscricaoId));
    }

    [Theory(DisplayName = "Sem a permissão de dado sensível, a lista responde como se não existisse e não registra pessoa alguma")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Get_SemPermissaoDeDadoSensivel_404(bool comDadoInterno)
    {
        ConvocadosDaChamadaDeTeste convocados = await ConvocarAsync(numero: 1, pessoas: 2, comParecer: 1, comEnvio: 1);
        await ConcederSoAsync(comDadoInterno
            ? [PermissaoSelecao.DocumentosDaFasePublicar, PermissaoSelecao.DadosInternosConsultar]
            : [PermissaoSelecao.DocumentosDaFasePublicar]);

        using HttpResponseMessage resposta = await _host.ObterAsync(PublicaNoCga, Rota(convocados.Chamada));

        await ConferirSemPessoasAsync(resposta);
    }

    [Fact(DisplayName = "A permissão de dado sensível em outra unidade não abre a lista")]
    public async Task Get_DadosSoEmOutraUnidade_404()
    {
        ConvocadosDaChamadaDeTeste convocados = await ConvocarAsync(numero: 1, pessoas: 1, comParecer: 0, comEnvio: 1);
        await ConcederSoAsync(PermissaoSelecao.DocumentosDaFasePublicar);
        await _host.ConcederAsync(PublicaNoCga, _host.Processo.UnidadeAdministradoraOrigemId,
            PermissaoSelecao.DadosInternosConsultar, PermissaoSelecao.DadosSensiveisConsultar);

        using HttpResponseMessage resposta = await _host.ObterAsync(PublicaNoCga, Rota(convocados.Chamada));

        await ConferirSemPessoasAsync(resposta);
    }

    [Fact(DisplayName = "As páginas seguem a ordem do número, vão e voltam pelo cursor, e só a pessoa exibida é registrada")]
    public async Task Get_Paginas_VaoEVoltam()
    {
        ConvocadosDaChamadaDeTeste convocados = await ConvocarAsync(numero: 1, pessoas: 3, comParecer: 0, comEnvio: 0);
        string[] numeros = [.. convocados.Pessoas.Select(static pessoa => pessoa.NumeroInscricao)];

        using HttpResponseMessage primeira = await _host.ObterAsync(PublicaNoCga, $"{Rota(convocados.Chamada)}?limit=2");
        Guid?[] registradas = [.. InscricoesRegistradas()];
        using HttpResponseMessage segunda = await _host.ObterAsync(PublicaNoCga, Endereco(primeira, "next"));
        using HttpResponseMessage volta = await _host.ObterAsync(PublicaNoCga, Endereco(segunda, "prev"));

        Numeros(await PessoasAsync(primeira)).Should().Equal(numeros[..2]);
        registradas.Should().BeEquivalentTo(convocados.Pessoas.Take(2).Select(static pessoa => (Guid?)pessoa.InscricaoId));
        Numeros(await PessoasAsync(segunda)).Should().Equal(numeros[2..]);
        Numeros(await PessoasAsync(volta)).Should().Equal(numeros[..2]);
    }

    [Fact(DisplayName = "O cursor de uma chamada não serve em outra")]
    public async Task Get_CursorDeOutraChamada_400()
    {
        ConvocadosDaChamadaDeTeste primeira = await ConvocarAsync(numero: 1, pessoas: 2, comParecer: 0, comEnvio: 0);
        ConvocadosDaChamadaDeTeste segunda = await ConvocarAsync(numero: 2, pessoas: 2, comParecer: 0, comEnvio: 0);
        using HttpResponseMessage pagina = await _host.ObterAsync(PublicaNoCga, $"{Rota(primeira.Chamada)}?limit=1");

        using HttpResponseMessage resposta = await _host.ObterAsync(PublicaNoCga, Endereco(pagina, "next").Replace(
            primeira.Chamada.Id.ToString(), segunda.Chamada.Id.ToString(), StringComparison.Ordinal));

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await RecusaAsync(resposta)).Codigo.Should().Be("uniplus.cursor.invalido");
    }

    [Fact(DisplayName = "Sem permissão, fase, chamada ou produto inexistente dão a mesma recusa")]
    public async Task Get_NaoEncontradoOuSemPermissao_Mesmo404()
    {
        Chamada chamada = (await ConvocarAsync(numero: 1, pessoas: 1, comParecer: 0, comEnvio: 0)).Chamada;
        using HttpResponseMessage semPermissao = await _host.ObterAsync(PublicaSoNaDona, Rota(chamada));
        semPermissao.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (string? Codigo, string? Titulo, string? Detalhe) esperada = await RecusaAsync(semPermissao);
        esperada.Codigo.Should().Be(NaoEncontrado);

        string[] inexistentes = [_host.Rota(Guid.CreateVersion7()), _host.Rota(chamada.Id, faseId: Guid.CreateVersion7()),
            _host.Rota(chamada.Id, produtoId: Guid.CreateVersion7()), _host.Rota(chamada.Id, processoId: Guid.CreateVersion7())];
        await ConferirMesmaRecusaAsync(esperada, [.. inexistentes.Select(static rota => $"{rota}/pessoas")]);
    }

    private async Task ConferirMesmaRecusaAsync((string? Codigo, string? Titulo, string? Detalhe) esperada, params string[] rotas)
    {
        foreach (string rota in rotas)
        {
            using HttpResponseMessage resposta = await _host.ObterAsync(PublicaNoCga, rota);
            resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, rota);
            (await RecusaAsync(resposta)).Should().Be(esperada, rota);
        }
    }

    [Fact(DisplayName = "Quem publica na fase e está inscrito no processo recebe 403")]
    public async Task Get_InscritoNoProcesso_403()
    {
        ConvocadosDaChamadaDeTeste convocados = await ConvocarAsync(numero: 1, pessoas: 1, comParecer: 0, comEnvio: 0);
        await _host.InscreverAsync(PublicaNoCga);

        using HttpResponseMessage resposta = await _host.ObterAsync(PublicaNoCga, Rota(convocados.Chamada));

        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden, await resposta.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "Sem autenticação, 401")]
    public async Task Get_SemToken_401()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();

        using HttpResponseMessage resposta = await cliente.GetAsync(new Uri($"{_host.Rota(Guid.CreateVersion7())}/pessoas", UriKind.Relative));

        resposta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "Se o registro do acesso não se grava, a resposta é 503, sem nenhuma pessoa")]
    public async Task Get_RegistroIndisponivel_503SemDado()
    {
        ConvocadosDaChamadaDeTeste convocados = await ConvocarAsync(numero: 1, pessoas: 1, comParecer: 1, comEnvio: 1);
        await using WebApplicationFactory<HostAssemblyMarker> semRegistro = _host.HostSemRegistroDeAcesso();
        using HttpClient cliente = semRegistro.CreateClient();

        using HttpResponseMessage resposta = await ObterAsync(cliente, PublicaNoCga, Rota(convocados.Chamada));

        string texto = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable, texto);
        texto.Should().NotContainAny(convocados.Pessoas[0].NumeroInscricao, "INDEFERIDA", PareceresDaChamadaDeTeste.DescricaoDoMotivo);
    }

    [Fact(DisplayName = "O número de consultas ao banco é o mesmo com uma ou com cinco pessoas avaliadas")]
    public async Task Get_MaisPessoas_MesmoNumeroDeConsultas()
    {
        ContadorDeConsultas contador = new();
        await using WebApplicationFactory<HostAssemblyMarker> comContador = _host.HostComContador(contador);
        using HttpClient cliente = comContador.CreateClient();
        ConvocadosDaChamadaDeTeste umaPessoa = await ConvocarAsync(numero: 1, pessoas: 1, comParecer: 1, comEnvio: 1);
        ConvocadosDaChamadaDeTeste cincoPessoas = await ConvocarAsync(numero: 2, pessoas: 5, comParecer: 5, comEnvio: 5);
        // O primeiro pedido prepara o que o host guarda em memória; só os seguintes se comparam.
        await ContarAsync(cliente, contador, umaPessoa.Chamada, pessoas: 1);

        int comUma = await ContarAsync(cliente, contador, umaPessoa.Chamada, pessoas: 1);
        int comCinco = await ContarAsync(cliente, contador, cincoPessoas.Chamada, pessoas: 5);

        comUma.Should().BePositive();
        comCinco.Should().Be(comUma);
    }

    private async Task<int> ContarAsync(HttpClient cliente, ContadorDeConsultas contador, Chamada chamada, int pessoas)
    {
        int antes = contador.Consultas;
        using HttpResponseMessage resposta = await ObterAsync(cliente, PublicaNoCga, Rota(chamada));
        (await PessoasAsync(resposta)).Select(Participacao).Should().Equal(Enumerable.Repeat("AVALIADA", pessoas));
        return contador.Consultas - antes;
    }

    // As primeiras pessoas, na ordem do número, têm parecer e envio, conforme as quantidades pedidas.
    private Task<ConvocadosDaChamadaDeTeste> ConvocarAsync(int numero, int pessoas, int comParecer, int comEnvio) =>
        _host.NoBancoComCifraAsync(async (db, cifrador) =>
        {
            BancaRequerida documental = _host.Fase.BancasRequeridas.Single(static banca => banca.Tipo.Codigo == TipoDeBanca.AnaliseDocumental);
            ConvocadosDaChamadaDeTeste convocados = await ConvocadosDaChamadaDeTeste.ConvocarAsync(db, _host.Processo, numero, pessoas);
            await EnviarAsPrimeirasAsync(convocados, comEnvio);
            PareceresDaChamadaDeTeste pareceres =
                await PareceresDaChamadaDeTeste.CriarAsync(db, cifrador, convocados, documental, _host.Fase.TipoFaseOrigemId);
            for (int posicao = 0; posicao < comParecer; posicao++)
            {
                await pareceres.IndeferirAsync(convocados.Pessoas[posicao], $"9.{posicao + 1}");
            }

            return convocados;
        });

    private static async Task EnviarAsPrimeirasAsync(ConvocadosDaChamadaDeTeste convocados, int quantas)
    {
        foreach (ConvocadoDeTeste convocado in convocados.Pessoas.Take(quantas))
        {
            await convocados.EnviarAsync(convocado);
        }
    }

    private async Task ConcederSoAsync(params PermissaoSelecao[] permissoes)
    {
        await _host.RemoverConcessoesAsync();
        await _host.ConcederAsync(PublicaNoCga, UnidadesDeTeste.Cga.OrigemId, permissoes);
    }

    private string Rota(Chamada chamada) => $"{_host.Rota(chamada.Id)}/pessoas";

    private IEnumerable<Guid?> InscricoesRegistradas() => _host.RegistrosDeAcesso()
        .Where(static registro => registro.ResourceTipo == ResourceTiposSelecao.Inscricao).Select(static registro => registro.InscricaoId);

    private async Task ConferirSemPessoasAsync(HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, await resposta.Content.ReadAsStringAsync());
        (await RecusaAsync(resposta)).Codigo.Should().Be(NaoEncontrado);
        InscricoesRegistradas().Should().OnlyContain(static inscricao => inscricao == null);
    }

    private static async Task<JsonElement[]> PessoasAsync(HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return [.. (await resposta.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray()];
    }

    private static IEnumerable<string> Campos(JsonElement objeto) => objeto.EnumerateObject().Select(static campo => campo.Name);

    private static IEnumerable<string?> Numeros(IEnumerable<JsonElement> pessoas) =>
        pessoas.Select(static pessoa => pessoa.GetProperty("numeroInscricao").GetString());

    private static string? Participacao(JsonElement pessoa) => pessoa.GetProperty("participacao").GetProperty("codigo").GetString();

    private static string Endereco(HttpResponseMessage resposta, string relacao)
    {
        string ligacao = string.Join(",", resposta.Headers.GetValues("Link")).Split(',')
            .Single(parte => parte.Contains($"rel=\"{relacao}\"", StringComparison.Ordinal));
        return ligacao[(ligacao.IndexOf('<', StringComparison.Ordinal) + 1)..ligacao.IndexOf('>', StringComparison.Ordinal)];
    }
}
