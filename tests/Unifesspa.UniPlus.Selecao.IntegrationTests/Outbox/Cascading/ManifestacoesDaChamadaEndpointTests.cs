namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDaManifestacaoDoCandidatoNoEndpoint;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDoPrazoDaManifestacaoNoEndpoint;

/// <summary>
/// A equipe da fase lista as confirmações da chamada pela rota do host real, com o ponto de decisão e o registro de acessos.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class ManifestacoesDaChamadaEndpointTests(CascadingFixture fixture)
{
    private const string Betina = "betina.neves";
    private const string Leandro = "leandro.viana";
    private const string NaoEncontrado = "uniplus.selecao.processo_seletivo.nao_encontrado";
    private static readonly PermissaoSelecao[] DadosDaLinha = [PermissaoSelecao.DadosInternosConsultar, PermissaoSelecao.DadosPublicosConsultar];

    private readonly ApoioDoPrazoDaManifestacaoNoEndpoint _processos = new(fixture);
    private readonly ApoioDaManifestacaoDoCandidatoNoEndpoint _candidatos = new(fixture);

    [Fact]
    public async Task ListarVinculos_SemPermissaoDeDados_OmiteOVinculo()
    {
        (Publicado publicado, IReadOnlyList<ManifestacaoDeInteresseRecebida> confirmacoes) = await PublicarComConfirmacoesAsync();
        await _processos.ConcederAsync(Betina, UnidadesDeTeste.Ceps.OrigemId);
        using HttpResponseMessage resposta = await _processos.ConsultarAsync(Betina, publicado.RotaDasManifestacoes(1) + "/vinculos");
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        using JsonDocument corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        corpo.RootElement.EnumerateArray().Select(static linha => linha.GetProperty("manifestacaoId").GetGuid())
            .Should().Equal(confirmacoes.Select(static c => c.Id));
        corpo.RootElement.EnumerateArray().SelectMany(static linha => linha.EnumerateObject()).Select(static campo => campo.Name)
            .Should().Equal("manifestacaoId", "manifestacaoId", "manifestacaoId");
    }

    [Fact(DisplayName = "A página segue a ordem de chegada, sem nome nem CPF, e registra um acesso por inscrição exibida")]
    public async Task Listar_PaginaERegistra()
    {
        (Publicado publicado, IReadOnlyList<ManifestacaoDeInteresseRecebida> confirmacoes) = await PublicarComConfirmacoesAsync();
        await _processos.ConcederAsync(Betina, UnidadesDeTeste.Ceps.OrigemId, DadosDaLinha);

        using HttpResponseMessage primeira = await _processos.ConsultarAsync(Betina, publicado.RotaDasManifestacoes(1) + "?limit=2");
        IReadOnlyList<Guid> daPrimeira = await ConferirLinhasAsync(primeira);
        using HttpResponseMessage segunda = await _processos.ConsultarAsync(Betina, publicado.RotaDasManifestacoes(1) + ProximaPagina(primeira).Query);
        IReadOnlyList<Guid> daSegunda = await ConferirLinhasAsync(segunda);

        daPrimeira.Should().Equal(confirmacoes[0].Id, confirmacoes[1].Id);
        daSegunda.Should().Equal(confirmacoes[2].Id);
        RegistrosDasInscricoes(publicado.ProcessoId).Should().BeEquivalentTo(confirmacoes.Select(static c => c.InscricaoId));
    }

    [Fact(DisplayName = "O cursor emitido em uma chamada é recusado em outra")]
    public async Task Listar_CursorDeOutraChamada_400()
    {
        (Publicado publicado, _) = await PublicarComConfirmacoesAsync();
        await _processos.ConcederAsync(Betina, UnidadesDeTeste.Ceps.OrigemId, DadosDaLinha);
        using HttpResponseMessage primeira = await _processos.ConsultarAsync(Betina, publicado.RotaDasManifestacoes(1) + "?limit=2");

        using HttpResponseMessage resposta = await _processos.ConsultarAsync(Betina, publicado.RotaDasManifestacoes(2) + ProximaPagina(primeira).Query);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest, await resposta.Content.ReadAsStringAsync());
        (await CodigoAsync(resposta)).Should().Be("uniplus.cursor.invalido");
    }

    [Fact(DisplayName = "Sem as permissões de dados, a linha traz só o identificador da confirmação, e o acesso fica registrado")]
    public async Task Listar_SemPermissaoDeDados_OmiteOsCampos()
    {
        (Publicado publicado, IReadOnlyList<ManifestacaoDeInteresseRecebida> confirmacoes) = await PublicarComConfirmacoesAsync();
        await _processos.ConcederAsync(Betina, UnidadesDeTeste.Ceps.OrigemId);

        using HttpResponseMessage resposta = await _processos.ConsultarAsync(Betina, publicado.RotaDasManifestacoes(1));

        using JsonDocument corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        corpo.RootElement.EnumerateArray().SelectMany(static linha => linha.EnumerateObject()).Select(static campo => campo.Name)
            .Should().Equal("id", "id", "id");
        RegistrosDasInscricoes(publicado.ProcessoId).Should().BeEquivalentTo(confirmacoes.Select(static c => c.InscricaoId));
    }

    [Fact(DisplayName = "A permissão na unidade dona do processo não alcança a lista e responde o 404 do processo que não existe")]
    public async Task Listar_PermissaoSoNaUnidadeDona_404()
    {
        (Publicado publicado, _) = await PublicarComConfirmacoesAsync();
        await _processos.ConcederAsync(Leandro, publicado.UnidadeDona, DadosDaLinha);

        using HttpResponseMessage resposta = await _processos.ConsultarAsync(Leandro, publicado.RotaDasManifestacoes(1));

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await CodigoAsync(resposta)).Should().Be(NaoEncontrado);
        RegistrosDasInscricoes(publicado.ProcessoId).Should().BeEmpty();
    }

    [Theory(DisplayName = "A unidade que perdeu a fase entre a entrada do pedido e a leitura recebe o 404, na lista e no prazo")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Consultar_UnidadeTrocadaDepoisDaEntrada_404(bool lista)
    {
        (Publicado publicado, _) = await PublicarComConfirmacoesAsync();
        await _processos.ConcederAsync(Leandro, UnidadesDeTeste.Cga.OrigemId, DadosDaLinha);
        IUnidadeDaFaseNaVersaoVigente antesDaTroca = UnidadeAnterior(publicado, UnidadesDeTeste.Cga.OrigemId);
        await using WebApplicationFactory<HostAssemblyMarker> host = HostCom(antesDaTroca);

        using HttpResponseMessage resposta = await _processos.ConsultarAsync(
            Leandro, lista ? publicado.RotaDasManifestacoes(1) : publicado.Rota(1), host);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, await resposta.Content.ReadAsStringAsync());
        (await CodigoAsync(resposta)).Should().Be(NaoEncontrado);
        await antesDaTroca.Received().DaFaseAsync(publicado.ProcessoId, publicado.FaseComChamadas, Arg.Any<CancellationToken>());
        RegistrosDasInscricoes(publicado.ProcessoId).Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem conduz a fase sem chamadas não lista por ela, e a recusa traz também a chamada inválida")]
    public async Task Listar_PelaFaseSemChamadas_422()
    {
        (Publicado publicado, _) = await PublicarComConfirmacoesAsync();
        await _processos.ConcederAsync(Leandro, UnidadesDeTeste.Cga.OrigemId, DadosDaLinha);

        using HttpResponseMessage resposta = await _processos.ConsultarAsync(Leandro, publicado.RotaDasManifestacoes(0, publicado.FaseSemChamadas));

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
        (await RecusasAsync(resposta)).Should().Equal(
            (null, "uniplus.selecao.manifestacao_de_interesse.fase_sem_chamadas"),
            ("numero", "uniplus.selecao.cadastro_de_reserva.numero_da_chamada_invalido"));
    }

    // Três candidatos confirmam na 1ª chamada, um a cada minuto, e um deles confirma também na 2ª, que não pode aparecer na lista.
    private async Task<(Publicado Publicado, IReadOnlyList<ManifestacaoDeInteresseRecebida> DaPrimeira)> PublicarComConfirmacoesAsync()
    {
        Publicado publicado = await _processos.PublicarAsync("CONFIRMA_A_CADA_CHAMADA");
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        PrazoDaManifestacaoDeInteresse daPrimeira = await _candidatos.DefinirPrazoAsync(publicado.ProcessoId, agora.AddDays(-5), agora.AddDays(-3));
        PrazoDaManifestacaoDeInteresse daSegunda = await _candidatos.DefinirPrazoAsync(publicado.ProcessoId, agora.AddDays(-1), agora.AddDays(5), chamada: 2);
        List<ManifestacaoDeInteresseRecebida> confirmacoes = [];
        for (int posicao = 0; posicao < 3; posicao++)
        {
            Candidato candidato = Persona(posicao);
            Guid inscricaoId = await _candidatos.InscreverAsync(publicado.ProcessoId, candidato);
            confirmacoes.Add(await _candidatos.ConfirmarNoBancoAsync(daPrimeira, inscricaoId, candidato, minutos: posicao));
        }

        await _candidatos.ConfirmarNoBancoAsync(daSegunda, confirmacoes[0].InscricaoId, Persona(0));
        return (publicado, confirmacoes);
    }

    // A entrada do pedido lê a unidade por esta porta, e a consulta lê a versão publicada, que tem a unidade nova.
    private static IUnidadeDaFaseNaVersaoVigente UnidadeAnterior(Publicado publicado, Guid unidadeId)
    {
        IUnidadeDaFaseNaVersaoVigente fases = Substitute.For<IUnidadeDaFaseNaVersaoVigente>();
        fases.DaFaseAsync(publicado.ProcessoId, publicado.FaseComChamadas, Arg.Any<CancellationToken>())
            .Returns(new UnidadeDaFase(publicado.FaseComChamadas, unidadeId));
        return fases;
    }

    private WebApplicationFactory<HostAssemblyMarker> HostCom(IUnidadeDaFaseNaVersaoVigente fases) =>
        fixture.Factory.WithWebHostBuilder(construtor =>
            construtor.ConfigureServices(servicos => servicos.TrocarServicoDeTeste(ServiceDescriptor.Scoped(_ => fases))));

    private IEnumerable<Guid?> RegistrosDasInscricoes(Guid processoId) =>
        fixture.Factory.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Where(registro => registro.ProcessoId == processoId && registro.Permitido && registro.InscricaoId is not null)
            .Select(static registro => registro.InscricaoId);

    private static async Task<IReadOnlyList<Guid>> ConferirLinhasAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        using JsonDocument json = JsonDocument.Parse(corpo);
        JsonElement[] linhas = [.. json.RootElement.EnumerateArray()];
        linhas.Should().AllSatisfy(static linha => linha.EnumerateObject().Select(static campo => campo.Name)
            .Should().BeEquivalentTo("id", "numeroInscricao", "curso", "confirmadaEm"));
        return [.. linhas.Select(static linha => linha.GetProperty("id").GetGuid())];
    }

    private static Uri ProximaPagina(HttpResponseMessage resposta)
    {
        string proxima = string.Join(",", resposta.Headers.GetValues("Link")).Split(',')
            .Select(static parte => parte.Trim()).Single(static parte => parte.EndsWith("rel=\"next\"", StringComparison.Ordinal));
        int inicio = proxima.IndexOf('<', StringComparison.Ordinal) + 1;
        return new Uri(proxima[inicio..proxima.IndexOf('>', StringComparison.Ordinal)], UriKind.Absolute);
    }
}
