namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

public sealed class FonteDaAvaliacaoDaHomologacaoTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task ListarAsync_DecisoesDeFasesECiclos_DevolvePrimeiroInstanteDeCadaFase()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        await using CenarioDeDesignacaoParaAutorizacao outro = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        FonteDaAvaliacaoDaHomologacao fonte = new(cenario.Contexto);
        (await fonte.ListarAsync(cenario.ProcessoId)).Should().BeEmpty();
        await ConferirDecisoesAsync(cenario, outro, fonte);
    }

    private static async Task ConferirDecisoesAsync(CenarioDeDesignacaoParaAutorizacao cenario,
        CenarioDeDesignacaoParaAutorizacao outro, FonteDaAvaliacaoDaHomologacao fonte)
    {
        Guid fase = Guid.NewGuid();
        Guid outraFase = Guid.NewGuid();
        DateTimeOffset inicio = CenarioDeDesignacaoParaAutorizacao.Inicio;
        string item = IdentidadeDoItemDoEdital.DaFase(fase, "RESULTADO", null).Chave;
        string outroItem = IdentidadeDoItemDoEdital.DaFase(outraFase, "RESULTADO", null).Chave;
        DecisaoDaHomologacaoDaInscricao primeira = await RegistrarAsync(cenario, item, 1, inicio, null);
        await RegistrarAsync(cenario, item, 1, inicio.AddHours(3), primeira.Id);
        await RegistrarAsync(cenario, item, 2, inicio.AddHours(2), null);
        await RegistrarAsync(cenario, outroItem, 1, inicio.AddHours(1), null);
        await RegistrarAsync(outro, item, 1, inicio.AddDays(-1), null);

        IReadOnlyList<AvaliacaoIniciadaNoLugar> resultado = await fonte.ListarAsync(cenario.ProcessoId);
        ConferirResultado(resultado, fase, outraFase, inicio);
    }

    private static void ConferirResultado(IReadOnlyList<AvaliacaoIniciadaNoLugar> resultado, Guid fase, Guid outraFase, DateTimeOffset inicio)
    {
        resultado.Should().HaveCount(2);
        resultado.Should().ContainSingle(a => a.Lugar.TipoFaseOrigemId == fase && a.Instante == inicio);
        resultado.Should().ContainSingle(a => a.Lugar.TipoFaseOrigemId == outraFase && a.Instante == inicio.AddHours(1));
    }

    private static async Task<DecisaoDaHomologacaoDaInscricao> RegistrarAsync(CenarioDeDesignacaoParaAutorizacao cenario,
        string item, int ciclo, DateTimeOffset instante, Guid? anterior)
    {
        InscricaoRecord inscricao = cenario.Contexto.ChangeTracker.Entries<InscricaoRecord>().Select(e => e.Entity).FirstOrDefault()
            ?? ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(cenario.ProcessoId, CenarioDeDesignacaoParaAutorizacao.Inicio);
        MotivoDeDecisao motivo = cenario.Contexto.ChangeTracker.Entries<MotivoDeDecisao>().Select(e => e.Entity).FirstOrDefault() ?? MotivoDeDecisao.Criar(new CamposDoMotivo(TipoMotivoDeDecisao.HomologacaoDasInscricoes.Codigo(),
            $"M{Guid.NewGuid():N}".ToUpperInvariant(), "Motivo fictício", null, SentidoDoMotivo.Desfavoravel)).Value!;
        if (cenario.Contexto.Entry(inscricao).State == Microsoft.EntityFrameworkCore.EntityState.Detached)
        {
            cenario.Contexto.AddRange(inscricao, motivo);
        }
        DecisaoDaHomologacaoDaInscricao decisao = DecisaoDaHomologacaoDaInscricao.Registrar(OcorrenciaDoItemDoEdital.Criar(cenario.ProcessoId, item, ciclo),
            inscricao.Id, cenario.VersaoId, cenario.Banca.BancaId, new(ResultadoDaDecisaoDaHomologacao.Deferida, motivo.Id, null),
            new("conta-ficticia", null, instante), anterior).Value!;
        cenario.Contexto.Add(decisao);
        await cenario.Contexto.SaveChangesAsync();
        return decisao;
    }
}
