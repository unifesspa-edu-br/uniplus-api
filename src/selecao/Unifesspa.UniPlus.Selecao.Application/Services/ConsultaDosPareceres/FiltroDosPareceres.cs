namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;

using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>O que a banca pediu para ver; nulo em cada parte quando ela não filtra por isso.</summary>
/// <param name="Grupo">O conjunto exato de causas; um valor que nenhuma inscrição tem dá lista vazia.</param>
public sealed record FiltroDosPareceres(SentidoDoMotivo? Sentido, FiltroPelaSituacaoDoParecer? Situacao, string? Grupo)
{
    internal bool Admite(LinhaDoParecer linha) =>
        (Sentido is null || linha.Sentido == Sentido)
        && (Grupo is null || string.Equals(linha.Grupo, Grupo, StringComparison.Ordinal))
        && AdmiteSituacao(linha);

    private bool AdmiteSituacao(LinhaDoParecer linha) => Situacao switch
    {
        null => true,
        FiltroPelaSituacaoDoParecer.Pendente => linha.Pendente,
        FiltroPelaSituacaoDoParecer.SemParecer => linha.Parecer is null,
        FiltroPelaSituacaoDoParecer.DeixouDeValer => linha.Parecer is SituacaoDoParecerNoCalculo.DeixouDeValer,
        FiltroPelaSituacaoDoParecer.Vale => linha.Parecer is SituacaoDoParecerNoCalculo.Vale,
        _ => false,
    };
}
