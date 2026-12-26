namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que a pessoa envia ao apresentar ou alterar o recurso: as decisões que contesta e o conteúdo completo.</summary>
public sealed record EnvioDoRecurso(IReadOnlyList<DecisaoContestada> Decisoes, ConteudoDoRecurso Conteudo);
