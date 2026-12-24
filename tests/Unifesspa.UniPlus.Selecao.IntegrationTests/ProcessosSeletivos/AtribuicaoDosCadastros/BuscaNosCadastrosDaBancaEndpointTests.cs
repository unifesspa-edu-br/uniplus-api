namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static LeituraPelaRotaDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class BuscaNosCadastrosDaBancaEndpointTests(CascadingFixture fixture)
{
    private const string Busca = "avaliacoes/busca";
    private const string Tipo = "application/vnd.uniplus.busca-nos-cadastros-da-banca.v1+json";

    [Fact]
    public async Task Buscar_PeloNumero_AchaPorUmTrechoDele()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        await leitura.HabilitarAsync();
        Guid procurado = await leitura.Cenario.NovoCadastroAsync();
        Guid outro = await leitura.Cenario.NovoCadastroAsync();
        await NumerarAsync(leitura, procurado, "20275551");
        await NumerarAsync(leitura, outro, "20276662");

        JsonElement achados = await AchadosAsync(leitura, new { termo = "555" });

        Ids(achados).Should().Equal(procurado);
        achados.GetProperty("itens")[0].GetProperty("numeroInscricao").GetString().Should().Be("20275551");
        achados.GetProperty("haMais").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task Buscar_PeloNome_AchaPalavrasEmQualquerOrdem()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        await leitura.HabilitarAsync();
        Guid kevin = await leitura.Cenario.NovoCadastroAsync();
        await NomearAsync(leitura, kevin, PersonasDeTeste.NomeKevinCarvalho);
        await NomearAsync(leitura, await leitura.Cenario.NovoCadastroAsync(), PersonasDeTeste.NomeFernandaDrumond);

        JsonElement achados = await AchadosAsync(leitura, new { termo = "carvalho KEVIN" });

        Ids(achados).Should().Equal(kevin);
        achados.GetProperty("itens")[0].GetProperty("nome").GetString().Should().Be(PersonasDeTeste.NomeKevinCarvalho);
    }

    [Fact]
    public async Task Buscar_PessoaQuePrefereONomeSocial_NaoAchaPeloNomeCivil()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        await leitura.HabilitarAsync();
        Guid fernanda = await leitura.Cenario.NovoCadastroAsync();
        await NomearAsync(leitura, fernanda, PersonasDeTeste.NomeFernandaDrumond, PersonasDeTeste.NomeSocialFernandaDrumond);

        Ids(await AchadosAsync(leitura, new { termo = "ariel" })).Should().Equal(fernanda);
        Ids(await AchadosAsync(leitura, new { termo = "fernanda" })).Should().BeEmpty();
    }

    [Theory]
    [InlineData("Kevin")]
    [InlineData("202755")]
    public async Task Buscar_CadastroDeOutraBanca_NaoAparece(string termo)
    {
        await using LeituraPelaRotaDeTeste leitura = new(fixture, await AssuncaoPelaRotaDeTeste.CriarAsync(fixture, comPreAnalise: true));
        await leitura.HabilitarAsync();
        (Guid daAnalise, _) = await leitura.Cenario.NovaConvocacaoNasDuasBancasAsync();
        await NomearAsync(leitura, daAnalise, PersonasDeTeste.NomeKevinCarvalho);
        await NumerarAsync(leitura, daAnalise, "20275553");

        Ids(await AchadosAsync(leitura, new { termo })).Should().Equal(daAnalise);
    }

    [Fact]
    public async Task Buscar_ComFiltro_ProcuraSoDentroDele()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        Guid meu = await leitura.Cenario.NovoCadastroComAsync(await leitura.HabilitarAsync());
        Guid disponivel = await leitura.Cenario.NovoCadastroAsync();
        await NumerarAsync(leitura, meu, "20275554");
        await NumerarAsync(leitura, disponivel, "20275555");

        Ids(await AchadosAsync(leitura, new { termo = "202755", atribuidaAMim = true })).Should().Equal(meu);
        Ids(await AchadosAsync(leitura, new { termo = "202755", situacao = "DISPONIVEL" })).Should().Equal(disponivel);
        Ids(await AchadosAsync(leitura, new { termo = "202755", modalidade = "LB_Q" })).Should().BeEmpty();
    }

    [Theory]
    [InlineData("kevin", 2)]
    [InlineData("202755", 1)]
    public async Task Buscar_RegistraABuscaPeloNomeNaBancaEUmAcessoPorInscricaoMostrada(string termo, int registrosNaBanca)
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        await leitura.HabilitarAsync();
        Guid cadastro = await leitura.Cenario.NovoCadastroAsync();
        await NomearAsync(leitura, cadastro, PersonasDeTeste.NomeKevinCarvalho);
        await NumerarAsync(leitura, cadastro, "20275556");

        await AchadosAsync(leitura, new { termo });

        Registros(leitura).Count(static registro => registro.ResourceTipo == ResourceTiposSelecao.BancaDaFase).Should().Be(registrosNaBanca);
        Registros(leitura).Where(static registro => registro.ResourceTipo == ResourceTiposSelecao.Inscricao)
            .Select(static registro => registro.InscricaoId!.Value).Should().Equal(await InscricaoAsync(leitura, cadastro));
    }

    [Fact]
    public async Task Buscar_TermoESituacaoInvalidos_Responde422ComAsDuasRecusas()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        await leitura.HabilitarAsync();

        using HttpResponseMessage resposta = await BuscarAsync(leitura, new { termo = "ab", situacao = "INEXISTENTE" });

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta)).GetProperty("errors").EnumerateArray()
            .Select(static erro => (erro.GetProperty("field").GetString(), erro.GetProperty("code").GetString())).Should().Equal(
                ("termo", "uniplus.selecao.avaliacao.termo_da_busca_invalido"),
                ("situacao", "uniplus.selecao.avaliacao.situacao_da_busca_invalida"));
    }

    [Fact]
    public async Task Buscar_CorpoAcimaDoLimite_Responde413()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        await leitura.HabilitarAsync();

        using HttpClient cliente = fixture.Factory.CreateClient();
        using StringContent corpo = new($$"""{"termo":"{{new string('a', 2048)}}"}""", Encoding.UTF8, "application/json");

        using HttpResponseMessage resposta = await EnviarAsync(cliente, leitura, corpo, autenticada: true);

        resposta.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
    }

    [Fact]
    public async Task Buscar_SemIdentidade_Responde401()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);

        using HttpResponseMessage resposta = await BuscarAsync(leitura, new { termo = "kevin" }, autenticada: false);

        resposta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Buscar_SoComPermissaoOuSoComDesignacao_Responde404AntesDeConferirOPedido()
    {
        await using LeituraPelaRotaDeTeste semDesignacao = await CriarAsync(fixture);
        await semDesignacao.Pessoa.ConcederAsync(PermissaoSelecao.AvaliacoesAvaliar.Codigo);
        await using LeituraPelaRotaDeTeste semPermissao = await CriarAsync(fixture);
        await semPermissao.Pessoa.DesignarAsync(FuncaoNaBanca.Presidencia);

        using HttpResponseMessage primeira = await BuscarAsync(semDesignacao, new { termo = "ab" });
        using HttpResponseMessage segunda = await BuscarAsync(semPermissao, new { termo = "ab" });

        primeira.StatusCode.Should().Be(HttpStatusCode.NotFound);
        segunda.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Buscar_PessoaInscritaNoProcesso_Responde403()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        await leitura.HabilitarAsync();
        await leitura.InscreverPessoaAsync();

        using HttpResponseMessage resposta = await BuscarAsync(leitura, new { termo = "kevin" });

        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Buscar_TextoProcurado_NaoApareceEmLog()
    {
        await using LeituraPelaRotaDeTeste leitura = await CriarAsync(fixture);
        await leitura.HabilitarAsync();
        await NomearAsync(leitura, await leitura.Cenario.NovoCadastroAsync(), PersonasDeTeste.NomeKevinCarvalho);
        LogsCapturados logs = new();

        HttpStatusCode[] respostas = await BuscarCapturandoAsync(
            leitura, logs, new { termo = "Kevin Anderson" }, new { termo = "Kevin Anderson", situacao = "X" });

        respostas.Should().Equal(HttpStatusCode.OK, HttpStatusCode.UnprocessableEntity);
        string todos = string.Join('\n', logs.Mensagens);
        todos.Should().Contain(Busca, "a captura precisa ter alcançado a busca");
        todos.Should().NotContainEquivalentOf("Kevin").And.NotContainEquivalentOf("Anderson");
    }

    /// <summary>Faz os pedidos num host em que todo log, de qualquer categoria, passa pela captura.</summary>
    private async Task<HttpStatusCode[]> BuscarCapturandoAsync(LeituraPelaRotaDeTeste leitura, LogsCapturados logs, params object[] corpos)
    {
        await using WebApplicationFactory<HostAssemblyMarker> comLogs = fixture.Factory.WithWebHostBuilder(construtor => construtor.ConfigureTestServices(
            servicos => servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<ILoggerFactory>(new FabricaCapturadora(logs)))));
        using HttpClient cliente = comLogs.CreateClient();
        List<HttpStatusCode> respostas = [];
        // O pedido que leva cada corpo o descarta.
        foreach (JsonContent conteudo in corpos.Select(static corpo => JsonContent.Create(corpo)))
        {
            using HttpResponseMessage resposta = await EnviarAsync(cliente, leitura, conteudo, autenticada: true);
            respostas.Add(resposta.StatusCode);
        }

        return [.. respostas];
    }

    private async Task<HttpResponseMessage> BuscarAsync(LeituraPelaRotaDeTeste leitura, object corpo, bool autenticada = true)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using JsonContent conteudo = JsonContent.Create(corpo);
        return await EnviarAsync(cliente, leitura, conteudo, autenticada);
    }

    private static async Task<HttpResponseMessage> EnviarAsync(HttpClient cliente, LeituraPelaRotaDeTeste leitura, HttpContent conteudo, bool autenticada)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri(leitura.Rota(Busca), UriKind.Relative)) { Content = conteudo };
        if (autenticada)
        {
            pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
            pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, leitura.Pessoa.Conta);
        }

        return await cliente.SendAsync(pedido);
    }

    private async Task<JsonElement> AchadosAsync(LeituraPelaRotaDeTeste leitura, object corpo)
    {
        using HttpResponseMessage resposta = await BuscarAsync(leitura, corpo);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        resposta.Content.Headers.ContentType!.MediaType.Should().Be(Tipo);
        return await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta);
    }

    private IEnumerable<RegistroDecisaoAcesso> Registros(LeituraPelaRotaDeTeste leitura) =>
        fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Where(registro => registro.AtorContaId == leitura.Pessoa.Conta && registro.Permissao == PermissaoSelecao.AvaliacoesAvaliar.Codigo);

    private static Guid[] Ids(JsonElement achados) =>
        [.. achados.GetProperty("itens").EnumerateArray().Select(static item => item.GetProperty("avaliacaoId").GetGuid())];

    private static async Task<Guid> InscricaoAsync(LeituraPelaRotaDeTeste leitura, Guid cadastro)
    {
        Guid encaminhamento = (await leitura.Cenario.CadastroAsync(cadastro)).EncaminhamentoId;
        return (await leitura.Cenario.Designacoes.Contexto.EncaminhamentosDaConvocacao.AsNoTracking()
            .SingleAsync(registro => registro.Id == encaminhamento)).InscricaoId;
    }

    private static async Task NumerarAsync(LeituraPelaRotaDeTeste leitura, Guid cadastro, string numero)
    {
        Guid id = await InscricaoAsync(leitura, cadastro);
        UniPlusDbContext contexto = leitura.Cenario.Designacoes.Contexto;
        InscricaoRecord inscricao = await contexto.Set<InscricaoRecord>().SingleAsync(registro => registro.Id == id);
        inscricao.NumeroInscricao = numero;
        await contexto.SaveChangesAsync();
    }

    // O nome vai na coluna de texto, sem cifra, que a leitura aceita: o teste é sobre a busca, não sobre a decifragem.
    private static async Task NomearAsync(LeituraPelaRotaDeTeste leitura, Guid cadastro, string nome, string? nomeSocial = null)
    {
        Guid inscricao = await InscricaoAsync(leitura, cadastro);
        UniPlusDbContext contexto = leitura.Cenario.Designacoes.Contexto;
        PreenchimentoDoFormularioRecord preenchimento = Preenchimento(inscricao, leitura.Cenario.Designacoes.VersaoId);
        contexto.PreenchimentosDoFormulario.Add(preenchimento);
        contexto.RespostasDaInscricao.Add(Texto(preenchimento, "NOME", nome));
        if (nomeSocial is not null)
        {
            RespostaDaInscricaoRecord prefere = Resposta(preenchimento, "DESEJA_NOME_SOCIAL", TipoDoValorDeResposta.SimOuNao);
            prefere.ValorSimOuNao = true;
            contexto.RespostasDaInscricao.AddRange(prefere, Texto(preenchimento, "NOME_SOCIAL", nomeSocial));
        }

        await contexto.SaveChangesAsync();
    }

    private static PreenchimentoDoFormularioRecord Preenchimento(Guid inscricao, Guid versao) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = inscricao,
        FormularioCodigo = "INSCRICAO",
        FaseChave = "INSCRICAO",
        VersaoConfiguracaoId = versao,
        Motivo = MotivoDoPreenchimento.Formulario,
        Situacao = SituacaoDoPreenchimento.Rascunho,
        CreatedAt = DateTimeOffset.UnixEpoch,
    };

    private static RespostaDaInscricaoRecord Texto(PreenchimentoDoFormularioRecord preenchimento, string dado, string valor)
    {
        RespostaDaInscricaoRecord resposta = Resposta(preenchimento, dado, TipoDoValorDeResposta.Texto);
        resposta.ValorTexto = valor;
        return resposta;
    }

    private static RespostaDaInscricaoRecord Resposta(PreenchimentoDoFormularioRecord preenchimento, string dado, TipoDoValorDeResposta tipo) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = preenchimento.InscricaoId,
        PreenchimentoId = preenchimento.Id,
        DadoCodigo = dado,
        Origem = OrigemDaResposta.Informada,
        Tipo = tipo,
    };
}
