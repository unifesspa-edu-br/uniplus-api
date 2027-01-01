namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum MotivoDaEsperaPorEntrevista
{
    [CodigoDeContrato("SEM_HORARIO_LIVRE", "Sem horário livre")]
    SemHorarioLivre = 1,
    [CodigoDeContrato("SEM_DURACAO_NA_ANALISE", "Sem duração da entrevista na análise")]
    SemDuracaoNaAnalise = 2,
    [CodigoDeContrato("SEM_BANCA_COMPLETA", "Sem banca completa")]
    SemBancaCompleta = 3,
}
