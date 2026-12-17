namespace Unifesspa.UniPlus.Authorization.Contracts;

/// <summary>
/// Em que ponto da consulta de conta o registro foi gravado. A busca que chega ao emissor grava duas entradas na mesma
/// execução: a do início, antes da leitura, e a final, antes da resposta. A execução com início e sem entrada final é a
/// que não teve desfecho confirmado.
/// </summary>
public enum MomentoDaConsultaDeConta
{
    /// <summary>Gravado antes de a busca ser enviada ao emissor; ainda não há situação da busca.</summary>
    Inicio = 0,

    /// <summary>Gravado com o desfecho conhecido, antes de a resposta sair.</summary>
    Final = 1,
}
