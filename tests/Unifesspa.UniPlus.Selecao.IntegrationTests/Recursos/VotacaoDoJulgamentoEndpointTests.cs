namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos.CenarioDaVotacaoPelaApi;

/// <summary>A banca consulta o julgamento, vota e encerra a votação pela API inteira, com permissão, designação e trava do banco.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class VotacaoDoJulgamentoEndpointTests(CascadingFixture fixture)
{
    private const string Favoravel = "FAVORAVEL";
    private const string Desfavoravel = "DESFAVORAVEL";

    [Theory(DisplayName = "A consulta mostra o desempate declarado no edital")]
    [InlineData(DesempateDaVotacao.VotoDaPresidencia, "VOTO_DA_PRESIDENCIA", "Voto da presidência")]
    [InlineData(DesempateDaVotacao.NovaVotacao, "NOVA_VOTACAO", "Nova votação")]
    public async Task Consulta_DesempateDoEdital(DesempateDaVotacao desempate, string codigo, string rotulo)
    {
        RegraDeDeliberacao regra = RegraDeDeliberacao.Criar(new(
            ModoDeDeliberacao.ColegiadaComVotacao.Codigo(), 3, 0,
            new(2, CriterioDeVotacao.MaioriaSimples.Codigo(), desempate.Codigo(), EncerramentoDaVotacao.PresidenciaNoQuorum.Codigo(), null),
            TemVicePresidente: true)).ValorEsperado();
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture, regra);
        await cenario.ProporAsync();

        JsonElement campo = (await LerAsync(cenario.ConsultarAsync(cenario.Integrante), HttpStatusCode.OK)).GetProperty("votacao").GetProperty("desempate");

        (campo.GetProperty("codigo").GetString(), campo.GetProperty("rotulo").GetString()).Should().Be((codigo, rotulo));
    }

    [Fact(DisplayName = "Dois integrantes votam, o vice encerra, e a consulta passa a trazer o placar")]
    public async Task VotarEEncerrar()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        Guid proposta = await cenario.ProporAsync();

        JsonElement voto = await LerAsync(cenario.VotarAsync(cenario.Presidencia, proposta, Favoravel), HttpStatusCode.Created);
        await LerAsync(cenario.VotarAsync(cenario.Integrante, proposta, Favoravel), HttpStatusCode.Created);
        JsonElement encerramento = await LerAsync(cenario.EncerrarAsync(cenario.Vice, proposta), HttpStatusCode.Created);

        voto.GetProperty("votacaoEncerrada").GetBoolean().Should().BeFalse();
        VotacaoDoJulgamento votacao = (await cenario.PropostaGravadaAsync()).Votacao!;
        votacao.Id.Should().Be(encerramento.GetProperty("id").GetGuid());
        votacao.EncerradaPorContaId.Should().Be(cenario.Vice.Pessoa.ContaId);
        JsonElement consulta = await LerAsync(cenario.ConsultarAsync(cenario.Integrante), HttpStatusCode.OK);
        ExigirOPlacarUnanime(consulta.GetProperty("votacao").GetProperty("placar"));
    }

    private static void ExigirOPlacarUnanime(JsonElement placar) =>
        (placar.GetProperty("sentido").GetProperty("codigo").GetString(), placar.GetProperty("favoraveis").GetInt32(),
            placar.GetProperty("desfavoraveis").GetInt32()).Should().Be((Favoravel, 2, 0));

    [Fact(DisplayName = "A consulta diz a quem conduz o que impede encerrar, com o código publicado, e nada a quem não conduz")]
    public async Task Consulta_ImpedimentosSoAQuemConduz()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        await LerAsync(cenario.VotarAsync(cenario.Integrante, await cenario.ProporAsync(), Favoravel), HttpStatusCode.Created);

        JsonElement deQuemConduz = (await LerAsync(cenario.ConsultarAsync(cenario.Vice), HttpStatusCode.OK)).GetProperty("minhaParticipacao");
        JsonElement deIntegrante = (await LerAsync(cenario.ConsultarAsync(cenario.Integrante), HttpStatusCode.OK)).GetProperty("minhaParticipacao");

        deQuemConduz.GetProperty("impedimentosDoEncerramento").EnumerateArray().Select(static item => item.GetProperty("codigo").GetString())
            .Should().Equal(VotacaoDaBancaErrorCodes.FaltamVotos);
        deQuemConduz.GetProperty("podeEncerrar").GetBoolean().Should().BeFalse();
        deIntegrante.GetProperty("impedimentosDoEncerramento").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact(DisplayName = "O voto traz o endereço do julgamento, não se guarda, e repetir com a mesma chave devolve o mesmo voto")]
    public async Task Voto_RespostaERepeticao()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        Guid proposta = await cenario.ProporAsync();
        string chave = Guid.NewGuid().ToString();

        using HttpResponseMessage primeira = await cenario.VotarAsync(cenario.Integrante, proposta, Favoravel, chave);
        using HttpResponseMessage repetida = await cenario.VotarAsync(cenario.Integrante, proposta, Favoravel, chave);

        (primeira.StatusCode, primeira.Headers.CacheControl?.NoStore).Should().Be((HttpStatusCode.Created, true));
        repetida.StatusCode.Should().Be(HttpStatusCode.Created);
        (await repetida.Content.ReadAsStringAsync()).Should().Be(await primeira.Content.ReadAsStringAsync());
        repetida.Headers.Location.Should().Be(primeira.Headers.Location);
        await LerAsync(cenario.EnviarAsync(HttpMethod.Get, primeira.Headers.Location!.ToString(), cenario.Integrante), HttpStatusCode.OK);
        (await cenario.PropostaGravadaAsync()).Votos.Should().ContainSingle();
    }

    [Fact(DisplayName = "A consulta só tem os campos previstos e, durante a votação, não mostra a quem não votou o sentido de voto algum")]
    public async Task Consulta_SoOsCamposPrevistosESemVotoAlheio()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        await LerAsync(cenario.VotarAsync(cenario.Integrante, await cenario.ProporAsync(), Desfavoravel), HttpStatusCode.Created);

        using HttpResponseMessage resposta = await cenario.ConsultarAsync(cenario.Vice);
        string corpo = await resposta.Content.ReadAsStringAsync();

        (resposta.StatusCode, resposta.Headers.CacheControl?.NoStore).Should().Be((HttpStatusCode.OK, true));
        ExigirSoOsCamposPrevistos(corpo);
        corpo.Should().NotContain(cenario.Integrante.Pessoa.ContaId).And.NotContain(cenario.Julgamento.InscricaoId.ToString())
            .And.NotContain(CenarioDoRecursoGravado.Texto);
    }

    [Theory(DisplayName = "Presidência e vice conduzem o julgamento, e o integrante não, mesmo com a permissão")]
    [InlineData(FuncaoNaBanca.Presidencia, true)]
    [InlineData(FuncaoNaBanca.VicePresidencia, true)]
    [InlineData(FuncaoNaBanca.Integrante, false)]
    public async Task Consulta_Conduz(FuncaoNaBanca funcao, bool conduz)
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        DesignacaoNaBanca quem = new[] { cenario.Presidencia, cenario.Vice, cenario.Integrante }.Single(membro => membro.FuncaoNaBanca == funcao);

        JsonElement participacao = (await LerAsync(cenario.ConsultarAsync(quem), HttpStatusCode.OK)).GetProperty("minhaParticipacao");

        participacao.GetProperty("conduz").GetBoolean().Should().Be(conduz);
        participacao.GetProperty("podeVotar").GetBoolean().Should().BeFalse("ainda não há proposta");
    }

    [Fact(DisplayName = "O integrante que não conduz não encerra a votação, mesmo com a permissão")]
    public async Task Integrante_NaoEncerra()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        Guid proposta = await cenario.ProporAsync();

        await LerAsync(cenario.EncerrarAsync(cenario.Integrante, proposta), HttpStatusCode.NotFound);

        (await cenario.PropostaGravadaAsync()).Votacao.Should().BeNull();
    }

    [Fact(DisplayName = "Encerrar sem quórum é recusado, e a votação continua aberta para os votos que faltam")]
    public async Task EncerrarSemQuorum()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        Guid proposta = await cenario.ProporAsync();
        await LerAsync(cenario.VotarAsync(cenario.Presidencia, proposta, Favoravel), HttpStatusCode.Created);

        await ExigirRecusaAsync(cenario.EncerrarAsync(cenario.Presidencia, proposta),
            HttpStatusCode.UnprocessableEntity, VotacaoDaBancaErrorCodes.FaltamVotos);

        await LerAsync(cenario.VotarAsync(cenario.Integrante, proposta, Favoravel), HttpStatusCode.Created);
        await LerAsync(cenario.EncerrarAsync(cenario.Presidencia, proposta), HttpStatusCode.Created);
    }

    [Fact(DisplayName = "No empate o encerramento espera o voto da presidência, e o sentido dela prevalece")]
    public async Task Empate_DesempataAPresidencia()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        Guid proposta = await cenario.ProporAsync();
        await LerAsync(cenario.VotarAsync(cenario.Vice, proposta, Favoravel), HttpStatusCode.Created);
        await LerAsync(cenario.VotarAsync(cenario.Integrante, proposta, Desfavoravel), HttpStatusCode.Created);

        await ExigirRecusaAsync(cenario.EncerrarAsync(cenario.Vice, proposta),
            HttpStatusCode.UnprocessableEntity, VotacaoDaBancaErrorCodes.VotosInsuficientesParaEncerrar);
        await LerAsync(cenario.VotarAsync(cenario.Presidencia, proposta, Desfavoravel), HttpStatusCode.Created);
        await LerAsync(cenario.EncerrarAsync(cenario.Vice, proposta), HttpStatusCode.Created);

        (await cenario.PropostaGravadaAsync()).Votacao!.SentidoApurado.Should().Be(SentidoDoMotivo.Desfavoravel);
    }

    [Fact(DisplayName = "O integrante substituído deixa de ver o julgamento, o voto dele vale, e o suplente não vota pelo mesmo lugar")]
    public async Task IntegranteSubstituido_OVotoContinua()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        Guid proposta = await cenario.ProporAsync();
        await LerAsync(cenario.VotarAsync(cenario.Integrante, proposta, Favoravel), HttpStatusCode.Created);
        DesignacaoNaBanca suplente = await cenario.DesignarAsync(FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);
        await cenario.SubstituirOIntegranteAsync(suplente);

        await LerAsync(cenario.VotarAsync(cenario.Integrante, proposta, Desfavoravel), HttpStatusCode.NotFound);
        await ExigirRecusaAsync(cenario.VotarAsync(suplente, proposta, Desfavoravel), HttpStatusCode.Conflict, VotacaoDaBancaErrorCodes.LugarJaVotou);

        (await cenario.PropostaGravadaAsync()).Votos.Should().ContainSingle().Which.Sentido.Should().Be(SentidoDoMotivo.Favoravel);
    }

    [Fact(DisplayName = "No julgamento já decidido, votar e encerrar são recusados")]
    public async Task JaDecidido_Recusa()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture, materia: TipoMotivoDeDecisao.AnaliseDocumental);
        Guid proposta = await cenario.ProporEAprovarAsync();
        await LerAsync(cenario.DecidirAsync(cenario.Presidencia, proposta, await cenario.EscolherMotivoAsync()), HttpStatusCode.Created);

        JsonElement recusa = await LerAsync(cenario.VotarAsync(cenario.Integrante, proposta, Desfavoravel), HttpStatusCode.Conflict);

        Codigos(recusa).Should().Equal(JulgamentoDeRecursoErrorCodes.JulgamentoConcluido, JulgamentoDeRecursoErrorCodes.VotacaoEncerrada);
        await ExigirRecusaAsync(cenario.EncerrarAsync(cenario.Presidencia, proposta), HttpStatusCode.Conflict, JulgamentoDeRecursoErrorCodes.JulgamentoConcluido);
    }

    [Fact(DisplayName = "Quem está inscrito no processo é impedido de consultar, votar e encerrar, mesmo na presidência")]
    public async Task Inscrita_Impedida()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        Guid proposta = await cenario.ProporAsync();
        await cenario.Processo.InscreverAsync(cenario.Presidencia.Pessoa);
        const string impedida = "uniplus.auth.impedido_por_inscricao_no_processo";

        await ExigirRecusaAsync(cenario.ConsultarAsync(cenario.Presidencia), HttpStatusCode.Forbidden, impedida);
        await ExigirRecusaAsync(cenario.VotarAsync(cenario.Presidencia, proposta, Favoravel), HttpStatusCode.Forbidden, impedida);
        await ExigirRecusaAsync(cenario.EncerrarAsync(cenario.Presidencia, proposta), HttpStatusCode.Forbidden, impedida);

        (await cenario.PropostaGravadaAsync()).Votos.Should().BeEmpty();
    }

    [Fact(DisplayName = "As recusas independentes do voto saem todas na mesma resposta, cada uma com o código dela")]
    public async Task RecusasJuntas()
    {
        await using CenarioDaVotacaoPelaApi cenario = await SoComAPresidenciaAsync(fixture, DateTimeOffset.UtcNow.AddDays(1));

        JsonElement recusa = await LerAsync(cenario.VotarAsync(cenario.Presidencia, Guid.CreateVersion7(), "TALVEZ"), HttpStatusCode.UnprocessableEntity);

        Codigos(recusa).Should().Equal(VotacaoDaBancaErrorCodes.SentidoInvalido, JulgamentoDeRecursoErrorCodes.PrazoEmCurso,
            VotacaoDaBancaErrorCodes.DesignacaoIncompleta, JulgamentoDeRecursoErrorCodes.VotoSemProposta);
        recusa.GetProperty("code").GetString().Should().Be(VotacaoDaBancaErrorCodes.SentidoInvalido);
    }

    [Fact(DisplayName = "O julgamento encaminhado a outra banca não é mais encontrado pela anterior, que não consulta, não vota nem encerra")]
    public async Task EncaminhadoAOutraBanca_NaoEncontrado()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture);
        Guid proposta = await cenario.ProporAsync();
        await LerAsync(cenario.ConsultarAsync(cenario.Presidencia), HttpStatusCode.OK);

        await cenario.EncaminharAOutraBancaAsync();

        const string naoEncontrado = JulgamentoDeRecursoErrorCodes.JulgamentoNaoEncontrado;
        await ExigirRecusaAsync(cenario.ConsultarAsync(cenario.Presidencia), HttpStatusCode.NotFound, naoEncontrado);
        await ExigirRecusaAsync(cenario.VotarAsync(cenario.Presidencia, proposta, Favoravel), HttpStatusCode.NotFound, naoEncontrado);
        await ExigirRecusaAsync(cenario.EncerrarAsync(cenario.Presidencia, proposta), HttpStatusCode.NotFound, naoEncontrado);
    }

    private static void ExigirSoOsCamposPrevistos(string corpo)
    {
        using JsonDocument documento = JsonDocument.Parse(corpo);
        JsonElement consulta = documento.RootElement;
        Campos(consulta).Should().BeEquivalentTo(
            "id", "numeroInscricao", "nome", "analiseContestada", "decisao", "encaminhadoEm", "fimDoPrazoDeRecurso", "situacao",
            "proposta", "minhaParticipacao", "votacao", "decididoPorUmaPessoa", "motivosAceitos", "atribuicao", "decisaoDoRecurso",
            "ultimaDevolucao");
        Campos(consulta.GetProperty("proposta")).Should().BeEquivalentTo("id", "numero", "registradaEm", "melhora", "notas");
        Campos(consulta.GetProperty("minhaParticipacao")).Should().BeEquivalentTo(
            "funcao", "voto", "podeVotar", "conduz", "podeEncerrar", "impedimentosDoEncerramento");
        Campos(consulta.GetProperty("votacao")).Should().BeEquivalentTo(
            "votosNecessarios", "votosRegistrados", "faltam", "encerraSozinha", "placar", "desempate");
        consulta.GetProperty("votacao").GetProperty("placar").ValueKind.Should().Be(JsonValueKind.Null);
        consulta.GetProperty("minhaParticipacao").GetProperty("voto").ValueKind.Should().Be(JsonValueKind.Null);
    }

    private static IEnumerable<string> Campos(JsonElement objeto) => objeto.EnumerateObject().Select(static campo => campo.Name);
}
