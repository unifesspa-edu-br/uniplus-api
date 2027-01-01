namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Por que uma entrevista marcada precisa ser remarcada.</summary>
public enum MotivoParaRemarcarEntrevista
{
    [CodigoDeContrato("BANCA_INCOMPLETA", "Banca incompleta no horário da entrevista")]
    BancaIncompleta = 1,

    [CodigoDeContrato("ENVIO_PRORROGADO", "Envio prorrogado para depois do dia marcado")]
    EnvioProrrogado = 2,
}
