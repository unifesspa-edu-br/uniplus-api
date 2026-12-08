namespace Unifesspa.UniPlus.Configuracao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// Onde a proteção de dados de um tipo de documento ou de um dado está no circuito de aprovação
/// da proteção de dados (ADR-0153). Só <see cref="Aprovada"/> libera o item para a configuração e
/// a publicação de processo seletivo.
/// </summary>
public enum SituacaoDaAprovacao
{
    /// <summary>
    /// Criado ou alterado na proteção, ainda fora de qualquer solicitação: ninguém foi avisado.
    /// </summary>
    [CodigoDeContrato("PENDENTE", "Pendente")]
    Pendente = 1,

    /// <summary>Enviado à proteção de dados numa solicitação, aguardando a decisão.</summary>
    [CodigoDeContrato("SOLICITADA", "Solicitada")]
    Solicitada,

    /// <summary>Aprovada pela proteção de dados, ou pelo aceite da recomendação dela.</summary>
    [CodigoDeContrato("APROVADA", "Aprovada")]
    Aprovada,

    /// <summary>A proteção de dados recomendou a classificação correta; o administrador a aceita ou edita o item.</summary>
    [CodigoDeContrato("AJUSTE_RECOMENDADO", "Ajuste recomendado")]
    AjusteRecomendado,

    /// <summary>Devolvida pelo Representante do controlador ao administrador para editar e pedir de novo, com justificativa.</summary>
    [CodigoDeContrato("DEVOLVIDA", "Devolvida")]
    Devolvida,
}
