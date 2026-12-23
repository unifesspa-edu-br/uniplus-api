namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>A situação de uma inscrição no resultado da classificação publicado.</summary>
[DescricaoDoContrato(
    "A situação da inscrição no resultado da classificação publicado. A resposta vem sem situação quando o sistema não tem o " +
    "cálculo ligado à publicação e não sabe informá-la: isso não significa que a pessoa não participou, e vale o documento publicado.")]
public enum SituacaoNaClassificacao
{
    /// <summary>A inscrição ficou classificada dentro das vagas.</summary>
    [CodigoDeContrato("CLASSIFICADA", "Classificada", Descricao = "A inscrição ficou classificada dentro das vagas do resultado publicado.")]
    Classificada = 1,

    /// <summary>A inscrição não foi eliminada e não ficou dentro das vagas.</summary>
    [CodigoDeContrato("LISTA_DE_ESPERA", "Lista de espera", Descricao = "A inscrição não foi eliminada, não ficou dentro das vagas e está na lista de espera.")]
    ListaDeEspera = 2,

    /// <summary>A inscrição foi eliminada pelas regras do edital.</summary>
    [CodigoDeContrato("ELIMINADA", "Eliminada", Descricao = "A inscrição foi eliminada pelas regras do edital; o motivo está no parecer.")]
    Eliminada = 3,

    /// <summary>A inscrição enviada não entrou no cálculo do resultado publicado.</summary>
    [CodigoDeContrato("NAO_PARTICIPOU", "Não participou", Descricao = "O resultado publicado foi calculado e a inscrição enviada não entrou nesse cálculo.")]
    NaoParticipou = 4,
}
