namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum FormaDaEvidenciaDoInep
{
    [CodigoDeContrato("EDICAO_NAO_INDICADA", "Edição não indicada")] EdicaoNaoIndicada,
    [CodigoDeContrato("INSCRICOES_AINDA_ABERTAS", "Inscrições ainda abertas")] InscricoesAindaAbertas,
    [CodigoDeContrato("INSCRICAO_FORA_DO_ULTIMO_ENVIO", "Fora do último envio da edição")] InscricaoForaDoUltimoEnvio,
    [CodigoDeContrato("CONSULTA_INCOMPLETA", "Consulta incompleta")] ConsultaIncompleta,
    [CodigoDeContrato("CONFLITO_PENDENTE", "Conflito pendente")] ConflitoPendente,
    [CodigoDeContrato("COM_RESULTADO", "Com resultado no retorno do INEP")] ComResultado,
    [CodigoDeContrato("SEM_RESULTADO", "Sem resultado no retorno do INEP")] SemResultado,
    [CodigoDeContrato("CONSULTA_AINDA_NAO_GERADA", "Consulta ainda não gerada")] ConsultaAindaNaoGerada,
}
