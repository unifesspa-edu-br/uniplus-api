namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas.Salas;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

internal sealed record TrabalhoDaSala(SituacaoDaSala Situacao, string EventoId, string MarcaDaOperacao,
    string? SalaId, HorarioDoEvento Horario, bool GravacaoDesejada, DateTimeOffset ComecarAte)
{
    public int? ToleranciaEmMinutos { get; init; }
    public override string ToString() => nameof(TrabalhoDaSala);
}

internal sealed record ResultadoDaSala(DesfechoDoTrabalho Desfecho, bool EventoCriado, string? SalaId,
    string? Link, bool Restrita, bool GravacaoConfere)
{
    public override string ToString() => nameof(ResultadoDaSala);
}

internal enum DesfechoDoTrabalho { Concluido, Cancelado, Incompleto, EventoAusente, FalhaDefinitiva, IntegracaoDesligada, ConvitesEnviados, ConvitesEnviadosSemTodaABanca }
