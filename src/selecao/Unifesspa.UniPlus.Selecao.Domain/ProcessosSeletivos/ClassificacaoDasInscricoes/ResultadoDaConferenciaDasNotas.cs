namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

/// <summary>As pessoas com as notas do ENEM, prontas para o cálculo, ou o que falta para isso.</summary>
public abstract record ResultadoDaConferenciaDasNotas;

public sealed record NotasCompletas(IReadOnlyList<PessoaNoCalculo> Pessoas) : ResultadoDaConferenciaDasNotas;

/// <param name="PessoasSemPendencia">
/// Só parte das pessoas do processo: servem para achar as faltas que não dependem das pendências, nunca para classificar.
/// </param>
public sealed record NotasComPendencias(
    IReadOnlyList<PessoaNoCalculo> PessoasSemPendencia, PendenciasDasNotas Pendencias) : ResultadoDaConferenciaDasNotas;
