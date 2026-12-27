namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>Confere o motivo e determina o sentido e o motivo a gravar.</summary>
internal sealed class MotivoDaDecisaoDoRecurso(
    DecisaoContestada contestada, PedidoDeDecisao pedido, MotivosDaDecisao motivos, bool individual, SentidoDoMotivo? votado)
{
    private MotivoDeDecisaoDoProcesso? Escolhido => Aceitos(motivos.DaVersao, contestada)
        .FirstOrDefault(motivo => motivo.MotivoDeDecisaoOrigemId == pedido.MotivoId);

    internal SentidoDoMotivo? Sentido => individual
        ? Escolhido?.Sentido ?? (motivos.ContestaFaltaDeEnvio && pedido.MotivoId is null ? pedido.Sentido : null)
        : votado;

    internal Guid? MotivoId => Escolhido?.MotivoDeDecisaoOrigemId ?? (NegativaAutomatica ? DaFalta().SingleOrDefault()?.MotivoDeDecisaoOrigemId : null);

    private bool NegativaAutomatica => motivos.ContestaFaltaDeEnvio && (pedido.MotivoId is null || pedido.MotivoId == Guid.Empty)
        && Sentido == SentidoDoMotivo.Desfavoravel && (pedido.Sentido is null || pedido.Sentido == SentidoDoMotivo.Desfavoravel);

    internal static IEnumerable<MotivoDeDecisaoDoProcesso> Aceitos(IReadOnlyList<MotivoDeDecisaoDoProcesso> motivos, DecisaoContestada contestada) =>
        motivos.Where(motivo => motivo.Tipo == contestada.TipoDeDecisao && motivo.Lugar == contestada.Lugar && !motivo.EhDaFaltaDeEnvio);

    internal IEnumerable<FieldError> Recusas()
    {
        if (pedido.Sentido is { } sentido && !Enum.IsDefined(sentido))
        { yield return new("sentido", VotacaoDaBancaErrors.SentidoInvalido()); }
        if (pedido.MotivoId is null || pedido.MotivoId == Guid.Empty)
        {
            if (!NegativaAutomatica) { yield return new("motivoId", JulgamentoDeRecursoErrors.MotivoNaoInformado()); }
            else if (DaFalta().Count != 1) { yield return new("motivoId", JulgamentoDeRecursoErrors.MotivoDeFaltaDeEnvioIndisponivel()); }
        }
        else if (Escolhido is not { } escolhido) { yield return RecusaDoMotivo(); }
        else if (RecusaDoEscolhido(escolhido) is { } recusa) { yield return recusa; }
    }

    private FieldError? RecusaDoEscolhido(MotivoDeDecisaoDoProcesso escolhido)
    {
        if (motivos.ContestaFaltaDeEnvio && escolhido.Sentido == SentidoDoMotivo.Desfavoravel)
        { return new("motivoId", JulgamentoDeRecursoErrors.MotivoNaoAceito()); }
        if (pedido.Sentido is { } informado && Enum.IsDefined(informado) && informado != escolhido.Sentido)
        { return new("sentido", JulgamentoDeRecursoErrors.SentidoDivergeDoMotivo()); }
        return !individual && votado is { } apurado && apurado != escolhido.Sentido
            ? new("motivoId", JulgamentoDeRecursoErrors.MotivoIncoerente()) : null;
    }

    private FieldError RecusaDoMotivo() => new("motivoId", motivos.DaVersao.Any(motivo =>
        motivo.MotivoDeDecisaoOrigemId == pedido.MotivoId && motivo.EhDaFaltaDeEnvio)
            ? ParecerDaBancaErrors.MotivoInvalido() : JulgamentoDeRecursoErrors.MotivoNaoAceito());

    private IReadOnlyList<MotivoDeQuemNaoEnviou> DaFalta() => ResultadoDeQuemNaoEnviou.Motivos(motivos.DaVersao, [contestada.Lugar]);
}
