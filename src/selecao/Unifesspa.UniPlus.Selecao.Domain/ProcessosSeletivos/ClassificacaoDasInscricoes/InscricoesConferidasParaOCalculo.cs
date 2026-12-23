namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>O que uma inscrição tem a resolver em um curso que escolheu.</summary>
/// <param name="Opcao">O número da opção que a pessoa fez pelo curso: 1 ou 2.</param>
/// <param name="Edicao">A edição do ENEM; nula nas causas que não dependem de uma edição.</param>
public sealed record PendenciaDoCalculo(
    CausaDaPendenciaDoCalculo Causa, Guid InscricaoId, string NumeroInscricao, Guid OfertaCursoOrigemId, int Opcao, EdicaoDoEnemDaNota? Edicao);

/// <summary>A classificação do processo ou o que impede chegar a ela.</summary>
/// <param name="Pendencias">Todas, pela causa, pelo curso na ordem da configuração publicada, pela edição e pelo número da inscrição.</param>
/// <param name="Classificacao">Nula quando há pendência ou quando a ordem de alocação publicada não tem cálculo para o número de opções de curso.</param>
public sealed record InscricoesConferidasParaOCalculo(IReadOnlyList<PendenciaDoCalculo> Pendencias, ClassificacaoCalculada? Classificacao);
