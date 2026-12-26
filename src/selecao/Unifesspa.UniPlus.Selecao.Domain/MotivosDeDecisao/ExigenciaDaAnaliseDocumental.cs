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

/// <summary>
/// Confere os motivos de indeferimento da análise documental em cada lugar que possui banca avaliadora e, onde os documentos são de
/// pessoas convocadas em chamada, o motivo de quem não os envia.
/// </summary>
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
        LugarComBanca[] conferidos = [.. Lugares(configuracao, lugares).Where(static l => !l.Lugar.AvaliacaoIniciada && l.DeclaraOTipo)];
        return SemMotivoParaABanca(conferidos, escolhidos).Concat(SemMotivoDeFaltaDeEnvio(conferidos, escolhidos));
    }

    public IReadOnlyList<FaseOuEtapaCitada> PartesRecusadasQueImpedemConhecer(ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        return ConferenciaDasBancas.FasesEEtapasComBancasRecusadas(
            CronogramaDoProcesso.Do(configuracao.Cronograma.CronogramaFases, configuracao.Origem),
            EtapasDoProcesso.Das(configuracao.Avaliacao.Etapas, configuracao.Origem));
    }

    private static IEnumerable<FieldError> SemMotivoParaABanca(
        IEnumerable<LugarComBanca> conferidos, IReadOnlyCollection<MotivoDeDecisaoDoProcesso> escolhidos) =>
        // O motivo de falta de envio é do sistema e não serve para a banca indeferir.
        conferidos.Where(l => !Desfavoraveis(l, escolhidos).Any(static m => !m.EhDaFaltaDeEnvio))
            .Select(static l => Falta(
                $"{l.Lugar.Descricao} tem banca que avalia a análise documental e precisa de ao menos um motivo desfavorável de '{Tipo.Rotulo()}' para justificar o indeferimento. Escolha, nela, um motivo desfavorável desse tipo que não seja o de falta de envio dos documentos."));

    private static IEnumerable<FieldError> SemMotivoDeFaltaDeEnvio(
        IEnumerable<LugarComBanca> conferidos, IReadOnlyCollection<MotivoDeDecisaoDoProcesso> escolhidos) =>
        conferidos.Where(l => l.EmChamadas && !Desfavoraveis(l, escolhidos).Any(static m => m.EhDaFaltaDeEnvio))
            .Select(static l => Falta(
                $"{l.Lugar.Descricao} analisa os documentos de pessoas convocadas em chamada e precisa do motivo de quem não envia os documentos. Escolha, nela, o motivo desfavorável de '{Tipo.Rotulo()}' que é o de falta de envio dos documentos."));

    private static IEnumerable<MotivoDeDecisaoDoProcesso> Desfavoraveis(
        LugarComBanca conferido, IReadOnlyCollection<MotivoDeDecisaoDoProcesso> escolhidos) =>
        escolhidos.Where(m => m.Lugar == conferido.Lugar.Lugar && m.Tipo == Tipo && m.Sentido == SentidoDoMotivo.Desfavoravel);

    private static FieldError Falta(string mensagem) =>
        new(MotivosEscolhidos.CampoDosMotivos, new DomainError(MotivoDeDecisaoErrorCodes.CoberturaInsuficiente, mensagem));

    private static IEnumerable<LugarComBanca> Lugares(ConfiguracaoDeclarada configuracao, LugaresDaDecisao lugares) =>
        DasFases(configuracao, lugares).Concat(DasEtapas(configuracao, lugares));

    private static IEnumerable<LugarComBanca> DasFases(ConfiguracaoDeclarada configuracao, LugaresDaDecisao lugares) =>
        CronogramaDoProcesso.Do(configuracao.Cronograma.CronogramaFases, configuracao.Origem).Fases
            .Select((fase, posicao) => (fase, posicao))
            .Where(static item => item.fase.Bancas.Declaradas.Any(static banca => banca.Tipo.AvaliaODecisao(Tipo)))
            .Select(item => Criar(lugares.DaLinha(item.fase.Id), item.fase.OrganizadaEmChamadas,
                erro => CronogramaDoProcesso.NaFase(item.posicao, TiposDeDecisaoDeclarados.Campo, erro))).OfType<LugarComBanca>();

    private static IEnumerable<LugarComBanca> DasEtapas(ConfiguracaoDeclarada configuracao, LugaresDaDecisao lugares)
    {
        HashSet<string> fasesEmChamadas = CronogramaDoProcesso.Do(configuracao.Cronograma.CronogramaFases, configuracao.Origem).Fases
            .Where(static fase => fase.OrganizadaEmChamadas).Select(static fase => fase.Codigo).ToHashSet(StringComparer.Ordinal);
        return EtapasDoProcesso.Das(configuracao.Avaliacao.Etapas, configuracao.Origem).Etapas
            .Select((etapa, posicao) => (etapa, posicao))
            .Where(static item => item.etapa.Bancas.Declaradas.Any(static banca => banca.Tipo.AvaliaODecisao(Tipo)))
            .Select(item => Criar(lugares.DaLinha(item.etapa.Id), item.etapa.FaseCodigo is { } fase && fasesEmChamadas.Contains(fase),
                erro => EtapasDoProcesso.NaEtapa(item.posicao, TiposDeDecisaoDeclarados.Campo, erro))).OfType<LugarComBanca>();
    }

    private static LugarComBanca? Criar(LugarNoProcesso? lugar, bool emChamadas, Func<DomainError, FieldError> noCampo) =>
        lugar is null ? null : new(lugar, emChamadas, noCampo);

    private sealed record LugarComBanca(LugarNoProcesso Lugar, bool EmChamadas, Func<DomainError, FieldError> NoCampo)
    {
        public bool DeclaraOTipo => Lugar.Declara(Tipo);
    }
}
