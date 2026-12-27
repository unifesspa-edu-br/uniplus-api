namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaCorrecaoNoCalculo;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class DesempateAposRecursoTests(CascadingFixture fixture) : IAsyncLifetime
{
    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    [InlineData(830, 1990, 2000, 1)]
    [InlineData(700, 2000, 1990, 2)]
    public async Task CalcularDefinitivo_RecursoEmpataNotaFinal_DesempataPorRedacaoEDepoisPorIdade(
        int redacao, int anoPrimeira, int anoSegunda, int ordem)
    {
        Cenario cenario = await PrepararAsync(anoPrimeira, anoSegunda);
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true, ajustar: ComDesempate);
        await PublicarPreliminarAsync(fixture, host, cenario);
        List<ParticipacaoNoCalculo> preliminar = await ParticipacoesAsync(_apoio, cenario);
        List<RespostaDaInscricaoRecord> respostas = await RespostasAsync(cenario);
        Dictionary<Guid, int> revisoes = await _apoio.RevisoesAsync(cenario);
        DecisaoDeRecursoSobreNotaEvent decisao = await CriarDecisaoAsync(fixture, host, cenario, SentidoDoMotivo.Favoravel, NotasCorrigidas(redacao));
        await DecisaoDeRecursoSobreNotaDeTeste.ProcessarAsync(host, decisao);
        await CorpoAsync(await PedirAsync(host, cenario, item: HostComCalculoDeTeste.Definitivo.Id), HttpStatusCode.Created);
        ConferirClassificacao(cenario, preliminar, await ParticipacoesAsync(_apoio, cenario), ordem);
        (await RespostasAsync(cenario)).Should().BeEquivalentTo(respostas, o => o.WithStrictOrdering());
        (await _apoio.RevisoesAsync(cenario)).Should().BeEquivalentTo(revisoes);
    }

    private async Task<Cenario> PrepararAsync(int anoPrimeira, int anoSegunda)
    {
        string[] linhas = [ArquivoDoInepSintetico.Linha(Pessoas[0], 1, ["700", "700", "700", "700", "700"]),
            ArquivoDoInepSintetico.Linha(Pessoas[1], 2, ["500", "500", "500", "500", "500"])];
        Cenario cenario = await _apoio.PrepararComNotasAsync(linhas: linhas);
        await _apoio.NoBancoAsync(db => db.RespostasDaInscricao.Where(r => r.InscricaoId == cenario.Inscricoes[0] && r.DadoCodigo == "DATA_NASCIMENTO")
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.ValorData, new DateOnly(anoPrimeira, 1, 1))));
        await _apoio.NoBancoAsync(db => db.RespostasDaInscricao.Where(r => r.InscricaoId == cenario.Inscricoes[1] && r.DadoCodigo == "DATA_NASCIMENTO")
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.ValorData, new DateOnly(anoSegunda, 1, 1))));
        return cenario;
    }

    private static ConfiguracaoPublicada ComDesempate(ConfiguracaoPublicada publicada)
    {
        CriterioDesempate[] criterios = [Criterio(1, new ParametrosDesempateMaiorNotaAreaEnem(["REDACAO"])),
            Criterio(2, new ParametrosDesempateMaiorIdade())];
        AvaliacaoDeclarada avaliacao = new(publicada.Avaliacao.Etapas, criterios, publicada.Avaliacao.Classificacao);
        return new(publicada.Cronograma, avaliacao, publicada.Vagas, publicada.Exigencias, publicada.Coleta,
            publicada.DivulgacaoETaxa, publicada.IdentificadorLegivel)
        { DatasDeReferenciaDosDados = publicada.DatasDeReferenciaDosDados, Nome = publicada.Nome };
    }

    private static CriterioDesempate Criterio(int ordem, ParametrosCriterioDesempate parametros) =>
        CriterioDesempate.Criar(ordem, ReferenciaRegra.De(parametros.RegraCorrespondente().Codigo(), "v1", new string('a', 64)), parametros).Value!;

    private static NotaInformadaNaProposta[] NotasCorrigidas(int redacao)
    {
        decimal notaDasOutrasAreas = redacao == 700 ? 700m : 660m;
        return [.. AreaDoEnem.Todas.Select(area => new NotaInformadaNaProposta(
            ProcessoDoEnemPublicadoDeTeste.Edicao, area, area == "REDACAO" ? redacao : notaDasOutrasAreas, SituacaoDaProvaNoEnem.Presente))];
    }

    private Task<List<RespostaDaInscricaoRecord>> RespostasAsync(Cenario cenario) => _apoio.NoBancoAsync(db => db.RespostasDaInscricao.AsNoTracking()
        .Where(r => cenario.Inscricoes.Values.Contains(r.InscricaoId)).OrderBy(r => r.Id).ToListAsync());

    private static void ConferirClassificacao(Cenario cenario, List<ParticipacaoNoCalculo> preliminar, List<ParticipacaoNoCalculo> todas, int ordem)
    {
        ParticipacaoNoCalculo primeira = preliminar.Single(p => p.InscricaoId == cenario.Inscricoes[0]);
        ParticipacaoNoCalculo segunda = preliminar.Single(p => p.InscricaoId == cenario.Inscricoes[1]);
        primeira.Posicao.Should().Be(1);
        segunda.Posicao.Should().Be(2);
        primeira.NotaFinal.Should().BeGreaterThan(segunda.NotaFinal!.Value);
        ParticipacaoNoCalculo outra = todas.Single(p => p.InscricaoId == primeira.InscricaoId && p.CalculoId != primeira.CalculoId);
        ParticipacaoNoCalculo corrigida = todas.Single(p => p.InscricaoId == segunda.InscricaoId && p.CalculoId != segunda.CalculoId);
        corrigida.NotaFinal.Should().Be(outra.NotaFinal).And.Be(700m);
        corrigida.Posicao.Should().Be(1);
        outra.Posicao.Should().Be(2);
        outra.Desempate.Should().Be(ordem == 1
            ? new CriterioQueDesempatou(1, RegraDeDesempate.MaiorNotaPorAreaDoEnem.Codigo(), "v1", "REDACAO")
            : new CriterioQueDesempatou(2, RegraDeDesempate.MaiorIdade.Codigo(), "v1", null));
    }
}
