namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Chamadas;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Ingresso.Domain.Enums;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static CenarioDaPublicacaoDeChamada;
using static ConferenciaDaRecusa;

/// <summary>A publicação da chamada pela proposta, pela rota do Ingresso, sobre um processo publicado pela Seleção.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PublicacaoDeChamadaEndpointTests(CascadingFixture fixture)
{
    private const string PropostaMudou = "uniplus.ingresso.chamada.proposta_mudou";
    private const string AcessoNegado = "uniplus.auth.forbidden";
    private const string FaseNaoEncontrada = "uniplus.selecao.processo_seletivo.nao_encontrado";

    [Fact(DisplayName = "POST publica a lista consultada, com o ato e a versão; a mesma chave não publica de novo")]
    public async Task Post_ListaConsultada_201EGravaUmaVez()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "lista consultada");
        object pedido = cenario.Pedido(1, await cenario.ResumoAsync());
        string chave = Guid.CreateVersion7().ToString("N");

        using HttpResponseMessage primeira = await cenario.PublicarAsync(pedido, chave);
        using HttpResponseMessage repetida = await cenario.PublicarAsync(pedido, chave);

        primeira.StatusCode.Should().Be(HttpStatusCode.Created, await primeira.Content.ReadAsStringAsync());
        repetida.StatusCode.Should().Be(HttpStatusCode.Created);
        JsonElement corpo = await primeira.Content.ReadFromJsonAsync<JsonElement>();
        corpo.GetProperty("totalDeConvocados").GetInt32().Should().Be(2);
        await ConferirGravadaAsync(cenario, corpo.GetProperty("id").GetGuid());
    }

    [Theory(DisplayName = "POST sem o resumo da lista consultada é 409 e não grava nada")]
    [InlineData(null)]
    [InlineData("0000000000000000000000000000000000000000000000000000000000000000")]
    public async Task Post_ResumoAusenteOuOutro_409(string? resumo)
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "resumo recusado");

        using HttpResponseMessage resposta = await cenario.PublicarAsync(cenario.Pedido(1, resumo));

        await ConferirRecusaAsync(resposta, HttpStatusCode.Conflict, PropostaMudou);
        (await cenario.ChamadasAsync()).Should().BeEmpty();
    }

    [Fact(DisplayName = "O resultado republicado depois da consulta impede publicar a lista vista")]
    public async Task Post_ResultadoRepublicado_409()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "resultado republicado");
        string resumo = await cenario.ResumoAsync();
        cenario.PublicarResultado(cenario.PrimeiraInscricaoId, cenario.SegundaInscricaoId);

        using HttpResponseMessage resposta = await cenario.PublicarAsync(cenario.Pedido(1, resumo));

        await ConferirRecusaAsync(resposta, HttpStatusCode.Conflict, PropostaMudou);
        (await cenario.ChamadasAsync()).Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem resultado ligado a um cálculo a publicação é sempre recusada, junto com o que mais faltar")]
    public async Task Post_LeituraDeProducao_422ComTodasAsRecusas()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarAsync(fixture, "sem resultado");
        object pedido = new { numero = 2, inicioDoEnvio = Agora.AddDays(25), fimDoEnvio = Agora.AddDays(20) };

        using HttpResponseMessage resposta = await cenario.PublicarAsync(pedido);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await RecusaLida.DeAsync(resposta)).Codigos.Should().Equal(
            "uniplus.ingresso.chamada.periodo_invalido",
            "uniplus.ingresso.chamada.classificacao_nao_publicada",
            "uniplus.ingresso.chamada.lista_de_espera_indisponivel",
            "uniplus.validacao.obrigatorio",
            "uniplus.validacao.obrigatorio",
            "uniplus.validacao.obrigatorio");
        (await cenario.ChamadasAsync()).Should().BeEmpty();
    }

    [Fact(DisplayName = "POST sem login é 401, e sem a permissão de publicar responde o mesmo 404 de fase inexistente")]
    public async Task Post_SemAcesso_401Ou404()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "acesso");
        object pedido = cenario.Pedido(1, await cenario.ResumoAsync());
        await cenario.ConcederNaUnidadeDaFaseAsync("conta-que-so-consulta", "ingresso:chamadas:consultar");

        using HttpResponseMessage anonima = await cenario.PublicarAsync(pedido, conta: null);
        using HttpResponseMessage semPermissao = await cenario.PublicarAsync(pedido, conta: "conta-sem-permissao");
        using HttpResponseMessage soConsulta = await cenario.PublicarAsync(pedido, conta: "conta-que-so-consulta");
        using HttpResponseMessage faseInexistente = await cenario.PublicarAsync(pedido, faseId: Guid.CreateVersion7());

        anonima.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        await ConferirNaoEncontradasAsync(semPermissao, soConsulta, faseInexistente);
        (await cenario.ChamadasAsync()).Should().BeEmpty();
    }

    [Fact(DisplayName = "Com publicar e sem consultar é 403 que diz o que falta, sem ler o corpo nem o resultado")]
    public async Task Post_SemConsultar_403()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "sem consultar");
        await cenario.ConcederNaUnidadeDaFaseAsync("conta-que-so-publica", "ingresso:chamadas:publicar");
        int leituras = cenario.Resultado!.Leituras;

        using HttpResponseMessage resposta = await cenario.PublicarAsync(
            new { numero = "não é número" }, conta: "conta-que-so-publica");

        await ConferirRecusaAsync(resposta, HttpStatusCode.Forbidden, AcessoNegado);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("«Consultar chamadas»");
        cenario.Resultado.Leituras.Should().Be(leituras);
        ConferirNegativaRegistrada(cenario, "conta-que-so-publica", "ingresso:chamadas:consultar");
        (await cenario.ChamadasAsync()).Should().BeEmpty();
    }

    [Theory(DisplayName = "Quem publica precisa publicar os documentos da fase e ver os dados de quem convoca: sem uma das permissões é 403 que diz qual falta")]
    [InlineData("selecao:documentos-da-fase:publicar", "«Publicar documentos da fase»")]
    [InlineData("ingresso:convocacoes:consultar", "«Consultar convocados»")]
    [InlineData("ingresso:dados-identificadores:consultar", "«Consultar nome e CPF mascarado dos convocados»")]
    [InlineData("ingresso:dados-sensiveis:consultar", "«Consultar pedido do FADA dos convocados»")]
    public async Task Post_SemUmaDasDemaisPermissoes_403(string ausente, string nome)
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "sem ver os dados");
        // Os casos dividem a unidade: a conta própria evita que um herde a permissão que o outro tinha.
        string conta = $"conta-que-nao-ve-os-dados-{Guid.CreateVersion7():N}";
        await ConcederAsync(cenario, conta, PermissoesDePublicar.Where(permissao => permissao != ausente));
        int leituras = cenario.Resultado!.Leituras;

        using HttpResponseMessage resposta = await cenario.PublicarAsync(new { numero = "não é número" }, conta: conta);

        await ConferirRecusaAsync(resposta, HttpStatusCode.Forbidden, AcessoNegado);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain(nome);
        cenario.Resultado.Leituras.Should().Be(leituras);
        ConferirNegativaRegistrada(cenario, conta, ausente);
        (await cenario.ChamadasAsync()).Should().BeEmpty();
    }

    [Fact(DisplayName = "A publicação não registra acesso permitido a dado de pessoa, porque não entrega nenhum")]
    public async Task Post_Publicada_NaoRegistraAcessoAosDados()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "publicação sem registro de dado");

        await cenario.PublicarConsultadaAsync();

        cenario.Servicos.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Where(registro => registro.AtorContaId == ContaComPermissao && PermissoesDePublicar.Skip(3).Contains(registro.Permissao))
            .Should().BeEmpty();
    }

    [Fact(DisplayName = "Revogada a consulta depois da publicação, a mesma chave responde 403 e não a resposta guardada")]
    public async Task Post_ConsultaRevogadaDepois_MesmaChave403()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "revogada depois");
        const string Conta = "conta-que-perde-a-consulta";
        Dictionary<string, Guid> concessoes = await ConcederAsync(cenario, Conta, PermissoesDePublicar);
        object pedido = cenario.Pedido(1, await cenario.ResumoAsync());
        string chave = Guid.CreateVersion7().ToString("N");
        using HttpResponseMessage publicada = await cenario.PublicarAsync(pedido, chave, Conta);
        publicada.StatusCode.Should().Be(HttpStatusCode.Created, await publicada.Content.ReadAsStringAsync());

        await cenario.RevogarAsync(concessoes["ingresso:chamadas:consultar"]);
        using HttpResponseMessage repetida = await cenario.PublicarAsync(pedido, chave, Conta);

        await ConferirRecusaAsync(repetida, HttpStatusCode.Forbidden, AcessoNegado);
    }

    // Os casos dividem a unidade: cada um usa conta própria para não herdar a concessão que o outro deixou.
    [Theory(DisplayName = "A permissão revogada entre o filtro e a trava impede a publicação")]
    [InlineData("ingresso:chamadas:publicar", HttpStatusCode.NotFound, FaseNaoEncontrada)]
    [InlineData("ingresso:chamadas:consultar", HttpStatusCode.Forbidden, AcessoNegado)]
    [InlineData("selecao:documentos-da-fase:publicar", HttpStatusCode.Forbidden, AcessoNegado)]
    [InlineData("ingresso:convocacoes:consultar", HttpStatusCode.Forbidden, AcessoNegado)]
    [InlineData("ingresso:dados-identificadores:consultar", HttpStatusCode.Forbidden, AcessoNegado)]
    [InlineData("ingresso:dados-sensiveis:consultar", HttpStatusCode.Forbidden, AcessoNegado)]
    public async Task Post_RevogadaEntreOFiltroEATrava_Recusa(string revogada, HttpStatusCode status, string codigo)
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "revogada na espera");
        string conta = $"conta-que-perde-o-acesso-{Guid.CreateVersion7():N}";
        Dictionary<string, Guid> concessoes = await ConcederAsync(cenario, conta, PermissoesDePublicar);
        object pedido = cenario.Pedido(1, await cenario.ResumoAsync());
        await using NpgsqlConnection escrita = await cenario.SegurarProcessoParaEscritaAsync();
        Task<HttpResponseMessage> publicacao = cenario.PublicarAsync(pedido, conta: conta);
        await cenario.AguardarEsperaAsync(escrita.ProcessID, "%selecao.processos_seletivos%");

        await cenario.RevogarAsync(concessoes[revogada]);
        await LiberarAsync(escrita);

        using HttpResponseMessage resposta = await publicacao;
        await ConferirRecusaAsync(resposta, status, codigo);
        (await cenario.ChamadasAsync()).Should().BeEmpty();
    }

    [Fact(DisplayName = "Duas publicações simultâneas do mesmo número: uma grava e a outra recebe 409")]
    public async Task Post_MesmoNumeroAoMesmoTempo_201E409()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "disputa");
        object pedido = cenario.Pedido(1, await cenario.ResumoAsync());
        cenario.Retencao.Armar();
        Task<HttpResponseMessage> primeira = cenario.PublicarAsync(pedido);
        int pid = await cenario.Retencao.AguardarRetidaAsync();
        // A segunda espera a primeira terminar no processo, e só então procura o número.
        Task<HttpResponseMessage> segunda = cenario.PublicarAsync(pedido);
        await cenario.AguardarEsperaAsync(pid, "%selecao.processos_seletivos%");
        cenario.Retencao.Liberar();
        using HttpResponseMessage vencedora = await primeira;
        using HttpResponseMessage perdedora = await segunda;
        vencedora.StatusCode.Should().Be(HttpStatusCode.Created);
        await ConferirRecusaAsync(perdedora, HttpStatusCode.Conflict, "uniplus.ingresso.chamada.numero_ja_usado");
        await SoUmaChamadaEUmAtoAsync(cenario);
    }

    private static async Task SoUmaChamadaEUmAtoAsync(CenarioDaPublicacaoDeChamada cenario)
    {
        (await cenario.ChamadasAsync()).Should().ContainSingle();
        (await cenario.Convocacao.ContarAsync()).Should().Be((1, 1, 1));
    }

    [Fact(DisplayName = "A chamada publicada passa a ser vista pela retificação, na fase dela")]
    public async Task Post_ChamadaPublicada_ERetificacaoAEnxerga()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "retirada da fase");
        (FasesIniciadas antes, FaseCronograma fase) = await cenario.FasesIniciadasAsync();

        await cenario.PublicarConsultadaAsync();

        antes.TemChamada(fase).Should().BeFalse();
        (await cenario.FasesIniciadasAsync()).Iniciadas.TemChamada(fase).Should().BeTrue();
    }

    [Fact(DisplayName = "A retificação não retira a fase com chamada publicada, ainda que o período não tenha começado")]
    public async Task Retificar_RetirandoAFaseDaChamada_Recusa()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "fase com chamada");

        using HttpResponseMessage resposta = await RetificarSemAFaseAsync(cenario, "fase_habilitacao", "HABILITACAO");

        (await RecusaLida.DeAsync(resposta)).Causas.Should().Contain(
            causa => causa.Codigo == "uniplus.selecao.fase_cronograma.fase_iniciada_nao_sai_do_cronograma");
    }

    [Fact(DisplayName = "A chamada publicada numa fase não impede a retificação de retirar outra que não começou")]
    public async Task Retificar_RetirandoOutraFase_Aceita()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "outra fase");

        using HttpResponseMessage resposta = await RetificarSemAFaseAsync(cenario, "fase_ensalamento", formulario: null);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task<HttpResponseMessage> RetificarSemAFaseAsync(
        CenarioDaPublicacaoDeChamada cenario, string fase, string? formulario)
    {
        using HttpResponseMessage publicada = await cenario.PublicarAsync(cenario.Pedido(1, await cenario.ResumoAsync()));
        publicada.StatusCode.Should().Be(HttpStatusCode.Created, await publicada.Content.ReadAsStringAsync());
        JsonObject configuracao = await ApoioDaRetificacaoDeFases.ConfiguracaoAsync(cenario.Publicado);
        JsonArray fases = configuracao["cronograma"]!["fases"]!.AsArray();
        fases.Remove(fases.Single(item => item!["chave"]!.GetValue<string>() == fase));
        if (formulario is not null)
        {
            JsonArray formularios = configuracao["formularios"]!.AsArray();
            formularios.Remove(formularios.Single(item => item!["codigo"]!.GetValue<string>() == formulario));
        }

        return await ApoioDaRetificacaoDeFases.EnviarAsync(cenario.Publicado, configuracao);
    }

    [Fact(DisplayName = "A retificação espera a chamada, que fica com a versão que leu")]
    public async Task Post_ComRetificacaoEmSeguida_FicaComAVersaoLida()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "retificação");
        Guid versaoAnterior = await cenario.VersaoVigenteAsync();
        Guid documento = await cenario.Publicado.SemearDocumentoAsync();
        object pedido = cenario.Pedido(1, await cenario.ResumoAsync());
        cenario.Retencao.Armar();
        Task<HttpResponseMessage> publicacao = cenario.PublicarAsync(pedido);
        int pid = await cenario.Retencao.AguardarRetidaAsync();
        Task<Result> retificacao = cenario.Publicado.RetificarAsync(documento);
        await cenario.AguardarEsperaAsync(pid, "%selecao.processos_seletivos%");
        cenario.Retencao.Liberar();
        using HttpResponseMessage publicada = await publicacao;
        publicada.StatusCode.Should().Be(HttpStatusCode.Created);
        (await retificacao).IsSuccess.Should().BeTrue();
        await ConferirVersaoMantidaAsync(cenario, versaoAnterior);
    }

    [Fact(DisplayName = "A retificação entre a consulta e a publicação é recusada, e a nova consulta publica a versão nova")]
    public async Task Post_RetificacaoDepoisDaConsulta_409ENovaConsultaPublica()
    {
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "retificação antes");
        object pedido = cenario.Pedido(1, await cenario.ResumoAsync());
        (await cenario.Publicado.RetificarAsync(await cenario.Publicado.SemearDocumentoAsync())).IsSuccess.Should().BeTrue();

        using HttpResponseMessage recusada = await cenario.PublicarAsync(pedido);
        await cenario.PublicarConsultadaAsync();

        await ConferirRecusaAsync(recusada, HttpStatusCode.Conflict, PropostaMudou);
        (await cenario.ChamadasAsync()).Should().ContainSingle()
            .Which.VersaoConfiguracaoId.Should().Be(await cenario.VersaoVigenteAsync());
    }

    private static void ConferirNegativaRegistrada(CenarioDaPublicacaoDeChamada cenario, string conta, string permissao) =>
        cenario.Servicos.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Where(registro => registro.AtorContaId == conta && !registro.Permitido)
            .Should().ContainSingle().Which.Permissao.Should().Be(permissao);

    private static async Task ConferirNaoEncontradasAsync(params HttpResponseMessage[] respostas)
    {
        foreach (HttpResponseMessage resposta in respostas)
        {
            await ConferirRecusaAsync(resposta, HttpStatusCode.NotFound, FaseNaoEncontrada);
        }
    }

    private static async Task ConferirVersaoMantidaAsync(CenarioDaPublicacaoDeChamada cenario, Guid versaoLida)
    {
        (await cenario.VersaoVigenteAsync()).Should().NotBe(versaoLida);
        (await cenario.ChamadasAsync()).Should().ContainSingle().Which.VersaoConfiguracaoId.Should().Be(versaoLida);
    }

    private static async Task LiberarAsync(NpgsqlConnection escrita)
    {
        await using NpgsqlCommand desfazer = new("ROLLBACK", escrita);
        await desfazer.ExecuteNonQueryAsync();
    }

    // Cada permissão em concessão própria, para o teste poder retirar uma só.
    private static async Task<Dictionary<string, Guid>> ConcederAsync(
        CenarioDaPublicacaoDeChamada cenario, string conta, IEnumerable<string> permissoes)
    {
        Dictionary<string, Guid> concessoes = new(StringComparer.Ordinal);
        foreach (string permissao in permissoes)
        {
            concessoes[permissao] = await cenario.ConcederNaUnidadeDaFaseAsync(conta, permissao);
        }

        return concessoes;
    }

    private static async Task ConferirGravadaAsync(CenarioDaPublicacaoDeChamada cenario, Guid id)
    {
        Chamada gravada = (await cenario.ChamadasAsync()).Should().ContainSingle().Subject;
        gravada.Id.Should().Be(id);
        gravada.VersaoConfiguracaoId.Should().Be(await cenario.VersaoVigenteAsync());
        gravada.AtoDaClassificacaoId.Should().Be(cenario.Resultado!.Resposta.Classificacao!.AtoId);
        gravada.Convocacoes.Should().HaveCount(2).And.OnlyContain(c => c.Tipo == TipoDaConvocacao.Vaga);
        (await cenario.Convocacao.ContarAsync()).Should().Be((1, 1, 1));
    }
}
