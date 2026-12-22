namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;

/// <summary>Uma pessoa candidata numa oferta de curso que escolheu, com a nota já calculada e ainda sem posição.</summary>
/// <param name="Edicoes">A comparação das edições do ENEM; nula quando a pessoa não indicou nenhuma.</param>
/// <param name="Nota">Nula quando nenhuma edição é válida.</param>
internal sealed record ParticipacaoNaOferta(
    DadosDaInscricaoNoCalculo Inscricao, Guid OfertaCursoOrigemId, int NumeroDaOpcao, ResultadoDaEscolhaDaEdicao? Edicoes, NotaFinalDaOferta? Nota)
{
    /// <summary>Se falta a nota sem que nenhuma regra elimine a pessoa: isso impede o cálculo, e nunca vira eliminação.</summary>
    internal bool NotaAusente => Nota is null && Edicoes?.Comparadas.Any(static comparada => comparada.Eliminacoes.Count > 0) != true;
}
