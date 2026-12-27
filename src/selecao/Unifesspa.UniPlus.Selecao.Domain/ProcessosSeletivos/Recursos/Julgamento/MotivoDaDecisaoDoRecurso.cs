namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>Confere o motivo e determina o sentido e o motivo a gravar.</summary>
internal sealed record MotivoDaDecisaoDoRecurso(
    DecisaoContestada Contestada, PedidoDeDecisao Pedido, MotivosDaDecisao Motivos, bool Individual, SentidoDoMotivo? Votado)
{
    private MotivoDeDecisaoDoProcesso? Escolhido => Aceitos(Motivos.DaVersao, Contestada)
        .FirstOrDefault(motivo => motivo.MotivoDeDecisaoOrigemId == Pedido.MotivoId);

    internal SentidoDoMotivo? Sentido => Individual
        ? Escolhido?.Sentido ?? (Motivos.ContestaFaltaDeEnvio && Pedido.MotivoId is null ? Pedido.Sentido : null)
        : Votado;

    internal Guid? MotivoId => Escolhido?.MotivoDeDecisaoOrigemId ?? (NegativaAutomatica ? DaFalta().SingleOrDefault()?.MotivoDeDecisaoOrigemId : null);

    private bool NegativaAutomatica => Motivos.ContestaFaltaDeEnvio && (Pedido.MotivoId is null || Pedido.MotivoId == Guid.Empty)
        && Sentido == SentidoDoMotivo.Desfavoravel && Pedido.Sentido == SentidoDoMotivo.Desfavoravel;

    internal static IEnumerable<MotivoDeDecisaoDoProcesso> Aceitos(IReadOnlyList<MotivoDeDecisaoDoProcesso> motivos, DecisaoContestada contestada) =>
        motivos.Where(motivo => motivo.Tipo == contestada.TipoDeDecisao && motivo.Lugar == contestada.Lugar && !motivo.EhDaFaltaDeEnvio);

    internal IEnumerable<FieldError> Recusas()
    {
        if (Pedido.Sentido is { } sentido && !Enum.IsDefined(sentido))
        { yield return new("sentido", VotacaoDaBancaErrors.SentidoInvalido()); }
        if (Pedido.MotivoId is null || Pedido.MotivoId == Guid.Empty)
        {
            if (!NegativaAutomatica) { yield return new("motivoId", JulgamentoDeRecursoErrors.MotivoNaoInformado()); }
            else if (DaFalta().Count != 1) { yield return new("motivoId", JulgamentoDeRecursoErrors.MotivoDeFaltaDeEnvioIndisponivel()); }
        }
        else if (Escolhido is not { } escolhido) { yield return RecusaDoMotivo(); }
        else if (RecusaDoEscolhido(escolhido) is { } recusa) { yield return recusa; }
    }

    private FieldError? RecusaDoEscolhido(MotivoDeDecisaoDoProcesso escolhido)
    {
        if (Motivos.ContestaFaltaDeEnvio && escolhido.Sentido == SentidoDoMotivo.Desfavoravel)
        { return new("motivoId", JulgamentoDeRecursoErrors.MotivoNaoAceito()); }
        if (Pedido.Sentido is { } informado && Enum.IsDefined(informado) && informado != escolhido.Sentido)
        { return new("sentido", JulgamentoDeRecursoErrors.SentidoDivergeDoMotivo()); }
        return !Individual && Votado is { } apurado && apurado != escolhido.Sentido
            ? new("motivoId", JulgamentoDeRecursoErrors.MotivoIncoerente()) : null;
    }

    private FieldError RecusaDoMotivo() => new("motivoId", Motivos.DaVersao.Any(motivo =>
        motivo.MotivoDeDecisaoOrigemId == Pedido.MotivoId && motivo.EhDaFaltaDeEnvio)
            ? ParecerDaBancaErrors.MotivoInvalido() : JulgamentoDeRecursoErrors.MotivoNaoAceito());

    private IReadOnlyList<MotivoDeQuemNaoEnviou> DaFalta() => ResultadoDeQuemNaoEnviou.Motivos(Motivos.DaVersao, [Contestada.Lugar]);
}
