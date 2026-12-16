namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;

/// <summary>Escolhe um motivo desfavorável nos lugares que declaram a análise documental e têm banca avaliadora.</summary>
internal static class MotivosDaAnaliseDocumentalDeTeste
{
    public static IEnumerable<MotivoEscolhidoComOrigem> Escolha(ProcessoSeletivo processo)
    {
        ArgumentNullException.ThrowIfNull(processo);
        return Lugares(processo).Select(lugar => Escolher(processo, lugar));
    }

    private static IEnumerable<LugarDaDecisao> Lugares(ProcessoSeletivo processo) =>
    [
        .. processo.CronogramaFases.Where(static fase => fase.TiposDeDecisao.Contains(TipoMotivoDeDecisao.AnaliseDocumental)
            && fase.BancasRequeridas.Any(static banca => banca.Tipo.AvaliaODecisao(TipoMotivoDeDecisao.AnaliseDocumental)))
            .Select(static fase => LugarDaDecisao.DaFase(fase.TipoFaseOrigemId)),
        .. processo.Etapas.Where(static etapa => etapa.TiposDeDecisao.Contains(TipoMotivoDeDecisao.AnaliseDocumental)
            && etapa.Bancas.Any(static banca => banca.Tipo.AvaliaODecisao(TipoMotivoDeDecisao.AnaliseDocumental)))
            .Select(static etapa => LugarDaDecisao.DaEtapa(etapa.Id)),
    ];

    private static MotivoEscolhidoComOrigem Escolher(ProcessoSeletivo processo, LugarDaDecisao lugar)
    {
        MotivoDeDecisao origem = MotivoDeDecisao.Criar(new CamposDoMotivo(
            TipoMotivoDeDecisao.AnaliseDocumental.Codigo(), "DOCUMENTACAO_INSUFICIENTE", "Documentação insuficiente", null, SentidoDoMotivo.Desfavoravel)).Value!;
        MotivoDeDecisaoDoProcesso escolhido = EscolhaDosMotivos.Incluir(new InclusaoDeMotivo(processo, lugar, [], origem)).Value!;
        return new(escolhido, origem);
    }
}
