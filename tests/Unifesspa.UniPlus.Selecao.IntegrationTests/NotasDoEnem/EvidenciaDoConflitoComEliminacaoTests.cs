namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.LotesDoEnemDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class EvidenciaDoConflitoComEliminacaoTests(CascadingFixture fixture)
{
    [Theory]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(false, false, true)]
    public async Task LerAsync_ConflitoPorCurso_ConsideraEliminacaoEDecisoes(bool semNota, bool decidirPrimeiro, bool pendente)
    {
        Cenario cenario = await new ApoioDaImportacaoDeNotasDeTeste(fixture).NovoCenarioAsync([0], [], comEliminacao: true, eliminacaoPorNota: true);
        Guid envio = await cenario.EnvioAsync();
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        OrigemDoAtoDaBanca origem = (await ProcessoDoEnemPublicadoDeTeste.AtoDaBancaAsync(escopo.ServiceProvider, cenario.Processo.ProcessoId)).Origem;
        LoteDeNotasDoEnem lote = CriarLote(cenario, origem, semNota);
        await new LoteDeNotasDoEnemRepository(contexto, escopo.ServiceProvider.GetRequiredService<Unifesspa.UniPlus.Infrastructure.Core.Cryptography.IUniPlusEncryptionService>(), new RespostasCifradasLidas()).AdicionarAsync(lote);
        await contexto.SaveChangesAsync();
        await ReceberEDecidirAsync(contexto, cenario, lote, envio, origem, decidirPrimeiro);
        EvidenciaDoRetornoDoInep evidencia = await ApurarAsync(escopo.ServiceProvider, contexto, cenario);
        evidencia.Should().Be(pendente ? EvidenciaDoRetornoDoInep.ConflitoPendente(2025) : EvidenciaDoRetornoDoInep.ComResultado(2025));
    }

    private static LoteDeNotasDoEnem CriarLote(Cenario cenario, OrigemDoAtoDaBanca origem, bool semNota)
    {
        Guid inscricao = cenario.Inscricoes[0], primeiro = cenario.Processo.OfertaTecnologicaId, segundo = cenario.Processo.OfertaHumanisticaId;
        ResultadoDoCruzamento cruzamento = new([], [], [new(inscricao, LinhasEmConflito(1, 2))]);
        AvaliacaoApurada[] cursos = [new(inscricao, primeiro, "GERAL", SituacaoDaAvaliacao.EmConflito, null), new(inscricao, segundo, "GERAL", SituacaoDaAvaliacao.EmConflito, null)];
        AvaliacaoDaLinhaEmConflito[] linhas = [.. new[] { 1, 2 }.SelectMany(n => new[] { new AvaliacaoDaLinhaEmConflito(inscricao, n, primeiro, "GERAL", new(semNota ? 20 : 80, 1)), new AvaliacaoDaLinhaEmConflito(inscricao, n, segundo, "GERAL", new(80, 1)) })];
        return LoteDeNotasDoEnem.Registrar(new(cenario.Processo.ProcessoId, cenario.Processo.EtapaDoEnemId, Edicao), new("INEP_ENEM_RETORNO", "v1", Hash, Hash), new("conta-ficticia", null, DateTimeOffset.UtcNow), 2, origem.VersaoConfiguracaoId, cruzamento, new(cursos, linhas));
    }

    private static async Task ReceberEDecidirAsync(UniPlusDbContext contexto, Cenario cenario, LoteDeNotasDoEnem lote, Guid envio, OrigemDoAtoDaBanca origem, bool decidirPrimeiro)
    {
        contexto.RecebimentosDePartesDoEnvio.Add(RecebimentoDeParteDoEnvio.Registrar(envio, 1, lote.Id, new("conta-ficticia", null, DateTimeOffset.UtcNow)));
        Guid ocorrencia = lote.Ocorrencias.Single().Id;
        AvaliacaoDoConflito avaliacao = await contexto.Set<AvaliacaoDoConflito>().FirstAsync(a => a.OcorrenciaId == ocorrencia && a.OfertaCursoId == cenario.Processo.OfertaHumanisticaId);
        RegistrarDecisao(contexto, origem, avaliacao);
        if (decidirPrimeiro)
        {
            AvaliacaoDoConflito primeira = await contexto.Set<AvaliacaoDoConflito>().FirstAsync(a => a.OcorrenciaId == ocorrencia && a.OfertaCursoId == cenario.Processo.OfertaTecnologicaId);
            RegistrarDecisao(contexto, origem, primeira);
        }
        await contexto.SaveChangesAsync();
    }

    private static void RegistrarDecisao(UniPlusDbContext contexto, OrigemDoAtoDaBanca origem, AvaliacaoDoConflito avaliacao) =>
        contexto.Add(DecisaoDoConflitoDoInep.Registrar(avaliacao, origem.VersaoConfiguracaoId, origem.BancaId, TextoSensivelCifrado.Reidratar([1, 2, 3]), new("conta-ficticia", null, DateTimeOffset.UtcNow), null).Value!);

    private static async Task<EvidenciaDoRetornoDoInep> ApurarAsync(IServiceProvider servicos, UniPlusDbContext banco, Cenario cenario)
    {
        int numero = await banco.CertamesDivulgados.Where(c => c.Id == cenario.Processo.ProcessoId).Select(c => c.NumeroVersao).SingleAsync();
        VersaoConfiguracao versao = await banco.VersoesConfiguracao.SingleAsync(v => v.ProcessoSeletivoId == cenario.Processo.ProcessoId && v.NumeroVersao == numero);
        Result<EnvelopeReidratado> configuracao = servicos.GetRequiredService<IRegistroCodecsEnvelope>().Reidratar(versao);
        configuracao.IsSuccess.Should().BeTrue(configuracao.Error?.Message);
        FaseCronograma fase = configuracao.Value!.Configuracao.Cronograma.CronogramaFases.Single(f => f.RegraDeHomologacao is not null);
        ProdutoDaFase produto = fase.Produtos.Single(p => p.AtoCodigo == fase.RegraDeHomologacao!.ResultadoAtoCodigo && p.Papel == PapelDaPublicacaoPrevista.Definitivo);
        OcorrenciaDoItemDoEdital ocorrencia = OcorrenciaDoItemDoEdital.Criar(cenario.Processo.ProcessoId, IdentidadeDoItemDoEdital.DaFase(fase, produto).Chave, 1);
        Result<PropostasDaHomologacao> resultado = await servicos.GetRequiredService<IApuracaoDaHomologacao>().ApurarAsync(ocorrencia, numero, [cenario.Inscricoes[0]], DateTimeOffset.UtcNow);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return resultado.Value!.Propostas.Single().Alternativas.Single().Single().Evidencia;
    }
}
