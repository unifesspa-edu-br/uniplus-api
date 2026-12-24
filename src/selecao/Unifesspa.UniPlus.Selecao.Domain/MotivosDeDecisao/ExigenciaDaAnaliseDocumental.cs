namespace Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Confere os motivos de indeferimento da análise documental em cada lugar que possui banca avaliadora.</summary>
public sealed class ExigenciaDaAnaliseDocumental : IExigenciaDeMotivos
{
    private const TipoMotivoDeDecisao Tipo = TipoMotivoDeDecisao.AnaliseDocumental;

    public IEnumerable<FieldError> TiposNaoDeclarados(ConfiguracaoDeclarada configuracao, LugaresDaDecisao lugares)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(lugares);
        return Lugares(configuracao, lugares).Where(static l => !l.Lugar.AvaliacaoIniciada && !l.DeclaraOTipo && !l.Lugar.TiposDeDecisaoComParteRecusada)
            .Select(static l => l.NoCampo(new DomainError(MotivoDeDecisaoErrorCodes.TipoDeDecisaoNaoDeclarado,
                $"{l.Lugar.Descricao} tem banca que avalia a análise documental, mas não declara o tipo de decisão '{Tipo.Rotulo()}'. Declare esse tipo para poder escolher os motivos de indeferimento.")));
    }

    public IEnumerable<FieldError> FaltasDeCobertura(ConfiguracaoDeclarada configuracao, LugaresDaDecisao lugares, IReadOnlyCollection<MotivoDeDecisaoDoProcesso> escolhidos)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(lugares);
        ArgumentNullException.ThrowIfNull(escolhidos);
        return Lugares(configuracao, lugares).Where(l => !l.Lugar.AvaliacaoIniciada && l.DeclaraOTipo && !escolhidos.Any(m =>
            m.Lugar == l.Lugar.Lugar && m.Tipo == Tipo && m.Sentido == SentidoDoMotivo.Desfavoravel
            // O motivo com subclassificação tem uso próprio e não serve para a banca indeferir.
            && m.Subclassificacao is null))
            .Select(static l => new FieldError(MotivosEscolhidos.CampoDosMotivos, new DomainError(MotivoDeDecisaoErrorCodes.CoberturaInsuficiente,
                $"{l.Lugar.Descricao} tem banca que avalia a análise documental e precisa de ao menos um motivo desfavorável de '{Tipo.Rotulo()}' para justificar o indeferimento. Escolha, nela, um motivo desfavorável desse tipo que não seja o de falta de envio dos documentos.")));
    }

    public IReadOnlyList<FaseOuEtapaCitada> PartesRecusadasQueImpedemConhecer(ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        return ConferenciaDasBancas.FasesEEtapasComBancasRecusadas(
            CronogramaDoProcesso.Do(configuracao.Cronograma.CronogramaFases, configuracao.Origem),
            EtapasDoProcesso.Das(configuracao.Avaliacao.Etapas, configuracao.Origem));
    }

    private static IEnumerable<LugarComBanca> Lugares(ConfiguracaoDeclarada configuracao, LugaresDaDecisao lugares) =>
        DasFases(configuracao, lugares).Concat(DasEtapas(configuracao, lugares));

    private static IEnumerable<LugarComBanca> DasFases(ConfiguracaoDeclarada configuracao, LugaresDaDecisao lugares) =>
        CronogramaDoProcesso.Do(configuracao.Cronograma.CronogramaFases, configuracao.Origem).Fases
            .Select((fase, posicao) => (fase, posicao))
            .Where(static item => item.fase.Bancas.Declaradas.Any(static banca => banca.Tipo.AvaliaODecisao(Tipo)))
            .Select(item => Criar(lugares.DaLinha(item.fase.Id), erro => CronogramaDoProcesso.NaFase(item.posicao, TiposDeDecisaoDeclarados.Campo, erro))).OfType<LugarComBanca>();

    private static IEnumerable<LugarComBanca> DasEtapas(ConfiguracaoDeclarada configuracao, LugaresDaDecisao lugares) =>
        EtapasDoProcesso.Das(configuracao.Avaliacao.Etapas, configuracao.Origem).Etapas
            .Select((etapa, posicao) => (etapa, posicao))
            .Where(static item => item.etapa.Bancas.Declaradas.Any(static banca => banca.Tipo.AvaliaODecisao(Tipo)))
            .Select(item => Criar(lugares.DaLinha(item.etapa.Id), erro => EtapasDoProcesso.NaEtapa(item.posicao, TiposDeDecisaoDeclarados.Campo, erro))).OfType<LugarComBanca>();

    private static LugarComBanca? Criar(LugarNoProcesso? lugar, Func<DomainError, FieldError> noCampo) =>
        lugar is null ? null : new(lugar, noCampo);

    private sealed record LugarComBanca(LugarNoProcesso Lugar, Func<DomainError, FieldError> NoCampo)
    {
        public bool DeclaraOTipo => Lugar.Declara(Tipo);
    }
}
