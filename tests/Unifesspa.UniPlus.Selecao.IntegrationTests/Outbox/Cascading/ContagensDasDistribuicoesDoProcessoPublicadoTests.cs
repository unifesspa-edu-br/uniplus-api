namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDoCenarioDeIndicadores;

[Collection(CascadingCollection.Name)]
public sealed class ContagensDasDistribuicoesDoProcessoPublicadoTests(CascadingFixture cenario) : IAsyncLifetime
{
    private const string TipoDeMidia = "application/vnd.uniplus.distribuicoes-do-processo.v1+json";
    private static readonly DateTimeOffset Instante = new(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);
    private readonly ApoioDoCenarioDeIndicadores _apoio = new(cenario);

    public Task InitializeAsync() => _apoio.LimparConcessoesAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task ProcessoPublicadoComReenvio_RetornaContagensDoUltimoEnvio()
    {
        Guid processo = await PublicarComUmaOpcaoAsync();
        await _apoio.ConcederAsync(Pessoa, processo, PermissaoSelecao.ProcessosAcompanhar.Codigo);
        using JsonDocument antes = await ConsultarAsync(processo);
        Guid oferta = antes.RootElement.GetProperty("ofertas")[0].GetProperty("ofertaCursoId").GetGuid();
        await GravarInscricaoComReenvioAsync(processo, oferta);
        using JsonDocument depois = await ConsultarAsync(processo);
        ConferirContagens(depois.RootElement.GetProperty("ofertas")[0]);
    }

    private async Task<Guid> PublicarComUmaOpcaoAsync()
    {
        await TiposDeAtoSeeder.SemearAsync(cenario.Factory.Services);
        (Guid processo, Guid documento) = await PublicacaoPeloEndpointDeTeste.SemearProcessoAsync(
            cenario.Factory, nameof(ProcessoPublicadoComReenvio_RetornaContagensDoUltimoEnvio),
            p => p.DefinirOpcoesDeCurso(new(1, false)).IsSuccess.Should().BeTrue());
        using HttpClient cliente = cenario.Factory.CreateClient();
        using HttpResponseMessage resposta = await PublicacaoPeloEndpointDeTeste.PublicarAsync(cliente, processo, documento);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        return processo;
    }

    private async Task<JsonDocument> ConsultarAsync(Guid processo)
    {
        using HttpResponseMessage resposta = await _apoio.EnviarAsync(Pessoa, $"{Rota}/{processo}/distribuicoes", TipoDeMidia);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
    }

    private async Task GravarInscricaoComReenvioAsync(Guid processo, Guid oferta)
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, processo);
        ComprovanteInscricao anterior = EnviarParaOferta(inscricao, oferta, false, Instante);
        ComprovanteInscricao atual = EnviarParaOferta(inscricao, oferta, true, Instante.AddMinutes(1));
        await using AsyncServiceScope escopo = cenario.Factory.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<IInscricaoRepository>().AdicionarAsync(inscricao);
        IComprovanteDaInscricaoRepository comprovantes = escopo.ServiceProvider.GetRequiredService<IComprovanteDaInscricaoRepository>();
        await comprovantes.AdicionarComprovanteAsync(anterior);
        await comprovantes.AdicionarComprovanteAsync(atual);
        await escopo.ServiceProvider.GetRequiredService<IUnitOfWork>().SalvarAlteracoesAsync();
    }

    private static ComprovanteInscricao EnviarParaOferta(Inscricao inscricao, Guid oferta, bool comModalidade, DateTimeOffset instante)
    {
        ModalidadeDeConcorrencia[] modalidades = comModalidade ? [new("AC", "Ampla concorrência", 0)] : [];
        ResultadoDaAvaliacaoDaInscricao avaliacao = FormularioDeTeste.AvaliacaoSemOcultos with
        {
            Modalidades = new(SituacaoDasModalidades.Concorre, modalidades, [], new DependenciasDaAvaliacao([], [])),
        };
        Result<ComprovanteInscricao> resultado = inscricao.Submeter("000912", PreenchimentoDoCandidato.Criar(
            OpcoesDeCursoDaInscricao.Reidratar(oferta, null), Respostas(), SemGrupos(), []),
            Admitidas with { OfertasDeCurso = new HashSet<Guid> { oferta } },
            new ApuracaoDoEnvio(avaliacao, Respostas(), DefinicoesDosDerivados, [], null), PrecondicaoDe(inscricao), instante);
        resultado.IsSuccess.Should().BeTrue();
        return resultado.Value!;
    }

    private static void ConferirContagens(JsonElement oferta)
    {
        oferta.GetProperty("vagas").GetInt32().Should().Be(40);
        JsonElement opcao = oferta.GetProperty("opcoes")[0];
        opcao.GetProperty("totalDeInscricoes").GetInt64().Should().Be(1);
        opcao.GetProperty("semModalidadeApurada").GetInt64().Should().Be(0);
        opcao.GetProperty("candidatosPorVaga").GetDecimal().Should().Be(0.02m);
        JsonElement modalidade = opcao.GetProperty("modalidades")[0];
        modalidade.GetProperty("codigo").GetString().Should().Be("AC");
        modalidade.GetProperty("inscricoes").GetInt64().Should().Be(1);
        modalidade.GetProperty("vagas").GetInt32().Should().Be(40);
        modalidade.GetProperty("candidatosPorVaga").GetDecimal().Should().Be(0.02m);
    }
}
