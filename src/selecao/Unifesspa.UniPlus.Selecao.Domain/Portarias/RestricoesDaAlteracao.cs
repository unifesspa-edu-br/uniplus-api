namespace Unifesspa.UniPlus.Selecao.Domain.Portarias;

/// <summary>
/// O que o uso da portaria já fixou. <paramref name="AnalisesEmUso"/> são as que não podem sair;
/// <paramref name="AnalisesSubstitutas"/> diz, para cada análise que sai e tem pessoas, qual análise passa a ser a delas.
/// </summary>
public sealed record RestricoesDaAlteracao(
    bool NumeroEDataFixos, IReadOnlySet<Guid> AnalisesEmUso, IReadOnlyDictionary<Guid, Guid> AnalisesSubstitutas);
