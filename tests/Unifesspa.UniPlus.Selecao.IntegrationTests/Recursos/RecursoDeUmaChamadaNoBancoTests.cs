namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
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
/// O recurso contra o resultado de uma chamada, com as convocações lidas do banco: sem a convocação da pessoa, ele fica gravado e
/// aguarda banca.
/// </summary>
[Trait("Category", "Integration")]
public sealed class RecursoDeUmaChamadaNoBancoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    private readonly CenarioDeRetificacaoPersistida _editais = new(fixture.CreateDbContext);

    [Fact(DisplayName = "O julgamento sem convocação na chamada do recurso fica gravado, aguardando banca")]
    public async Task SemConvocacaoNaChamada_JulgamentoFicaGravadoSemBanca()
    {
        (ProcessoSeletivo processo, CenarioDoRecursoGravado cenario) =
            await PublicarAsync(nameof(SemConvocacaoNaChamada_JulgamentoFicaGravadoSemBanca));

        JulgamentoDeRecurso julgamento = await RecorrerAsync(cenario, processo, Guid.CreateVersion7());

        julgamento.Encaminhamentos.Should().BeEmpty();
    }

    private async Task<(ProcessoSeletivo Processo, CenarioDoRecursoGravado Cenario)> PublicarAsync(string nome)
    {
        ProcessoSeletivo processo = ProcessoComBancaParaTodasAsModalidades.Novo(nome);
        VersaoConfiguracao abertura = await _editais.PublicarEPersistirAsync(processo);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        Guid documento = await contexto.DocumentosAPublicar.Where(confirmado => confirmado.ProcessoSeletivoId == processo.Id)
            .Select(static confirmado => confirmado.Id).FirstAsync();
        CenarioDoRecursoGravado cenario = await CenarioDoRecursoGravado.NoProcessoAsync(
            fixture, new() { Processo = processo.Id, Versao = abertura.Id, Documento = documento }, PersonasDeTeste.FernandaDrumond);

        return (processo, cenario);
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
}
