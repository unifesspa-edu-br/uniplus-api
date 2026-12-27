namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

[Trait("Category", "Integration")]
public sealed class LeituraDasNotasDeRecursoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Fact]
    public async Task ListarVigentes_DecisaoSemImportacao_RetornaNotaDaEdicao()
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);
        Guid etapa = Guid.NewGuid();
        Guid inscricao = cenario.Identificadores["inscricao"];
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        Guid decisao = await contexto.Set<DecisaoDeRecurso>().Where(d => d.JulgamentoId == cenario.Identificadores["julgamento"])
            .Select(d => d.Id).SingleAsync();
        contexto.Set<LancamentoDeNota>().Add(LancamentoDeNota.RegistrarPorDecisaoDeRecurso(
            decisao, "2025", inscricao, etapa, AreaDoEnem.Todas[0], 700m, SituacaoDaProvaNoEnem.Presente));
        await contexto.SaveChangesAsync();
        IReadOnlyList<LancamentoVigente> notas = await new LancamentosDeNotaReader(contexto).ListarVigentesAsync(etapa, [inscricao]);
        notas.Should().ContainSingle().Which.Should().Match<LancamentoVigente>(n => n.Nota == 700m && n.EdicaoCodigo == "2025" && n.LoteId == null);
    }

    [Fact]
    public async Task ListarVigentes_DuasDecisoes_RetornaMaiorNota()
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);
        await cenario.IncluirAsync("decisoes_de_recurso");
        Guid etapa = Guid.NewGuid();
        Guid inscricao = cenario.Identificadores["inscricao"];
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        Guid[] julgamentos = [cenario.Identificadores["julgamento"], cenario.Identificadores["seguinte"]];
        List<Guid> decisoes = await contexto.Set<DecisaoDeRecurso>().Where(d => julgamentos.Contains(d.JulgamentoId)).Select(d => d.Id).ToListAsync();
        contexto.Set<LancamentoDeNota>().Add(LancamentoDeNota.RegistrarPorDecisaoDeRecurso(
            decisoes[0], "2025", inscricao, etapa, AreaDoEnem.Todas[0], 700m, SituacaoDaProvaNoEnem.Presente));
        contexto.Set<LancamentoDeNota>().Add(LancamentoDeNota.RegistrarPorDecisaoDeRecurso(
            decisoes[1], "2025", inscricao, etapa, AreaDoEnem.Todas[0], 800m, SituacaoDaProvaNoEnem.Presente));
        await contexto.SaveChangesAsync();
        IReadOnlyList<LancamentoVigente> notas = await new LancamentosDeNotaReader(contexto).ListarVigentesAsync(etapa, [inscricao]);
        notas.Should().ContainSingle().Which.Nota.Should().Be(800m);
    }

    [Fact]
    public async Task ListarAsync_DuasDecisoesParaMesmaOferta_RetornaAvaliacaoGravadaPorUltimo()
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);
        await cenario.IncluirAsync("decisoes_de_recurso");
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        Guid inscricao = cenario.Identificadores["inscricao"];
        Guid oferta = (await contexto.Set<InscricaoRecord>().SingleAsync(i => i.Id == inscricao)).OfertaCursoId ?? throw new InvalidOperationException();
        await AcrescentarEdicaoAsync(contexto, inscricao);
        Guid etapa = Guid.NewGuid();
        await GravarAvaliacaoAsync(contexto, await DecisaoAsync(contexto, cenario.Identificadores["julgamento"]), inscricao, etapa, oferta, 800m);
        await GravarAvaliacaoAsync(contexto, await DecisaoAsync(contexto, cenario.Identificadores["seguinte"]), inscricao, etapa, oferta, 700m);
        AvaliacaoVigente lida = (await new AvaliacoesDaEtapaReader(contexto).ListarAsync(etapa, [inscricao])).Apuradas.Should().ContainSingle().Which;
        lida.VeioDeRecurso.Should().BeTrue();
        lida.Areas.Should().OnlyContain(a => a.Nota == 700m);
    }

    private static async Task AcrescentarEdicaoAsync(UniPlusDbContext contexto, Guid inscricao)
    {
        Guid preenchimento = await contexto.Set<RespostaDaInscricaoRecord>().Where(r => r.InscricaoId == inscricao).Select(r => r.PreenchimentoId).FirstAsync();
        contexto.Set<RespostaDaInscricaoRecord>().Add(new RespostaDaInscricaoRecord
        {
            Id = Guid.NewGuid(),
            InscricaoId = inscricao,
            PreenchimentoId = preenchimento,
            DadoCodigo = EdicaoDoEnem.Dado,
            Origem = OrigemDaResposta.Informada,
            Tipo = TipoDoValorDeResposta.Opcao,
            ValorCodigo = "2025",
        });
        await contexto.SaveChangesAsync();
    }

    private static Task<Guid> DecisaoAsync(UniPlusDbContext contexto, Guid julgamento) =>
        contexto.Set<DecisaoDeRecurso>().Where(d => d.JulgamentoId == julgamento).Select(d => d.Id).SingleAsync();

    private static async Task GravarAvaliacaoAsync(UniPlusDbContext contexto, Guid decisao, Guid inscricao, Guid etapa, Guid oferta, decimal nota)
    {
        AreaDaAvaliacao[] areas = [.. AreaDoEnem.Todas.Select(a => new AreaDaAvaliacao(a, nota, SituacaoDaProvaNoEnem.Presente))];
        PesoDaArea[] pesos = [.. AreaDoEnem.Todas.Select(a => new PesoDaArea(a, 1m))];
        ResultadoDaReapuracaoDoEnem resultado = ReapuracaoDaNotaDoEnem.Apurar(null, null, areas, pesos, false);
        contexto.Set<AvaliacaoDaEtapa>().Add(AvaliacaoDaEtapa.RegistrarPorDecisaoDeRecurso(decisao, "2025", inscricao, etapa, oferta, "GRUPO", resultado));
        await contexto.SaveChangesAsync();
    }
}
