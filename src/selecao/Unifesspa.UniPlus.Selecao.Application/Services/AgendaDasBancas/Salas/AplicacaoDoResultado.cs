namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas.Salas;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

internal static class AplicacaoDoResultado
{
    internal static void Aplicar(SalaDaSessao sala, SituacaoDaSala situacaoInicial, ResultadoDaSala resultado, DateTimeOffset agora)
    {
        if (!ServeParaSituacao(sala, situacaoInicial)) return;
        if (resultado.Desfecho == DesfechoDoTrabalho.IntegracaoDesligada) return;
        if (situacaoInicial == SituacaoDaSala.Pronta)
        {
            AplicarConvites(sala, resultado.Desfecho, agora);
            return;
        }
        if (resultado.EventoCriado) sala.EventoCriado();
        if (resultado.SalaId is not null) sala.ConferenciaDisponivel(resultado.SalaId);
        sala.RegistrarConfiguracao(resultado.Restrita, resultado.GravacaoConfere);
        AplicarDesfecho(sala, resultado.Desfecho, agora);
    }

    internal static void AplicarProgresso(SalaDaSessao sala, SituacaoDaSala situacaoInicial, string eventoId, ResultadoDaSala resultado)
    {
        if (situacaoInicial == SituacaoDaSala.Pronta) return;
        if (!string.Equals(sala.EventoId, eventoId, StringComparison.Ordinal) || !ServeParaSituacao(sala, situacaoInicial)) return;
        if (resultado.Desfecho == DesfechoDoTrabalho.IntegracaoDesligada) return;
        if (resultado.EventoCriado) sala.EventoCriado();
        if (resultado.SalaId is not null) sala.ConferenciaDisponivel(resultado.SalaId);
    }

    private static void AplicarConvites(SalaDaSessao sala, DesfechoDoTrabalho desfecho, DateTimeOffset agora)
    {
        if (desfecho == DesfechoDoTrabalho.ConvitesEnviados) sala.RegistrarConvites(false);
        if (desfecho == DesfechoDoTrabalho.ConvitesEnviadosSemTodaABanca) sala.RegistrarConvites(true);
        if (desfecho == DesfechoDoTrabalho.Incompleto) sala.FalhaTemporaria(agora);
        if (desfecho == DesfechoDoTrabalho.FalhaDefinitiva) sala.FalhaDefinitiva(agora);
    }

    private static bool ServeParaSituacao(SalaDaSessao sala, SituacaoDaSala situacaoInicial)
    {
        bool limpezaInicial = situacaoInicial is SituacaoDaSala.PorCancelar or SituacaoDaSala.LinkInformado;
        bool limpezaAtual = sala.Situacao is SituacaoDaSala.PorCancelar or SituacaoDaSala.Cancelada or SituacaoDaSala.LinkInformado;
        return limpezaInicial == limpezaAtual;
    }

    private static void AplicarDesfecho(SalaDaSessao sala, DesfechoDoTrabalho desfecho, DateTimeOffset agora)
    {
        if (desfecho == DesfechoDoTrabalho.EventoAusente) sala.EventoAusente();
        if (desfecho is DesfechoDoTrabalho.EventoAusente or DesfechoDoTrabalho.Incompleto)
            sala.FalhaTemporaria(agora);
        if (desfecho == DesfechoDoTrabalho.FalhaDefinitiva) sala.FalhaDefinitiva(agora);
        if (desfecho == DesfechoDoTrabalho.Cancelado) sala.CancelamentoConfirmado();
    }
}
