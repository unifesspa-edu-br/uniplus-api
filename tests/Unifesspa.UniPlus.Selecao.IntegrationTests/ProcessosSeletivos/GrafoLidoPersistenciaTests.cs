namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

public sealed class GrafoLidoPersistenciaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Persistir_AssinantesDaFase_PreservaOrdemOuNulo(bool comAssinantes)
    {
        string[]? codigos = comAssinantes ? ["conta-ficticia-b", "conta-ficticia-a", "conta-ficticia-b"] : null;
        ProcessoSeletivo processo = EnvelopeDeReferencia.ProcessoDeReferencia(assinantes: codigos);
        await GravarAsync(processo);
        await using UniPlusDbContext db = fixture.CreateDbContext();
        string[]? gravados = await db.Database.SqlQuery<string[]?>(
            $"SELECT assinantes AS \"Value\" FROM selecao.fases_cronograma WHERE processo_seletivo_id = {processo.Id}")
            .SingleAsync();
        gravados.Should().BeEquivalentTo(codigos, opcoes => opcoes.WithStrictOrdering());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Reidratar_AssinantesDaFase_PreservaSequenciaOuNulo(bool comAssinantes)
    {
        string[]? codigos = comAssinantes ? ["conta-ficticia-b", "conta-ficticia-a", "conta-ficticia-b"] : null;
        ProcessoSeletivo processo = EnvelopeDeReferencia.ProcessoDeReferencia(assinantes: codigos);
        await GravarAsync(processo);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        FaseCronograma fase = await contexto.Set<FaseCronograma>().SingleAsync(f => f.ProcessoSeletivoId == processo.Id);
        object? assinantes = contexto.Entry(fase).Property("_codigosDosAssinantes").CurrentValue;
        ((List<string>?)assinantes).Should().BeEquivalentTo(codigos, opcoes => opcoes.WithStrictOrdering());
    }

    [Fact]
    public async Task Persistir_GrafoInteiroLido_ConservaVinculosEBytes()
    {
        ProcessoSeletivo origem = ExemploDeProcessoSeletivoProcessoRico.ProcessoRico(1);
        SnapshotCanonico congelado = ExemploDeProcessoSeletivo.Canonicalizador.Canonicalizar(ExemploDeProcessoSeletivoEntrada.Entrada(origem));
        VersaoConfiguracao versao = ExemploDeProcessoSeletivoEntrada.VersaoDeAbertura(origem, congelado.Bytes);
        EnvelopeReidratado lido = ApoioDoEnvelopeCodec.Reidratado(versao);
        ProcessoSeletivo candidata = ProcessoDoGrafoLidoDeTeste.Criar(origem, lido.Configuracao);
        await GravarAsync(candidata);
        await using UniPlusDbContext db = fixture.CreateDbContext();
        ProcessoSeletivo relido = (await ProcessoSeletivoRepositoryDeTeste.Criar(db)
            .ObterComConfiguracaoAsync(candidata.Id, CancellationToken.None))!;
        relido.Id.Should().NotBe(origem.Id);
        ConferirVinculos(relido, origem);
        ConferirEtapa(relido.Etapas.Single(e => e.Nome == "Prova Objetiva"), origem.Etapas.Single(e => e.Nome == "Prova Objetiva"));
        FidelidadeDoEnvelopeDeTeste.Recodificar(relido, lido).Bytes.Should().Equal(congelado.Bytes);
    }

    private async Task GravarAsync(ProcessoSeletivo processo)
    {
        await using UniPlusDbContext db = fixture.CreateDbContext();
        db.Add(processo);
        await db.SaveChangesAsync();
    }

    private static void ConferirVinculos(ProcessoSeletivo relido, ProcessoSeletivo origem)
    {
        relido.Etapas.Select(e => e.Id).Should().BeEquivalentTo(origem.Etapas.Select(e => e.Id));
        relido.Etapas.Should().OnlyContain(e => e.ProcessoSeletivoId == relido.Id);
        relido.CronogramaFases.Select(f => f.Id).Should().BeEquivalentTo(origem.CronogramaFases.Select(f => f.Id));
        relido.DistribuicaoVagas.Should().HaveCount(origem.DistribuicaoVagas.Count);
        relido.DistribuicaoVagas.Should().OnlyContain(d => d.ProcessoSeletivoId == relido.Id);
        relido.DistribuicaoVagas.SelectMany(d => d.Modalidades).Should().OnlyContain(m =>
            relido.DistribuicaoVagas.Any(d => d.Id == m.ConfiguracaoDistribuicaoVagasId));
        ConferirOutrosVinculos(relido);
        ConferirQuantidades(relido, origem);
        relido.UnidadeAdministradoraOrigemId.Should().Be(origem.UnidadeAdministradoraOrigemId);
        relido.Identidade.UnidadeAdministradora!.Sigla.Should().Be(origem.Identidade.UnidadeAdministradora!.Sigla);
    }

    private static void ConferirOutrosVinculos(ProcessoSeletivo processo)
    {
        processo.CriteriosDesempate.Should().OnlyContain(c => c.ProcessoSeletivoId == processo.Id);
        processo.AtendimentoEspecializado!.ProcessoSeletivoId.Should().Be(processo.Id);
        processo.Fada!.ProcessoSeletivoId.Should().Be(processo.Id);
        processo.Classificacao!.ProcessoSeletivoId.Should().Be(processo.Id);
        processo.Classificacao.RegrasEliminacao.Should().OnlyContain(r => r.ConfiguracaoClassificacaoId == processo.Classificacao.Id);
        processo.AtendimentoEspecializado.Condicoes.Should().OnlyContain(c => c.AtendimentoEspecializadoId == processo.AtendimentoEspecializado.Id);
    }

    private static void ConferirQuantidades(ProcessoSeletivo processo, ProcessoSeletivo origem)
    {
        processo.Etapas.Should().HaveCount(4);
        processo.DistribuicaoVagas.Should().HaveCount(2);
        processo.CriteriosDesempate.Should().HaveCount(origem.CriteriosDesempate.Count).And.NotBeEmpty();
        processo.Classificacao!.RegrasEliminacao.Should().HaveCount(origem.Classificacao!.RegrasEliminacao.Count).And.NotBeEmpty();
        processo.AtendimentoEspecializado!.Condicoes.Should().HaveCount(2);
        processo.AtendimentoEspecializado.TiposDeficiencia.Should().HaveCount(2);
        processo.Fada!.Fator.Should().Be(1.2000m);
    }

    private static void ConferirFilhasPresentes(EtapaProcesso etapa)
    {
        etapa.ItensDeAvaliacao.Should().NotBeEmpty();
        etapa.Produtos.Should().NotBeEmpty();
        etapa.Bancas.Should().NotBeEmpty();
        etapa.Recursos.Should().NotBeEmpty();
    }

    private static void ConferirEtapa(EtapaProcesso relida, EtapaProcesso origem)
    {
        ConferirFilhasPresentes(relida);
        (relida.Inicio, relida.Fim).Should().Be((origem.Inicio, origem.Fim));
        relida.ItensDeAvaliacao.Select(i => (i.Id, i.Rotulo, i.PontuacaoMaxima))
            .Should().BeEquivalentTo(origem.ItensDeAvaliacao.Select(i => (i.Id, HashCanonicalComputer.NormalizeNfc(i.Rotulo), i.PontuacaoMaxima)));
        relida.Produtos.Select(p => (p.Id, p.AtoCodigo, p.Papel)).Should().BeEquivalentTo(
            origem.Produtos.Select(p => (p.Id, HashCanonicalComputer.NormalizeNfc(p.AtoCodigo), p.Papel)));
        relida.Bancas.Select(b => (b.Id, b.Tipo)).Should().BeEquivalentTo(origem.Bancas.Select(b => (b.Id, b.Tipo)),
            "a banca relida guarda a mesma cópia do tipo que foi gravada");
        relida.Recursos.Select(r => (r.Regra.Codigo, r.Parametros.PrazoDeInterposicao.Valor, r.ProdutoAncoraId)).Should().BeEquivalentTo(
            origem.Recursos.Select(r => (r.Regra.Codigo, r.Parametros.PrazoDeInterposicao.Valor, r.ProdutoAncoraId)));
    }
}
