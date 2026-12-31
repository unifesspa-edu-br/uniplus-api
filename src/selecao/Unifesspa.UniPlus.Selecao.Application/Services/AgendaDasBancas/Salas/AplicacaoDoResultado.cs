namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas.Salas;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

internal static class AplicacaoDoResultado
{
    internal static void Aplicar(SalaDaSessao sala, SituacaoDaSala situacaoInicial, ResultadoDaSala resultado, DateTimeOffset agora)
    {
        bool limpezaInicial = situacaoInicial is SituacaoDaSala.PorCancelar or SituacaoDaSala.LinkInformado;
        bool limpezaAtual = sala.Situacao is SituacaoDaSala.PorCancelar or SituacaoDaSala.Cancelada or SituacaoDaSala.LinkInformado;
        if (limpezaInicial != limpezaAtual) return;
        if (resultado.Desfecho == DesfechoDoTrabalho.IntegracaoDesligada) return;
        if (resultado.EventoCriado) sala.EventoCriado();
        if (resultado.SalaId is not null) sala.ConferenciaDisponivel(resultado.SalaId);
        sala.RegistrarConfiguracao(resultado.Restrita, resultado.GravacaoConfere);
        AplicarDesfecho(sala, resultado.Desfecho, agora);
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
