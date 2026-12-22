namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Infrastructure.Readers;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ImportacaoNaVersaoFixadaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private static readonly DateTimeOffset InstanteDaRetificacao = new(2026, 1, 1, 12, 0, 1, TimeSpan.Zero);

    [Fact]
    public async Task Iniciadas_ImportacaoAnteriorARetificacao_UsaVersaoFixadaNoLote()
    {
        (Guid processoId, Guid etapaId, Guid primeira, Guid segunda) = await PublicarComImportacaoAnteriorAsync();
        await using UniPlusDbContext leitura = fixture.CreateDbContext();
        List<VersaoConfiguracao> versoes = await leitura.VersoesConfiguracao.AsNoTracking()
            .Where(v => v.ProcessoSeletivoId == processoId).OrderBy(v => v.NumeroVersao).ToListAsync();
        versoes.Should().HaveCount(2);
        versoes[1].VigenteAPartirDe.Should().Be(InstanteDaRetificacao);
        await ConferirVersoesDoLoteAsync(leitura, processoId, etapaId, segunda, versoes);
        FasesIniciadas iniciadas = await new FasesIniciadasDoProcesso(leitura, new RelogioFixo(InstanteDaRetificacao), [], new ChamadasPublicadasReader(leitura))
            .ObterAsync(processoId, InstanteDaRetificacao);

        iniciadas.Contem(primeira).Should().BeTrue();
        iniciadas.Contem(segunda).Should().BeFalse();
    }

    private static async Task ConferirVersoesDoLoteAsync(
        UniPlusDbContext leitura, Guid processoId, Guid etapaId, Guid segunda, List<VersaoConfiguracao> versoes)
    {
        LoteDeNotasDoEnem lote = await leitura.LotesDeNotasDoEnem.AsNoTracking().SingleAsync(l => l.ProcessoSeletivoId == processoId);
        lote.VersaoConfiguracaoId.Should().Be(versoes[0].Id);
        CertameDivulgado certame = await leitura.CertamesDivulgados.AsNoTracking().SingleAsync(c => c.Id == processoId);
        certame.NumeroVersao.Should().Be(versoes[1].NumeroVersao);
        FaseDaVersaoPublicada faseRetificada = FasesNoEnvelope.Das(versoes[1].ConfiguracaoCongelada).Single();
        faseRetificada.TipoFaseOrigemId.Should().Be(segunda);
        faseRetificada.Etapas.Should().ContainSingle(e => e.Id == etapaId);
    }

    private async Task<(Guid ProcessoId, Guid EtapaId, Guid Primeira, Guid Segunda)> PublicarComImportacaoAnteriorAsync()
    {
        ProcessoSeletivo original = ProcessoSeletivoPublicacaoSeeder.NovoProcessoConforme("PS versao fixada", CenarioDeFasesDoProcessoPublicado.Abertura);
        FaseCronograma primeira = original.CronogramaFases.Single();
        EtapaProcesso etapa = original.Etapas.Single();
        DadosEdital dados;
        await using (UniPlusDbContext db = fixture.CreateDbContext())
        {
            (_, dados) = await PublicacaoDoProcessoDeTeste.PublicarEDivulgarAsync(db, original);
        }

        await new ApoioDaUnidadeDaFaseNaVersaoVigente(fixture).SemearImportacaoDeNotasAsync(original.Id, etapa.Id, InstanteDaRetificacao);
        Guid segunda = await PublicarRetificacaoAsync(original.Id, etapa, dados);
        return (original.Id, etapa.Id, primeira.TipoFaseOrigemId, segunda);
    }

    private async Task<Guid> PublicarRetificacaoAsync(Guid processoId, EtapaProcesso etapa, DadosEdital dados)
    {
        ProcessoSeletivo retificado = ProcessoSeletivoPublicacaoSeeder.NovoProcessoConforme("PS retificado", CenarioDeFasesDoProcessoPublicado.Abertura);
        FaseCronograma segunda = retificado.CronogramaFases.Single();
        retificado.DefinirEtapas([etapa], new([])).IsSuccess.Should().BeTrue();
        await using UniPlusDbContext db = fixture.CreateDbContext();
        await PublicacaoDoProcessoDeTeste.PublicarRetificacaoAsync(db, processoId, retificado, dados);
        return segunda.TipoFaseOrigemId;
    }
}
