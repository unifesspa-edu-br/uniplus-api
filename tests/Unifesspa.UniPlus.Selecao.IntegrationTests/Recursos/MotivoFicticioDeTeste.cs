namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Um motivo do cadastro, favorável se o teste não disser outro, com código próprio a cada criação, para a banca decidir o recurso.</summary>
internal static class MotivoFicticioDeTeste
{
    internal static MotivoDeDecisao Novo(TipoMotivoDeDecisao tipo, SentidoDoMotivo sentido = SentidoDoMotivo.Favoravel) =>
        MotivoDeDecisao.Criar(new CamposDoMotivo(
            tipo.Codigo(), $"TESTE_{Guid.NewGuid():N}".ToUpperInvariant(), "Motivo fictício", null, sentido)).ValorEsperado();

    /// <summary>Grava um motivo novo e devolve o identificador dele.</summary>
    internal static async Task<Guid> GravarAsync(UniPlusDbContext contexto, TipoMotivoDeDecisao tipo)
    {
        MotivoDeDecisao motivo = Novo(tipo);
        contexto.Add(motivo);
        await contexto.SaveChangesAsync();
        return motivo.Id;
    }

    /// <summary>O motivo como o processo o escolheria no rascunho, para a fase que tomou a decisão contestada.</summary>
    internal static MotivoDeDecisaoDoProcesso EscolhidoPara(JulgamentoDeRecurso julgamento, MotivoDeDecisao motivo)
    {
        LugarDaDecisao lugar = julgamento.Contestada.Lugar;
        ProcessoSeletivo rascunho = ProcessosQueCitamCadastroReaderTests.NovoProcesso($"ps-{Guid.NewGuid():N}");
        rascunho.DefinirCronogramaFases([Fase(lugar.TipoFaseOrigemId!.Value)], [], new([])).IsSuccess.Should().BeTrue();
        Result<MotivoDeDecisaoDoProcesso> escolha = EscolhaDosMotivos.Incluir(new(rascunho, lugar, [], motivo));
        escolha.IsSuccess.Should().BeTrue();
        return escolha.Value!.ParaOProcesso(julgamento.ProcessoSeletivoId);
    }

    private static FaseCronograma Fase(Guid tipo) => FaseCronograma.Criar(
        ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(tipo, "ANALISE_DOCUMENTAL", OrigemDataFase.NaExecucao, false, false, true, false),
        new DecisoesDeCronogramaDaFase(1, null, null, new UnidadeResponsavelSnapshot(Guid.NewGuid(), "CEPS", "CEPS", "Centro")),
        new PublicacoesDaFase([], null), []).Value!;
}
