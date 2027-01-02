namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O resultado preliminar não retira modalidade: a inscrição, o comprovante e a convocação ficam como estavam.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ModalidadesNoResultadoPreliminarTests(CascadingFixture fixture, ApiNoInstanteDaPublicacao api)
    : IClassFixture<ApiNoInstanteDaPublicacao>, IAsyncLifetime
{
    private const string Cota = "LB_EP";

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

    [Fact(DisplayName = "A pessoa de cota que não enviou continua nas mesmas modalidades depois da publicação")]
    public async Task Publicar_PessoaDeCotaSemEnvio_PreservaModalidades()
    {
        Guid inscricao = await InscreverComCotaAsync();
        ConvocadosDaChamadaDeTeste chamada = await _host.NoBancoAsync(db =>
            ConvocadosDaChamadaDeTeste.ConvocarAsync(db, _host.Processo, numero: 1, pessoas: 0, Cota, inscricao));
        Guid convocacao = chamada.Pessoas.Single().ConvocacaoId;
        EstadoDasModalidades antes = await LerModalidadesAsync(inscricao, convocacao);
        ConferirCota(antes);

        Result<AtoPublicadoDto> resposta = await _publicacao.PublicarAsync(chamada.Chamada.Id);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        (await LerModalidadesAsync(inscricao, convocacao)).Should().BeEquivalentTo(antes, static opcoes => opcoes.WithStrictOrdering());
        (await _host.NoBancoAsync(db => db.ResultadosDasAvaliacoes.AsNoTracking().SingleAsync(r => r.ConvocacaoId == convocacao)))
            .Origem.Should().Be(OrigemDoResultadoDaAvaliacao.SemEnvio);
    }

    private static void ConferirCota(EstadoDasModalidades estado)
    {
        estado.Respostas.Should().HaveCount(2);
        estado.Comprovantes.Should().ContainSingle().Which.Modalidades!.Select(static m => m.Codigo).Should().Equal("AC", Cota);
        estado.Convocacao.Codigo.Should().Be(Cota);
    }

    private async Task<Guid> InscreverComCotaAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        Guid versao = await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().VersoesConfiguracao
            .Where(v => v.ProcessoSeletivoId == _host.Processo.Id).Select(static v => v.Id).SingleAsync();
        Guid id = Guid.CreateVersion7();
        await escopo.ServiceProvider.GetRequiredService<IInscricaoRepository>().AdicionarAsync(Inscricao.Reidratar(
            id, _host.Processo.Id,
            TitularDaInscricao.Reidratar(PersonasDeTeste.FernandaDrumond, InscricaoPelaBordaDeTeste.Dono, TestAuthHandler.DefaultIssuer),
            EstadoDaInscricao.Reidratar(SituacaoInscricao.Enviada, "000903", CancelamentoDaInscricao.Reidratar(null, null, null)),
            Formulario(versao), 1, new DatasDeGravacaoDaInscricao(default, null)));
        await escopo.ServiceProvider.GetRequiredService<IComprovanteDaInscricaoRepository>().AdicionarComprovanteAsync(Comprovante(id));
        await escopo.ServiceProvider.GetRequiredService<IUnitOfWork>().SalvarAlteracoesAsync();
        return id;
    }

    private static FormularioDaInscricao Formulario(Guid versao) => FormularioDaInscricao.Reidratar(
        versao, Preenchimento(),
        new Dictionary<string, JsonElement>(StringComparer.Ordinal) { ["MODALIDADE"] = JsonSerializer.SerializeToElement<string[]>(["AC", Cota]) },
        new Dictionary<string, DefinicaoDaResposta>(StringComparer.Ordinal)
        {
            ["CPF"] = new(TipoDoValorDeResposta.Texto, Multivalorado: false, Identificador: true),
            ["MODALIDADE"] = AvaliacaoDaInscricao.DefinicaoDaModalidade,
        },
        FormulariosDoProcessoDeTeste.Produtores(["CPF", "MODALIDADE"], []));

    private static PreenchimentoDoCandidato Preenchimento() => PreenchimentoDoCandidato.Criar(
        OpcoesDeCursoDaInscricao.Reidratar(null, null),
        new Dictionary<string, JsonElement>(StringComparer.Ordinal) { ["CPF"] = JsonSerializer.SerializeToElement(PersonasDeTeste.FernandaDrumond.Valor) },
        new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(StringComparer.Ordinal), []);

    private static ComprovanteInscricao Comprovante(Guid inscricao) => ComprovanteInscricao.Emitir(
        inscricao, "000903", PublicacaoDoResultadoNoHostDeTeste.Agora.AddDays(-2), Preenchimento(),
        new Dictionary<string, JsonElement>(StringComparer.Ordinal), [],
        ModalidadesDoEnvio.DoComprovante([new("AC", "Ampla concorrência", 0), new(Cota, "Cota", 1)], null));

    private Task<EstadoDasModalidades> LerModalidadesAsync(Guid inscricao, Guid convocacao) => _host.NoBancoAsync(async db =>
    {
        RespostaDaInscricaoRecord[] respostas = await db.RespostasDaInscricao.AsNoTracking()
            .Where(r => r.InscricaoId == inscricao && r.DadoCodigo == "MODALIDADE")
            .OrderBy(static r => r.Posicao).ToArrayAsync();
        ComprovanteInscricao[] comprovantes = await db.ComprovantesInscricao.AsNoTracking()
            .Where(c => c.InscricaoId == inscricao && c.ConvocacaoId == null).OrderBy(static c => c.Id).ToArrayAsync();
        Convocacao pessoa = await db.Set<Convocacao>().AsNoTracking().SingleAsync(c => c.Id == convocacao);
        return new EstadoDasModalidades(respostas,
            [.. comprovantes.Select(Resumir)],
            new(pessoa.GrupoDeVagasDeOrigem.Modalidade.Codigo, pessoa.GrupoDeVagasDeOrigem.Modalidade.Nome));
    });

    private static ModalidadesDoComprovante Resumir(ComprovanteInscricao comprovante) =>
        new(comprovante.Id, comprovante.Modalidades?.ToArray());

    private sealed record EstadoDasModalidades(
        RespostaDaInscricaoRecord[] Respostas, ModalidadesDoComprovante[] Comprovantes, ModalidadeDaPessoa Convocacao);

    private sealed record ModalidadesDoComprovante(Guid Id, ModalidadeDeConcorrencia[]? Modalidades);

    private sealed record ModalidadeDaPessoa(string Codigo, string Nome);
}
