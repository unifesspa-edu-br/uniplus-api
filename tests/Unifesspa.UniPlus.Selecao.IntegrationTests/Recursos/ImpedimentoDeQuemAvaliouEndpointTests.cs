namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos.CenarioDaVotacaoPelaApi;

/// <summary>
/// O recurso de quem a banca avaliou, pela API: a banca que declara o impedimento deixa de ver o julgamento quando um integrante
/// dela avaliou a pessoa, salvo o já decidido, e a que não declara julga como na análise documental (UNI-REQ-0477).
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ImpedimentoDeQuemAvaliouEndpointTests(CascadingFixture fixture)
{
    private const string NaoEncontrado = "uniplus.selecao.processo_seletivo.nao_encontrado";
    private const string Escolha = "ESCOLHA_DO_AVALIADOR";

    [Fact(DisplayName = "Quando quem deu o parecer passa a integrar a banca que impede, o julgamento some para a banca inteira")]
    public async Task IntegranteAvaliou_BancaNaoVeOJulgamento()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(
            fixture, materia: TipoMotivoDeDecisao.HomologacaoDasInscricoes, daChamada: true, impedeQuemAvaliou: true);
        await cenario.AvaliadaPorAsync(cenario.Processo.Presidencia);
        Guid proposta = await cenario.PropostaRegistradaAsync(cenario.Presidencia);

        await cenario.IncluirNaBancaAsync(cenario.Processo.Presidencia.Pessoa);

        await ExigirRecusaAsync(cenario.ConsultarAsync(cenario.Vice), HttpStatusCode.NotFound, NaoEncontrado);
        await ExigirRecusaAsync(cenario.ListarPessoasQuePodemReceberAsync(cenario.Presidencia), HttpStatusCode.NotFound, NaoEncontrado);
        await ExigirRecusaAsync(cenario.VotarAsync(cenario.Vice, proposta, "FAVORAVEL"), HttpStatusCode.NotFound, NaoEncontrado);
        await ExigirRecusaAsync(cenario.RegistrarPropostaAsync(cenario.Presidencia), HttpStatusCode.NotFound, NaoEncontrado);
        (await LerAsync(cenario.ListarAsync(cenario.Vice), HttpStatusCode.OK)).GetArrayLength().Should().Be(0);
        (await cenario.PropostaGravadaAsync()).Votos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Substituído quem avaliou por um suplente que não avaliou, a mesma banca volta a julgar o recurso")]
    public async Task QuemAvaliouSubstituido_AMesmaBancaVoltaAJulgar()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(
            fixture, materia: TipoMotivoDeDecisao.HomologacaoDasInscricoes, daChamada: true, impedeQuemAvaliou: true);
        await cenario.AvaliadaPorAsync(cenario.Processo.Presidencia);
        await cenario.RevogarAsync(cenario.Integrante);
        DesignacaoNaBanca queAvaliou = await cenario.IncluirNaBancaAsync(cenario.Processo.Presidencia.Pessoa);
        await ExigirRecusaAsync(cenario.ConsultarAsync(cenario.Vice), HttpStatusCode.NotFound, NaoEncontrado);
        DesignacaoNaBanca suplente = await cenario.DesignarAsync(FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);
        await cenario.SubstituirAsync(queAvaliou, suplente);
        await LerAsync(cenario.ConsultarAsync(cenario.Vice), HttpStatusCode.OK);
        (await LerAsync(cenario.ListarAsync(cenario.Vice), HttpStatusCode.OK)).GetArrayLength().Should().Be(1);
        Guid motivo = await cenario.EscolherMotivoAsync(SentidoDoMotivo.Desfavoravel);
        Guid proposta = await cenario.PropostaRegistradaAsync(cenario.Presidencia);
        await IndeferirComSuplenteAsync(cenario, suplente, proposta, motivo);
        (await cenario.JulgamentoGravadoAsync()).Decisao.Should().NotBeNull();
    }

    [Fact(DisplayName = "Quem avaliou e não integra a banca não a impede de julgar")]
    public async Task AvaliadorDeFora_BancaJulga()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(
            fixture, materia: TipoMotivoDeDecisao.HomologacaoDasInscricoes, daChamada: true, impedeQuemAvaliou: true);
        await cenario.AvaliadaPorAsync(cenario.Processo.Presidencia);

        await cenario.PropostaRegistradaAsync(cenario.Presidencia);

        (await LerAsync(cenario.ListarAsync(cenario.Vice), HttpStatusCode.OK)).GetArrayLength().Should().Be(1);
    }

    [Fact(DisplayName = "Sem o registro de quem avaliou, a banca que impede vê o julgamento e nenhum ato é aceito")]
    public async Task SemRegistro_NaoJulga()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(
            fixture, materia: TipoMotivoDeDecisao.HomologacaoDasInscricoes, daChamada: true, impedeQuemAvaliou: true);

        await LerAsync(cenario.ConsultarAsync(cenario.Vice), HttpStatusCode.OK);
        await ExigirRecusaAsync(cenario.RegistrarPropostaAsync(cenario.Presidencia),
            HttpStatusCode.UnprocessableEntity, JulgamentoDeRecursoErrorCodes.DeliberacaoNaoSuportada);
    }

    [Fact(DisplayName =
        "Na banca que não declara a opção, em que uma só pessoa decide, quem deu o parecer na análise documental da pessoa assume e decide o recurso dela")]
    public async Task SemDeclaracaoEUmaSoPessoa_QuemDeuOParecerAssumeEDecide()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture, DecisaoPorUmaSoPessoaEndpointTests.UmaSoPessoaDecide(),
            TipoMotivoDeDecisao.AnaliseDocumental, Escolha, daChamada: true);
        (DesignacaoNaBanca naAnalise, DesignacaoNaBanca noRecurso) = await cenario.DesignarNasDuasBancasAsync();
        await cenario.AvaliadaPorAsync(naAnalise);
        Guid motivo = await cenario.EscolherMotivoAsync(SentidoDoMotivo.Desfavoravel);

        await LerAsync(cenario.AssumirAsync(noRecurso), HttpStatusCode.Created);
        Guid proposta = await cenario.PropostaRegistradaAsync(noRecurso);
        await LerAsync(cenario.DecidirAsync(noRecurso, proposta, motivo), HttpStatusCode.Created);

        (await cenario.JulgamentoGravadoAsync()).Decisao!.DecididaPorContaId.Should().Be(naAnalise.Pessoa.ContaId);
    }

    [Fact(DisplayName = "Decidido o recurso, a banca que passa a ter quem avaliou o consulta e o lista, com a inscrição registrada")]
    public async Task Decidido_BancaContinuaVendo()
    {
        await using CenarioDaVotacaoPelaApi cenario = await DecididoAntesDeIntegrarQuemAvaliouAsync();
        Guid proposta = (await cenario.PropostaGravadaAsync()).Id;

        (await LerAsync(cenario.ConsultarAsync(cenario.Vice), HttpStatusCode.OK))
            .GetProperty("decisaoDoRecurso").ValueKind.Should().Be(JsonValueKind.Object);
        RegistrosPorInscricao(cenario.Vice).Should().ContainSingle().Which.Should().Be(cenario.Julgamento.InscricaoId);
        (await LerAsync(cenario.ListarAsync(cenario.Vice), HttpStatusCode.OK)).GetArrayLength().Should().Be(1);
        await ExigirRecusaAsync(cenario.VotarAsync(cenario.Vice, proposta, "FAVORAVEL"),
            HttpStatusCode.Conflict, JulgamentoDeRecursoErrorCodes.JulgamentoConcluido);
    }

    [Fact(DisplayName = "Sem conseguir registrar o acesso ao julgamento decidido, a resposta é 503, sem a justificativa nem o nome")]
    public async Task Decidido_RegistroFalha_NadaVolta()
    {
        await using CenarioDaVotacaoPelaApi cenario = await DecididoAntesDeIntegrarQuemAvaliouAsync();

        using HttpResponseMessage resposta = await ConsultarComFalhaNoRegistroAsync(cenario, cenario.Vice);

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable, corpo);
        corpo.Should().NotContain(Justificativa).And.NotContain(PersonasDeTeste.NomeSocialFernandaDrumond)
            .And.NotContain(cenario.Julgamento.InscricaoId.ToString());
    }

    // A banca decide quando quem avaliou não a integra; só depois a pessoa que avaliou entra nela.
    private async Task<CenarioDaVotacaoPelaApi> DecididoAntesDeIntegrarQuemAvaliouAsync()
    {
        CenarioDaVotacaoPelaApi cenario = await CriarAsync(
            fixture, materia: TipoMotivoDeDecisao.HomologacaoDasInscricoes, daChamada: true, impedeQuemAvaliou: true);
        await cenario.AvaliadaPorAsync(cenario.Processo.Presidencia);
        Guid motivo = await cenario.EscolherMotivoAsync(SentidoDoMotivo.Desfavoravel);
        Guid proposta = await cenario.PropostaRegistradaAsync(cenario.Presidencia);
        await IndeferirAsync(cenario, proposta, motivo);
        await cenario.IncluirNaBancaAsync(cenario.Processo.Presidencia.Pessoa);
        return cenario;
    }

    private static async Task IndeferirComSuplenteAsync(CenarioDaVotacaoPelaApi cenario, DesignacaoNaBanca suplente, Guid proposta, Guid motivo)
    {
        await LerAsync(cenario.VotarAsync(cenario.Presidencia, proposta, "DESFAVORAVEL"), HttpStatusCode.Created);
        await LerAsync(cenario.VotarAsync(cenario.Vice, proposta, "DESFAVORAVEL"), HttpStatusCode.Created);
        await LerAsync(cenario.VotarAsync(suplente, proposta, "DESFAVORAVEL"), HttpStatusCode.Created);
        await LerAsync(cenario.EncerrarAsync(cenario.Presidencia, proposta), HttpStatusCode.Created);
        await LerAsync(cenario.DecidirAsync(cenario.Presidencia, proposta, motivo), HttpStatusCode.Created);
    }

    private static async Task IndeferirAsync(CenarioDaVotacaoPelaApi cenario, Guid proposta, Guid motivo)
    {
        await LerAsync(cenario.VotarAsync(cenario.Presidencia, proposta, "DESFAVORAVEL"), HttpStatusCode.Created);
        await LerAsync(cenario.VotarAsync(cenario.Integrante, proposta, "DESFAVORAVEL"), HttpStatusCode.Created);
        await LerAsync(cenario.EncerrarAsync(cenario.Presidencia, proposta), HttpStatusCode.Created);
        await LerAsync(cenario.DecidirAsync(cenario.Presidencia, proposta, motivo), HttpStatusCode.Created);
    }

    private async Task<HttpResponseMessage> ConsultarComFalhaNoRegistroAsync(CenarioDaVotacaoPelaApi cenario, DesignacaoNaBanca quem)
    {
        await using WebApplicationFactory<HostAssemblyMarker> comFalha = fixture.Factory.WithWebHostBuilder(static construtor =>
            construtor.ConfigureServices(static servicos => servicos.TrocarServicoDeTeste(
                ServiceDescriptor.Singleton<IRegistroOperacionalRestrito, RegistroQueFalhaNaInscricao>())));
        using HttpClient cliente = comFalha.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Get, new Uri(cenario.Rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, quem.Pessoa.ContaId);
        return await cliente.SendAsync(pedido);
    }

    private IEnumerable<Guid> RegistrosPorInscricao(DesignacaoNaBanca quem) =>
        fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Where(registro => registro.AtorContaId == quem.Pessoa.ContaId && registro.InscricaoId is not null)
            .Select(static registro => registro.InscricaoId!.Value);
}
