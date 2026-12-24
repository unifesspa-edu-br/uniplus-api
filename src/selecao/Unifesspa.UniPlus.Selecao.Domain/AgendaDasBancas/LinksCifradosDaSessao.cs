namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os links das salas de uma sessão como o banco os guarda; nulo quer dizer que não há link.</summary>
public sealed record LinksCifradosDaSessao(LinkDaSalaCifrado? Entrevista, LinkDaSalaCifrado? Discussao);
