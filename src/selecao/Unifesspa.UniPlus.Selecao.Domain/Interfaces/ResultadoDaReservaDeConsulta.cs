namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// O desfecho de reservar uma consulta de conta: reservada, recusada por excesso ou sem confirmação. Só a reserva
/// confirmada autoriza a busca; o limite que não se confirma nunca libera a consulta.
/// </summary>
public abstract record ResultadoDaReservaDeConsulta
{
    private protected ResultadoDaReservaDeConsulta()
    {
    }
}

/// <summary>A consulta foi reservada e pode seguir.</summary>
public sealed record ConsultaReservada : ResultadoDaReservaDeConsulta;

/// <summary>A pessoa já fez todas as consultas do período.</summary>
/// <param name="TempoRestante">O que falta para o período vencer e a contagem recomeçar.</param>
public sealed record LimiteDeConsultasExcedido(TimeSpan TempoRestante) : ResultadoDaReservaDeConsulta;

/// <summary>
/// A reserva não pôde ser confirmada: o contador falhou, não respondeu a tempo ou não está configurado.
/// </summary>
public sealed record ReservaNaoConfirmada : ResultadoDaReservaDeConsulta;
