namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

internal static class ApoioDaDecisaoDaHomologacao
{
    internal static async Task RegistrarAsync(UniPlusDbContext contexto, Guid processo, Guid versao, Guid banca, DateTimeOffset instante)
    {
        InscricaoRecord inscricao = ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(processo, instante);
        MotivoDeDecisao motivo = MotivoDeDecisao.Criar(new CamposDoMotivo(TipoMotivoDeDecisao.HomologacaoDasInscricoes.Codigo(),
            $"M{Guid.NewGuid():N}".ToUpperInvariant(), "Motivo fictício", null, SentidoDoMotivo.Desfavoravel)).Value!;
        contexto.AddRange(inscricao, motivo);
        DecisaoDaHomologacaoDaInscricao decisao = DecisaoDaHomologacaoDaInscricao.Registrar(
            OcorrenciaDoItemDoEdital.Criar(processo, "item", 1), inscricao.Id, versao, banca,
            new(ResultadoDaDecisaoDaHomologacao.Indeferida, motivo.Id, null), new("conta-ficticia", null, instante), null).Value!;
        contexto.Add(decisao);
        await contexto.SaveChangesAsync();
    }
}
