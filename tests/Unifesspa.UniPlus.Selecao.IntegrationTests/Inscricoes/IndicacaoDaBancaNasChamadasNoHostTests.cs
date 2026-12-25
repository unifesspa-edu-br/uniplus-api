namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A relação das pessoas de uma análise somando as chamadas da fase, a busca e o alcance de cada unidade, no host real. A
/// heteroidentificação é da unidade da fase e a entrevista é de outra.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class IndicacaoDaBancaNasChamadasNoHostTests(CascadingFixture fixture)
{
    private const string PerfilDaIndicacao = "Indicação da banca dos convocados";
    private readonly string _conta = $"unidade.ficticia.{Guid.NewGuid():N}";

    [Fact(DisplayName = "A inscrição em duas chamadas aparece uma vez em cada, a página seguinte continua a lista e o filtro a limita")]
    public async Task Listar_DuasChamadas_UmaLinhaPorConvocacao()
    {
        ConvocadosParaAsBancasDeTeste convocados = await PrepararAsync(
            nameof(Listar_DuasChamadas_UmaLinhaPorConvocacao), UnidadesDeTeste.Cga.OrigemId);
        EnvioAConferir primeira = (await convocados.ConvocarAsync(1)).Single();
        EnvioAConferir segunda = await convocados.ConvocarNovamenteAsync(primeira.InscricaoId);
        string rota = await RotaDaConsultaAsync(convocados, primeira);
        object todas = new { analiseId = convocados.Bancas[0] };

        using HttpResponseMessage pagina = await EnviarAsync(HttpMethod.Post, $"{rota}?limit=1&include_total=true", todas);
        using HttpResponseMessage seguinte = await EnviarAsync(HttpMethod.Post, ProximaPagina(pagina), todas);
        using HttpResponseMessage filtrada = await ConsultarNaChamadaAsync(convocados, rota, segunda);

        pagina.Headers.GetValues("X-Total-Count").Should().Equal("2");
        Guid[] paginadas = [.. await ConvocacoesAsync(pagina), .. await ConvocacoesAsync(seguinte)];
        paginadas.Should().BeEquivalentTo([primeira.ConvocacaoId, segunda.ConvocacaoId]);
        await ConferirSoADaSegundaChamadaAsync(filtrada, segunda);
    }

    private static async Task ConferirSoADaSegundaChamadaAsync(HttpResponseMessage filtrada, EnvioAConferir segunda)
    {
        (await ConvocacoesAsync(filtrada)).Should().Equal(segunda.ConvocacaoId);
        (await CorpoAsync(filtrada))[0].GetProperty("chamada").GetProperty("numero").GetInt32().Should().Be(2);
    }

    [Fact(DisplayName = "A análise de outra unidade responde na lista e na indicação como a que não existe")]
    public async Task ListarEIndicar_AnaliseDeOutraUnidade_IgualAInexistente()
    {
        ConvocadosParaAsBancasDeTeste convocados = await PrepararAsync(
            nameof(ListarEIndicar_AnaliseDeOutraUnidade_IgualAInexistente), UnidadesDeTeste.Cga.OrigemId);
        EnvioAConferir pessoa = (await convocados.ConvocarAsync(1)).Single();
        string rota = await convocados.RotaDaChamadaAsync(pessoa.ConvocacaoId);
        Guid inexistente = Guid.CreateVersion7();

        using HttpResponseMessage daOutra = await ConsultarAsync(convocados, pessoa, convocados.Entrevista);
        using HttpResponseMessage semAnalise = await ConsultarAsync(convocados, pessoa, inexistente);
        using HttpResponseMessage indicadaNaOutra = await IndicarAsync(rota, convocados.Entrevista, convocados.Entrevista, pessoa);
        using HttpResponseMessage indicadaSemAnalise = await IndicarAsync(rota, inexistente, convocados.Entrevista, pessoa);

        await ConferirMesmaRecusaAsync(daOutra, semAnalise);
        await ConferirMesmaRecusaAsync(indicadaNaOutra, indicadaSemAnalise);
        (await convocados.EncaminhamentosAsync(pessoa.ConvocacaoId)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem tem a permissão só na unidade da entrevista vê a entrevista e não a heteroidentificação")]
    public async Task Listar_SoNaOutraUnidade_AlcancaSoAEntrevista()
    {
        ConvocadosParaAsBancasDeTeste convocados = await PrepararAsync(
            nameof(Listar_SoNaOutraUnidade_AlcancaSoAEntrevista), UnidadesDeTeste.Ceps.OrigemId);
        EnvioAConferir pessoa = (await convocados.ConvocarAsync(1)).Single();

        using HttpResponseMessage entrevista = await ConsultarAsync(convocados, pessoa, convocados.Entrevista);
        using HttpResponseMessage hetero = await ConsultarAsync(convocados, pessoa, convocados.Bancas[0]);

        (await ConvocacoesAsync(entrevista)).Should().Equal(pessoa.ConvocacaoId);
        hetero.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact(DisplayName = "A unidade que cuida da banca na versão vigente vê e indica as pessoas de todas as chamadas")]
    public async Task ListarEIndicar_UnidadeDaVersaoVigente_AlcancaTodasAsChamadas()
    {
        ConvocadosParaAsBancasDeTeste convocados = await PrepararAsync(
            nameof(ListarEIndicar_UnidadeDaVersaoVigente_AlcancaTodasAsChamadas), UnidadesDeTeste.Ceps.OrigemId);
        EnvioAConferir anterior = (await convocados.ConvocarAsync(1)).Single();
        await convocados.RetificarAUnidadeDasBancasAsync(UnidadesDeTeste.Ceps);
        EnvioAConferir seguinte = (await convocados.ConvocarAsync(1)).Single();

        using HttpResponseMessage lista = await ConsultarAsync(convocados, seguinte, convocados.Bancas[0]);
        using HttpResponseMessage indicacao = await IndicarAsync(
            await convocados.RotaDaChamadaAsync(anterior.ConvocacaoId), convocados.Bancas[0], convocados.Bancas[0], anterior);

        (await ConvocacoesAsync(lista)).Should().BeEquivalentTo([anterior.ConvocacaoId, seguinte.ConvocacaoId]);
        indicacao.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact(DisplayName = "O perfil da indicação, sem a consulta de chamadas, lista e indica")]
    public async Task ListarEIndicar_ComOPerfil_SemConsultarChamadas()
    {
        ConvocadosParaAsBancasDeTeste convocados = await PrepararAsync(nameof(ListarEIndicar_ComOPerfil_SemConsultarChamadas));
        string[] permissoes = PerfisDeOperacaoDoRepositorio.PermissoesDo(PerfilDaIndicacao);
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(fixture.Factory.Services, _conta, UnidadesDeTeste.Cga.OrigemId, permissoes);
        EnvioAConferir pessoa = (await convocados.ConvocarAsync(1)).Single();
        string rota = await convocados.RotaDaChamadaAsync(pessoa.ConvocacaoId);

        using HttpResponseMessage lista = await ConsultarAsync(convocados, pessoa, convocados.Bancas[0]);
        using HttpResponseMessage indicacao = await IndicarAsync(rota, convocados.Bancas[0], convocados.Bancas[0], pessoa);

        permissoes.Should().NotContain("ingresso:chamadas:consultar");
        (await ConvocacoesAsync(lista)).Should().Equal(pessoa.ConvocacaoId);
        indicacao.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact(DisplayName = "A busca pelo nome vai no corpo, traz só quem casa e o endereço da página seguinte não leva o texto")]
    public async Task Consultar_PeloNome_SemOTextoNoEndereco()
    {
        ConvocadosParaAsBancasDeTeste convocados = await PrepararAsync(
            nameof(Consultar_PeloNome_SemOTextoNoEndereco), UnidadesDeTeste.Cga.OrigemId);
        List<EnvioAConferir> pessoas = await TresNomeadasAsync(convocados);
        object busca = new { analiseId = convocados.Bancas[0], busca = "carvalho kevin" };

        using HttpResponseMessage pagina = await EnviarAsync(
            HttpMethod.Post, $"{await RotaDaConsultaAsync(convocados, pessoas[0])}?limit=1&include_total=true", busca);
        using HttpResponseMessage seguinte = await EnviarAsync(HttpMethod.Post, ProximaPagina(pagina), busca);

        pagina.Headers.GetValues("X-Total-Count").Should().Equal("2");
        ProximaPagina(pagina).Should().NotContainEquivalentOf("kevin").And.NotContainEquivalentOf("carvalho");
        (await CorpoAsync(pagina))[0].GetProperty("nome").GetString().Should().Be(PersonasDeTeste.NomeKevinCarvalho);
        Guid[] achadas = [.. await ConvocacoesAsync(pagina), .. await ConvocacoesAsync(seguinte)];
        achadas.Should().BeEquivalentTo([pessoas[0].ConvocacaoId, pessoas[1].ConvocacaoId]);
    }

    [Fact(DisplayName = "O texto procurado não vai ao log da aplicação, na busca aceita nem na recusada")]
    public async Task Consultar_PeloNome_NaoGravaOTextoNoLog()
    {
        ConvocadosParaAsBancasDeTeste convocados = await PrepararAsync(
            nameof(Consultar_PeloNome_NaoGravaOTextoNoLog), UnidadesDeTeste.Cga.OrigemId);
        string rota = await RotaDaConsultaAsync(convocados, (await TresNomeadasAsync(convocados))[0]);
        LogsCapturados logs = new();

        HttpStatusCode[] respostas = await ConsultarCapturandoAsync(rota, logs,
            new { analiseId = convocados.Bancas[0], busca = "carvalho kevin" },
            new { analiseId = convocados.Bancas[0], busca = "carvalho kevin", situacao = "X" });

        respostas.Should().Equal(HttpStatusCode.OK, HttpStatusCode.UnprocessableEntity);
        string todos = string.Join('\n', logs.Mensagens);
        todos.Should().Contain("convocacoes-da-analise/consulta", "a captura precisa ter alcançado a consulta");
        todos.Should().NotContainEquivalentOf("kevin").And.NotContainEquivalentOf("carvalho");
    }

    [Fact(DisplayName = "Na avaliação biopsicossocial, o filtro de deficiência traz só quem a informou, com o tipo e sem CID nem laudo")]
    public async Task Consultar_FiltroDeDeficiencia_SemCidNemLaudo()
    {
        ConvocadosParaAsBancasDeTeste convocados = await PrepararAsync(
            nameof(Consultar_FiltroDeDeficiencia_SemCidNemLaudo), UnidadesDeTeste.Cga.OrigemId, biopsicossocial: true);
        List<EnvioAConferir> pessoas = await convocados.ConvocarAsync(2);
        await InformarDeficienciaAsync(convocados, pessoas[0], "VISUAL");
        object filtro = new { analiseId = convocados.Bancas[0], tipoDeDeficiencia = "VISUAL" };

        using HttpResponseMessage resposta = await EnviarAsync(HttpMethod.Post, await RotaDaConsultaAsync(convocados, pessoas[0]), filtro);

        (await ConvocacoesAsync(resposta)).Should().Equal(pessoas[0].ConvocacaoId);
        JsonElement pessoa = (await CorpoAsync(resposta))[0];
        pessoa.GetProperty("deficiencias")[0].GetProperty("codigo").GetString().Should().Be("VISUAL");
        pessoa.GetRawText().Should().NotContainEquivalentOf("\"cid\"").And.NotContainEquivalentOf("laudo");
    }

    /// <summary>Faz os pedidos num host em que todo log, de qualquer categoria, passa pela captura.</summary>
    private async Task<HttpStatusCode[]> ConsultarCapturandoAsync(string rota, LogsCapturados logs, params object[] corpos)
    {
        await using WebApplicationFactory<HostAssemblyMarker> comLogs = fixture.Factory.WithWebHostBuilder(construtor =>
            construtor.ConfigureTestServices(servicos => servicos.TrocarServicoDeTeste(
                ServiceDescriptor.Singleton<ILoggerFactory>(new FabricaCapturadora(logs)))));
        List<HttpStatusCode> respostas = [];
        foreach (object corpo in corpos)
        {
            using HttpClient cliente = comLogs.CreateClient();
            using HttpResponseMessage resposta = await EnviarPorAsync(cliente, HttpMethod.Post, rota, corpo);
            respostas.Add(resposta.StatusCode);
        }

        return [.. respostas];
    }

    private static async Task ConferirMesmaRecusaAsync(HttpResponseMessage daOutraUnidade, HttpResponseMessage daInexistente)
    {
        daOutraUnidade.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await ErrosAsync(daOutraUnidade)).Should().Be(await ErrosAsync(daInexistente));
    }

    private static Task<int> InformarDeficienciaAsync(ConvocadosParaAsBancasDeTeste convocados, EnvioAConferir pessoa, string codigo)
    {
        RespostaDaInscricaoRecord resposta = Resposta(pessoa, "TIPO_DEFICIENCIA", TipoDoValorDeResposta.Opcao);
        resposta.Posicao = 0;
        resposta.ValorCodigo = codigo;
        return GravarNaInscricaoAsync(convocados, resposta);
    }

    private async Task<List<EnvioAConferir>> TresNomeadasAsync(ConvocadosParaAsBancasDeTeste convocados)
    {
        List<EnvioAConferir> pessoas = await convocados.ConvocarAsync(3);
        await NomearAsync(convocados, pessoas[0], PersonasDeTeste.NomeKevinCarvalho);
        await NomearAsync(convocados, pessoas[1], PersonasDeTeste.NomeKevinCarvalho);
        await NomearAsync(convocados, pessoas[2], PersonasDeTeste.NomeFernandaDrumond);
        return pessoas;
    }

    private async Task<HttpResponseMessage> ConsultarNaChamadaAsync(
        ConvocadosParaAsBancasDeTeste convocados, string rota, EnvioAConferir daChamada)
    {
        Guid chamadaId = Guid.Parse((await convocados.RotaDaChamadaAsync(daChamada.ConvocacaoId)).Split('/')[^1]);
        return await EnviarAsync(HttpMethod.Post, rota, new { analiseId = convocados.Bancas[0], chamadaId });
    }

    // O nome é gravado cifrado, como na inscrição.
    private async Task NomearAsync(ConvocadosParaAsBancasDeTeste convocados, EnvioAConferir pessoa, string nome)
    {
        RespostaDaInscricaoRecord resposta = Resposta(pessoa, "NOME", TipoDoValorDeResposta.Texto);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        ValorGravadoDaResposta valores = new(escopo.ServiceProvider.GetRequiredService<IUniPlusEncryptionService>(), new RespostasCifradasLidas());
        await valores.GravarAsync(resposta, JsonSerializer.SerializeToElement(nome),
            new DefinicaoDaResposta(TipoDoValorDeResposta.Texto, Multivalorado: false, Identificador: true), municipio: null, CancellationToken.None);
        await GravarNaInscricaoAsync(convocados, resposta);
    }

    private static Task<int> GravarNaInscricaoAsync(ConvocadosParaAsBancasDeTeste convocados, RespostaDaInscricaoRecord resposta) =>
        convocados.NoBancoAsync(db =>
        {
            db.PreenchimentosDoFormulario.Add(PreenchimentoDe(resposta));
            db.RespostasDaInscricao.Add(resposta);
            return db.SaveChangesAsync();
        });

    private static PreenchimentoDoFormularioRecord PreenchimentoDe(RespostaDaInscricaoRecord resposta) => new()
    {
        Id = resposta.PreenchimentoId,
        InscricaoId = resposta.InscricaoId,
        FormularioCodigo = "INSCRICAO",
        FaseChave = "INSCRICAO",
        VersaoConfiguracaoId = Guid.CreateVersion7(),
        Motivo = MotivoDoPreenchimento.Formulario,
        Situacao = SituacaoDoPreenchimento.Rascunho,
        CreatedAt = DateTimeOffset.UnixEpoch,
    };

    private static RespostaDaInscricaoRecord Resposta(EnvioAConferir pessoa, string dado, TipoDoValorDeResposta tipo) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = pessoa.InscricaoId,
        PreenchimentoId = Guid.CreateVersion7(),
        DadoCodigo = dado,
        Origem = OrigemDaResposta.Informada,
        Tipo = tipo,
    };

    private async Task<ConvocadosParaAsBancasDeTeste> PrepararAsync(
        string nome, Guid? unidadeDaPermissao = null, bool biopsicossocial = false)
    {
        ConvocadosParaAsBancasDeTeste convocados = await ConvocadosParaAsBancasDeTeste.CriarAsync(
            fixture, nome, entrevistaDeOutraUnidade: true, biopsicossocial: biopsicossocial);
        foreach (Guid banca in convocados.Bancas) await convocados.DesignarAsync(banca);
        if (unidadeDaPermissao is { } unidade) await ConcederAsync(unidade);
        return convocados;
    }

    private Task<Guid> ConcederAsync(Guid unidadeId) => ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(
        fixture.Factory.Services, _conta, unidadeId, "selecao:bancas:indicar");

    private static async Task<string> RotaDaConsultaAsync(ConvocadosParaAsBancasDeTeste convocados, EnvioAConferir pessoa)
    {
        string fase = ConvocadosParaAsBancasDeTeste.RotaDaFase(await convocados.RotaDaChamadaAsync(pessoa.ConvocacaoId));
        return $"{fase}/convocacoes-da-analise/consulta";
    }

    private async Task<HttpResponseMessage> ConsultarAsync(ConvocadosParaAsBancasDeTeste convocados, EnvioAConferir pessoa, Guid analiseId) =>
        await EnviarAsync(HttpMethod.Post, await RotaDaConsultaAsync(convocados, pessoa), new { analiseId });

    private Task<HttpResponseMessage> IndicarAsync(string rotaDaChamada, Guid analiseId, Guid bancaId, EnvioAConferir pessoa) =>
        EnviarAsync(HttpMethod.Post, $"{rotaDaChamada}/indicacoes-de-banca",
            new { analiseId, bancaId, convocacaoIds = new[] { pessoa.ConvocacaoId } });

    private async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string rota, object? corpo = null)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        return await EnviarPorAsync(cliente, metodo, rota, corpo);
    }

    private async Task<HttpResponseMessage> EnviarPorAsync(HttpClient cliente, HttpMethod metodo, string rota, object? corpo)
    {
        using HttpRequestMessage pedido = new(metodo, new Uri(rota, UriKind.Relative));
        if (corpo is not null) pedido.Content = JsonContent.Create(corpo);
        if (corpo is not null) pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, _conta);
        return await cliente.SendAsync(pedido);
    }

    private static string ProximaPagina(HttpResponseMessage resposta)
    {
        string proxima = string.Join(",", resposta.Headers.GetValues("Link")).Split(',').Select(static parte => parte.Trim())
            .Single(static parte => parte.EndsWith("rel=\"next\"", StringComparison.Ordinal));
        int inicio = proxima.IndexOf('<', StringComparison.Ordinal) + 1;
        return new Uri(proxima[inicio..proxima.IndexOf('>', StringComparison.Ordinal)], UriKind.Absolute).PathAndQuery;
    }

    private static async Task<Guid[]> ConvocacoesAsync(HttpResponseMessage lista)
    {
        lista.StatusCode.Should().Be(HttpStatusCode.OK);
        return [.. (await CorpoAsync(lista)).EnumerateArray().Select(static item => item.GetProperty("convocacaoId").GetGuid())];
    }

    private static async Task<string> ErrosAsync(HttpResponseMessage recusada) => (await CorpoAsync(recusada)).GetProperty("errors").GetRawText();

    private static async Task<JsonElement> CorpoAsync(HttpResponseMessage resposta)
    {
        using JsonDocument documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return documento.RootElement.Clone();
    }
}
