namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Um motivo favorável do cadastro, com código próprio a cada criação, para a banca decidir o recurso.</summary>
internal static class MotivoFicticioDeTeste
{
    internal static MotivoDeDecisao Novo(TipoMotivoDeDecisao tipo) => MotivoDeDecisao.Criar(new CamposDoMotivo(
        tipo.Codigo(), $"TESTE_{Guid.NewGuid():N}".ToUpperInvariant(), "Motivo fictício", null, SentidoDoMotivo.Favoravel)).ValorEsperado();

    /// <summary>Grava um motivo novo e devolve o identificador dele.</summary>
    internal static async Task<Guid> GravarAsync(UniPlusDbContext contexto, TipoMotivoDeDecisao tipo)
    {
        MotivoDeDecisao motivo = Novo(tipo);
        contexto.Add(motivo);
        await contexto.SaveChangesAsync();
        return motivo.Id;
    }
}
