namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static DevolucaoPelaRotaDeTeste;
using static PreAnalisePelaRotaDeTeste;

/// <summary>
/// A devolução da pré-análise diante do limite de cadastros, da redistribuição e do que acontece ao mesmo tempo. O que uma operação
/// grava, a outra, que esperou por ela, enxerga. Pessoas fictícias.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class DevolucaoConcorrenteDaPreAnaliseTests(CascadingFixture fixture)
{
    private const int LimitePorPessoa = 5;
    private const string NaoConcluida = "uniplus.selecao.pre_analise.nao_concluida";
    private const string CadastroMudou = "uniplus.selecao.avaliacao.precondicao_falhou";

    [Fact]
    public async Task Devolver_LimiteCheio_AceitaEOCadastroDevolvidoPassaAContar()
    {
        await using DevolucaoPelaRotaDeTeste caso = await CriarAsync(fixture, nameof(Devolver_LimiteCheio_AceitaEOCadastroDevolvidoPassaAContar));
        CenarioDeCadastrosDaBanca cenario = caso.Caso.Avaliadora.Cenario;
        for (int numero = 0; numero < LimitePorPessoa; numero++)
        {
            await cenario.NovoCadastroComAsync(caso.Caso.Designacao);
        }

        await caso.DevolverAceitaAsync();

        (await ContarNoLimiteAsync(caso)).Should().Be(LimitePorPessoa + 1);
        Guid livre = await cenario.NovoCadastroAsync();
        using HttpResponseMessage assumido = await caso.Caso.Avaliadora.AssumirAsync(
            caso.Caso.Avaliadora.Rota(livre), host: caso.Caso.Candidata.Host);
        (await assumido.Content.ReadAsStringAsync()).Should().Contain("uniplus.selecao.avaliacao.limite_atingido");
    }

    [Fact]
    public async Task Atribuir_CadastroDevolvido_PassaAOutraPessoa()
    {
        await using DevolucaoPelaRotaDeTeste caso = await CriarAsync(fixture, nameof(Atribuir_CadastroDevolvido_PassaAOutraPessoa));
        await caso.DevolverAceitaAsync();
        await using AtribuicaoPelaRotaDeTeste atribuicao = await AtribuicaoPelaRotaDeTeste.SobreAsync(new(fixture, caso.Caso.Avaliadora.Cenario));
        await atribuicao.HabilitarAsync();

        using HttpResponseMessage resposta = await atribuicao.Pessoa.EnviarAsync(
            atribuicao.Rota, atribuicao.Corpo(caso.PreAnalise), host: caso.Caso.Candidata.Host);

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        (await atribuicao.Cenario.CadastroAsync(caso.PreAnalise)).DesignacaoId.Should().Be(atribuicao.Destino.Id);
    }

    [Fact]
    public async Task Devolver_DuasAoMesmoTempo_AceitaSoAPrimeira()
    {
        await using DevolucaoPelaRotaDeTeste caso = await CriarAsync(fixture, nameof(Devolver_DuasAoMesmoTempo_AceitaSoAPrimeira));
        await using AssuncaoPelaRotaDeTeste vice = await HabilitarNaAnaliseAsync(fixture, caso.Caso, FuncaoNaBanca.VicePresidencia);
        string etag = await caso.ETagAsync();

        using HttpResponseMessage segunda = await EnquantoRetidaAsync(
            caso, retido => caso.DevolverAsync(etag, host: retido),
            paciente => caso.DevolverAsync(etag, vice, paciente), "FOR NO KEY UPDATE OF avaliacao");

        await ConferirRecusaAsync(segunda, HttpStatusCode.Conflict, NaoConcluida, CadastroMudou);
    }

    [Fact]
    public async Task Devolver_DuranteAReaberturaPelaPropriaPessoa_EsperaERecusa()
    {
        await using DevolucaoPelaRotaDeTeste caso = await CriarAsync(fixture, nameof(Devolver_DuranteAReaberturaPelaPropriaPessoa_EsperaERecusa));
        await EnviarAsync(caso.Caso);
        string etagDoCadastro = (await LerCadastroAsync(caso.Caso)).ETag;
        string etag = await caso.ETagAsync();

        using HttpResponseMessage devolucao = await EnquantoRetidaAsync(
            caso, retido => ReabrirAsync(caso.Caso, etagDoCadastro, retido),
            paciente => caso.DevolverAsync(etag, host: paciente), "FOR NO KEY UPDATE OF avaliacao");

        await ConferirRecusaAsync(devolucao, HttpStatusCode.Conflict, NaoConcluida, CadastroMudou);
    }

    [Fact]
    public async Task Reenviar_ComNaoDuranteADevolucao_EsperaERecusa()
    {
        await using DevolucaoPelaRotaDeTeste caso = await CriarAsync(
            fixture, nameof(Reenviar_ComNaoDuranteADevolucao_EsperaERecusa), new(PermiteEnviarEmAnalise: false));
        string etag = await caso.ETagAsync();

        using HttpResponseMessage reenvio = await EnquantoRetidaAsync(
            caso, retido => caso.DevolverAsync(etag, host: retido),
            async paciente =>
            {
                using HttpClient cliente = paciente.CreateClient();
                return await EnviarAsync(caso.Caso, cliente);
            }, "FOR SHARE OF avaliacao");

        string recebido = await reenvio.Content.ReadAsStringAsync();
        reenvio.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, recebido);
        recebido.Should().Contain("uniplus.selecao.preenchimento_da_convocacao.cadastro_em_analise");
    }

    [Fact]
    public async Task Devolver_PrazoQueTerminaDuranteAEspera_Recusa()
    {
        await using DevolucaoPelaRotaDeTeste caso = await CriarAsync(fixture, nameof(Devolver_PrazoQueTerminaDuranteAEspera_Recusa));
        string etag = await caso.ETagAsync();
        await using WebApplicationFactory<HostAssemblyMarker> paciente = JaNoAr(EsperaPelaTravaNoHost.Derivar(caso.Caso.Candidata.Host));

        using HttpResponseMessage devolucao = await DisputaPelaRotaDeTeste.ComOCadastroRetidoAsync(fixture,
            caso.Caso.Avaliadora.Cenario.Banca.BancaId, caso.PreAnalise, () => caso.DevolverAsync(etag, host: paciente), () =>
            {
                caso.Caso.Candidata.IrPara(ProcessoComHabilitacaoDeTeste.FimDoEnvio.AddMinutes(1));
                return Task.CompletedTask;
            });

        await ConferirRecusaAsync(devolucao, HttpStatusCode.UnprocessableEntity, "uniplus.selecao.pre_analise.prazo_encerrado");
    }

    // A publicação trava o processo: a devolução que já leu o cadastro espera por ela e vê o resultado, com o prazo ainda aberto.
    [Fact]
    public async Task Devolver_DuranteAPublicacaoDoResultadoDaAnalise_EsperaERecusa()
    {
        await using DevolucaoPelaRotaDeTeste caso = await CriarAsync(
            fixture, nameof(Devolver_DuranteAPublicacaoDoResultadoDaAnalise_EsperaERecusa), new(Ajustar: PreverResultadoDaAnalise));
        string etag = await caso.ETagAsync();
        await using WebApplicationFactory<HostAssemblyMarker> paciente = JaNoAr(EsperaPelaTravaNoHost.Derivar(caso.Caso.Candidata.Host));

        using HttpResponseMessage devolucao = await DuranteAPublicacaoAsync(caso, () => caso.DevolverAsync(etag, host: paciente));

        await ConferirRecusaAsync(devolucao, HttpStatusCode.Conflict, "uniplus.selecao.avaliacao.resultado_publicado");
        (await caso.ConsultarAsync()).GetProperty("podeDevolver").GetBoolean().Should().BeFalse();
    }

    // Retém a primeira operação antes da confirmação, começa a segunda e só solta a primeira quando a segunda espera por ela.
    private async Task<HttpResponseMessage> EnquantoRetidaAsync(DevolucaoPelaRotaDeTeste caso,
        Func<WebApplicationFactory<HostAssemblyMarker>, Task<HttpResponseMessage>> primeira,
        Func<WebApplicationFactory<HostAssemblyMarker>, Task<HttpResponseMessage>> segunda, string bloqueioEsperado)
    {
        RetencaoDaConfirmacaoDeTeste retencao = RetencaoDaConfirmacaoDeTeste.DaReabertura(caso.PreAnalise);
        await using WebApplicationFactory<HostAssemblyMarker> retido = JaNoAr(caso.Caso.Candidata.HostComPausa(retencao));
        await using WebApplicationFactory<HostAssemblyMarker> paciente = JaNoAr(EsperaPelaTravaNoHost.Derivar(caso.Caso.Candidata.Host));
        Task<HttpResponseMessage>? esperando = null;
        await retencao.EnquantoRetidoAsync(primeira(retido), async () =>
        {
            esperando = segunda(paciente);
            await SessaoEsperandoBloqueio.AguardarAsync(fixture.ConnectionString, bloqueioEsperado);
        }, HttpStatusCode.Created);
        return await esperando!;
    }

    private async Task<HttpResponseMessage> DuranteAPublicacaoAsync(
        DevolucaoPelaRotaDeTeste caso, Func<Task<HttpResponseMessage>> pedido)
    {
        Guid processo = caso.Caso.Candidata.Processo.Id;
        EtapaProcesso analise = EtapaDaAnalise(caso.Caso.Candidata.Processo);
        await using MonolitoDbContext publicacao = AssuncaoPelaRotaDeTeste.CriarContexto(fixture);
        await using IDbContextTransaction transacao = await publicacao.Database.BeginTransactionAsync();
        await ProcessoSeletivoRepositoryDeTeste.Criar(publicacao).TravarAsync(processo);
        await DisputaPelaRotaDeTeste.IncluirResultadoSemChamadaAsync(
            publicacao, processo, IdentidadeDoItemDoEdital.DaEtapa(analise, analise.Produtos.Single()));
        Task<HttpResponseMessage> emEspera = pedido();
        await SessaoEsperandoBloqueio.AguardarAsync(fixture.ConnectionString, "FROM selecao.processos_seletivos WHERE id = ");
        await transacao.CommitAsync();
        return await emEspera.WaitAsync(TimeSpan.FromSeconds(30));
    }

    private static void PreverResultadoDaAnalise(ProcessoSeletivo processo) => EtapaDaAnalise(processo)
        .DefinirProdutos([ProdutoDaEtapa.Criar(DadosDoAtoDeTeste.TipoResultadoDaClassificacao, PapelDaPublicacaoPrevista.Definitivo)])
        .IsSuccess.Should().BeTrue();

    private static EtapaProcesso EtapaDaAnalise(ProcessoSeletivo processo) => processo.Etapas
        .Single(static etapa => etapa.Bancas.Any(static banca => banca.Chave.Valor == "banca_entrevista"));

    private static Task<int> ContarNoLimiteAsync(DevolucaoPelaRotaDeTeste caso) => caso.Caso.Candidata.ConsultarAsync(
        banco => new AvaliacoesDaConvocacaoRepository(banco, Options.Create(new TravaDoProcessoOptions()))
            .ContarDaDesignacaoAsync(caso.Caso.Designacao.Id, CancellationToken.None));

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta, HttpStatusCode situacao, params string[] codigos)
    {
        resposta.StatusCode.Should().Be(situacao, await resposta.Content.ReadAsStringAsync());
        JsonElement problema = await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta);
        problema.GetProperty("code").GetString().Should().Be(codigos[0]);
        if (codigos.Length > 1)
        {
            problema.GetProperty("errors").EnumerateArray().Select(static erro => erro.GetProperty("code").GetString())
                .Should().Equal(codigos);
        }
    }
}
