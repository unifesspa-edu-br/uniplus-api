namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Uma chamada e a versão do edital que ela segue, que juntas dizem quais encaminhamentos são dela.</summary>
public sealed record ChamadaAvaliada(Guid ProcessoSeletivoId, Guid VersaoConfiguracaoId, Guid ChamadaId);

/// <summary>Quantas avaliações de uma chamada a banca recebeu e quantas têm parecer que vale. A devolvida para nova análise não o tem.</summary>
public sealed record AvaliacoesDaBanca(Guid BancaId, int Total, int Concluidas);

/// <summary>A avaliação de uma convocação numa análise, que a primeira banca declarada para ela identifica.</summary>
/// <param name="ParecerVigenteId">O parecer que vale; nulo enquanto a banca não conclui, e de novo depois da devolução.</param>
public sealed record AvaliacaoNaAnalise(
    Guid ConvocacaoId, Guid PrimeiraBancaDaAnaliseId, Guid AvaliacaoId, Guid? ParecerVigenteId, Guid InscricaoId);
