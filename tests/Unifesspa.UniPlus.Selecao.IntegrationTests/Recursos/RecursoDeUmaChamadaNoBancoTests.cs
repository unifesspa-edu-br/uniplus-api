namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O recurso contra o resultado de uma chamada, com a convocação lida do banco e o edital gravado e lido como em produção: a banca
/// e a versão guardadas são as da chamada, mesmo depois de o processo ser retificado.
/// </summary>
[Trait("Category", "Integration")]
public sealed class RecursoDeUmaChamadaNoBancoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    private readonly CenarioDeRetificacaoPersistida _editais = new(fixture.CreateDbContext);

    [Fact(DisplayName = "O julgamento do recurso de uma chamada grava a banca e a versão da chamada, e não a versão da retificação")]
    public async Task RecursoDaChamada_GravaABancaEAVersaoDaChamada()
    {
        (ProcessoSeletivo processo, VersaoConfiguracao abertura, CenarioDoRecursoGravado cenario) =
            await PublicarAsync(nameof(RecursoDaChamada_GravaABancaEAVersaoDaChamada));
        Guid chamada = await ConvocarAsync(processo, abertura, cenario.Inscricao.Id);
        await _editais.RetificarAsync(processo.Id);

        JulgamentoDeRecurso julgamento = await RecorrerAsync(cenario, processo, chamada);

        julgamento.Encaminhamentos.Select(static encaminhamento => (encaminhamento.BancaId, encaminhamento.VersaoRegenteId))
            .Should().Equal((BancaDeRecursos(abertura), abertura.Id));
    }

    [Fact(DisplayName = "O julgamento sem convocação na chamada do recurso fica gravado, aguardando banca")]
    public async Task SemConvocacaoNaChamada_JulgamentoFicaGravadoSemBanca()
    {
        (ProcessoSeletivo processo, _, CenarioDoRecursoGravado cenario) =
            await PublicarAsync(nameof(SemConvocacaoNaChamada_JulgamentoFicaGravadoSemBanca));

        JulgamentoDeRecurso julgamento = await RecorrerAsync(cenario, processo, Guid.CreateVersion7());

        julgamento.Encaminhamentos.Should().BeEmpty();
    }

    private async Task<(ProcessoSeletivo Processo, VersaoConfiguracao Abertura, CenarioDoRecursoGravado Cenario)> PublicarAsync(string nome)
    {
        ProcessoSeletivo processo = ProcessoComBancaParaTodasAsModalidades.Novo(nome);
        VersaoConfiguracao abertura = await _editais.PublicarEPersistirAsync(processo);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        Guid documento = await contexto.DocumentosAPublicar.Where(confirmado => confirmado.ProcessoSeletivoId == processo.Id)
            .Select(static confirmado => confirmado.Id).FirstAsync();
        CenarioDoRecursoGravado cenario = await CenarioDoRecursoGravado.NoProcessoAsync(
            fixture, new() { Processo = processo.Id, Versao = abertura.Id, Documento = documento }, PersonasDeTeste.FernandaDrumond);

        return (processo, abertura, cenario);
    }

    private async Task<Guid> ConvocarAsync(ProcessoSeletivo processo, VersaoConfiguracao versao, Guid inscricaoId)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        Chamada chamada = ProcessoComHabilitacaoDeTeste.NovaChamada(
            processo.Id, versao.Id, processo.CronogramaFases.Single().Chave.Valor, numero: 1);
        await ProcessoComHabilitacaoDeTeste.GravarChamadaAsync(
            contexto, chamada, static () => ProcessoComHabilitacaoDeTeste.Grupo(Guid.CreateVersion7(), "AC"), [inscricaoId]);

        return chamada.Id;
    }

    /// <summary>Apresenta o recurso contra o resultado da chamada, entrega a mensagem ao consumidor e devolve o julgamento gravado.</summary>
    private async Task<JulgamentoDeRecurso> RecorrerAsync(CenarioDoRecursoGravado cenario, ProcessoSeletivo processo, Guid chamada)
    {
        DecisaoContestada daChamada = DecisaoContestada.Criar(
            LugarDaDecisao.DaFase(processo.CronogramaFases.Single().TipoFaseOrigemId), TipoMotivoDeDecisao.Classificacao, alvo: null, chamada);
        RecursoApresentado recurso = await cenario.GravarAsync(CenarioDoRecursoGravado.Envio(CenarioDoRecursoGravado.Texto, daChamada));
        await ConsumoDoRecursoApresentado.ConsumirEConfirmarAsync(fixture, recurso, new EnvelopeCodec());

        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        return await contexto.JulgamentosDeRecurso.AsNoTracking().Include(static aberto => aberto.Encaminhamentos)
            .SingleAsync(aberto => aberto.InscricaoId == recurso.InscricaoId);
    }

    private static Guid BancaDeRecursos(VersaoConfiguracao versao) => new EnvelopeCodec().Reidratar(versao).ValorEsperado().Configuracao
        .Cronograma.CronogramaFases.SelectMany(static fase => fase.BancasRequeridas)
        .Single(static banca => banca.Tipo.Codigo == TipoDeBanca.AnaliseDeRecursos).Id;
}
