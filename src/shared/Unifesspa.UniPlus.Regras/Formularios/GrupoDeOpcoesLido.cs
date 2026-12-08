namespace Unifesspa.UniPlus.Regras.Formularios;

using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>Um grupo das opções permitidas que a leitura não deixou montar, com o que dele foi aceito, para a conferência no catálogo.</summary>
public sealed record GrupoDeOpcoesLido(int Restricao, int Entrada, PredicadoDnf? Quando, IReadOnlyCollection<string>? Valores);
