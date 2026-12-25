namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.PareceresDaClassificacao;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

/// <summary>Um motivo de decisão da classificação, novo no cadastro, para o parecer da banca.</summary>
internal static class MotivoDoParecerDeTeste
{
    internal static async Task<Guid> GravarAsync(UniPlusDbContext contexto, SentidoDoMotivo sentido)
    {
        MotivoDeDecisao motivo = MotivoDeDecisao.Criar(new CamposDoMotivo(TipoMotivoDeDecisao.Classificacao.Codigo(),
            $"PARECER_{Guid.NewGuid():N}".ToUpperInvariant(), "Condições do edital conferidas pela banca", null, sentido)).Value!;
        contexto.MotivosDeDecisao.Add(motivo);
        await contexto.SaveChangesAsync();
        return motivo.Id;
    }
}
