namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum SugestaoDaApuracao
{
    [CodigoDeContrato("DEFERIR", "Sugere deferir")] Deferir,
    [CodigoDeContrato("NAO_DEFERIR", "Não sugere deferir")] NaoDeferir,
}

public enum SituacaoDaApuracao
{
    [CodigoDeContrato("CUMPRIDA", "Cumprida")] Cumprida,
    [CodigoDeContrato("NAO_CUMPRIDA", "Não cumprida")] NaoCumprida,
    [CodigoDeContrato("EM_APURACAO", "Em apuração")] EmApuracao,
}

public enum FormaDaEvidenciaDaApuracao
{
    [CodigoDeContrato("EDICAO_NAO_INDICADA", "Edição não indicada")] EdicaoNaoIndicada,
    [CodigoDeContrato("INSCRICOES_AINDA_ABERTAS", "Inscrições ainda abertas")] InscricoesAindaAbertas,
    [CodigoDeContrato("INSCRICAO_FORA_DO_ULTIMO_ENVIO", "Fora do último envio da edição")] InscricaoForaDoUltimoEnvio,
    [CodigoDeContrato("CONSULTA_INCOMPLETA", "Consulta incompleta")] ConsultaIncompleta,
    [CodigoDeContrato("CONSULTA_AINDA_NAO_GERADA", "Consulta ainda não gerada")] ConsultaAindaNaoGerada,
    [CodigoDeContrato("CONFLITO_PENDENTE", "Conflito pendente")] ConflitoPendente,
    [CodigoDeContrato("COM_RESULTADO", "Com resultado no retorno do INEP")] ComResultado,
    [CodigoDeContrato("SEM_RESULTADO", "Sem resultado no retorno do INEP")] SemResultado,
}
